using TDengine.Driver.Impl.WebSocketMethods;

namespace TORM.TaosData;

/// <summary>
/// 复用固定 TDengine 配置的原生连接，并用租约限制并发连接总数。
/// </summary>
public sealed class TdengineClientPool : IDisposable, IAsyncDisposable
{
    /// <summary>所有池化连接共享的固定协议配置。</summary>
    private readonly TdengineConnectionOptions _options;
    /// <summary>当前空闲连接集合。</summary>
    private readonly System.Collections.Concurrent.ConcurrentBag<TdengineClient> _clients = [];
    /// <summary>限制同时租出的连接数量。</summary>
    private readonly SemaphoreSlim _slots;
    /// <summary>池关闭后只唤醒等待额度的调用，不中断活动租约持有的连接。</summary>
    private readonly CancellationTokenSource _stopping = new();
    /// <summary>只同步归还提交和停止准入标记，不在锁内探测或关闭原生连接。</summary>
    private readonly object _returnGate = new();
    /// <summary>连接池已经释放的原子状态。</summary>
    private int _disposed;

    /// <summary>
    /// 创建具有固定最大连接数的 TDengine 原生连接池。
    /// </summary>
    public TdengineClientPool(TdengineConnectionOptions options, int maximumSize = 4)
    {
        ArgumentNullException.ThrowIfNull(options);
        options.Validate();
        if (maximumSize < 1)
            throw new ArgumentOutOfRangeException(nameof(maximumSize), maximumSize, "TDengine pool size must be positive.");
        _options = options;
        _slots = new SemaphoreSlim(maximumSize, maximumSize);
    }

    /// <summary>
    /// 同步租用一个独占查询连接，达到最大并发时等待已有租约归还。
    /// </summary>
    public TdengineClientLease Rent(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
        if (!_slots.Wait(0, cancellationToken))
        {
            using var wait = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _stopping.Token);
            try { _slots.Wait(wait.Token); }
            catch (OperationCanceledException)
            {
                cancellationToken.ThrowIfCancellationRequested();
                throw new ObjectDisposedException(nameof(TdengineClientPool));
            }
        }
        return CreateLease();
    }

    /// <summary>等待连接额度及冷连接建连；取消或建连失败时归还未交付的额度。</summary>
    /// <param name="cancellationToken">额度和 WebSocket 建连的取消令牌。</param>
    /// <returns>调用方独占且负责归还的查询连接租约。</returns>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Reliability", "CA2000", Justification = "连接转交租约，未交付的连接由当前调用关闭。")]
    public async ValueTask<TdengineClientLease> RentAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
        if (!_slots.Wait(0, cancellationToken))
        {
            using var wait = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _stopping.Token);
            try { await _slots.WaitAsync(wait.Token).ConfigureAwait(false); }
            catch (OperationCanceledException)
            {
                cancellationToken.ThrowIfCancellationRequested();
                throw new ObjectDisposedException(nameof(TdengineClientPool));
            }
        }
        TdengineClient? client = null;
        try
        {
            ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
            cancellationToken.ThrowIfCancellationRequested();
            if (!_clients.TryTake(out client))
                client = await TdengineClient.OpenAsync(_options, cancellationToken).ConfigureAwait(false);
            ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
            cancellationToken.ThrowIfCancellationRequested();
            return new TdengineClientLease(this, client);
        }
        catch
        {
            try
            {
                if (client != null)
                    await client.DisposeAsync().ConfigureAwait(false);
            }
            finally
            {
                _slots.Release();
            }
            throw;
        }
    }

    /// <summary>取得额度后检查连接池仍可用；租约未成功交付时归还该额度。</summary>
    private TdengineClientLease CreateLease()
    {
        TdengineClient? client = null;
        try
        {
            ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
            client = _clients.TryTake(out var cached) ? cached : new TdengineClient(_options);
            // 同步登录期间池可能已关闭，未交付的连接仍由此处负责回收。
            ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
            return new TdengineClientLease(this, client);
        }
        catch
        {
            try { client?.Dispose(); }
            finally { _slots.Release(); }
            throw;
        }
    }

    /// <summary>
    /// 归还租约连接；池已释放时直接关闭连接。
    /// </summary>
    internal void Return(TdengineClient client) => BaseConnection.RunSync(ReturnAsync(client));

    /// <summary>归还健康连接；异步关闭不可复用的连接后再归还额度。</summary>
    internal async Task ReturnAsync(TdengineClient client)
    {
        try
        {
            bool healthy;
            try
            {
                healthy = Volatile.Read(ref _disposed) == 0 && client.CheckHealth();
            }
            catch (Exception healthError)
            {
                try { await client.DisposeAsync().ConfigureAwait(false); }
                catch (Exception closeError)
                {
                    throw new AggregateException("TDengine health check and client cleanup both failed.", healthError, closeError);
                }
                throw;
            }
            if (healthy)
            {
                lock (_returnGate)
                {
                    // 与Dispose的停止标记共同提交，健康检查期间发生释放时不再重新缓存。
                    if (Volatile.Read(ref _disposed) == 0)
                    {
                        _clients.Add(client);
                        return;
                    }
                }
            }
            await client.DisposeAsync().ConfigureAwait(false);
        }
        finally
        {
            _slots.Release();
        }
    }

    /// <summary>
    /// 关闭全部空闲连接，活动租约在后续归还时自行关闭。
    /// </summary>
    public void Dispose() => BaseConnection.RunSync(CloseIdleConnectionsAsync());

    /// <summary>关闭查询准入并等待空闲连接退出，由活动租约接管其余关闭工作。</summary>
    public ValueTask DisposeAsync() => new(CloseIdleConnectionsAsync());

    /// <summary>逐个释放空闲连接并累计关闭错误。</summary>
    private async Task CloseIdleConnectionsAsync()
    {
        lock (_returnGate)
        {
            if (Volatile.Read(ref _disposed) != 0)
                return;
            Volatile.Write(ref _disposed, 1);
        }
        // 在归还锁之外通知等待者，空闲连接的关闭失败也不能阻止排队请求退场。
        await _stopping.CancelAsync().ConfigureAwait(false);
        _stopping.Dispose();
        List<Exception>? errors = null;
        while (_clients.TryTake(out var client))
        {
            try { await client.DisposeAsync().ConfigureAwait(false); }
            catch (Exception error) { (errors ??= []).Add(error); }
        }
        GC.SuppressFinalize(this);
        if (errors is not null)
            throw new AggregateException("Failed to close one or more idle TDengine clients.", errors);
    }
}
