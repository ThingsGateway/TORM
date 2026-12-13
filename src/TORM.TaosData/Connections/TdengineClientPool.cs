namespace TORM.TaosData;

/// <summary>
/// 复用固定 TDengine 配置的原生连接，并用租约限制并发连接总数。
/// </summary>
public sealed class TdengineClientPool : IDisposable
{
    /// <summary>所有池化连接共享的固定协议配置。</summary>
    private readonly TdengineConnectionOptions _options;
    /// <summary>当前空闲连接集合。</summary>
    private readonly System.Collections.Concurrent.ConcurrentBag<TdengineClient> _clients = [];
    /// <summary>限制同时租出的连接数量。</summary>
    private readonly SemaphoreSlim _slots;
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
        _slots.Wait(cancellationToken);
        try
        {
            ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
            var client = _clients.TryTake(out var cached) ? cached : new TdengineClient(_options);
            return new TdengineClientLease(this, client);
        }
        catch
        {
            _slots.Release();
            throw;
        }
    }

    /// <summary>
    /// 归还租约连接；池已释放时直接关闭连接。
    /// </summary>
    internal void Return(TdengineClient client)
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
                try { client.Dispose(); }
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
            client.Dispose();
        }
        finally
        {
            _slots.Release();
        }
    }

    /// <summary>
    /// 关闭全部空闲连接，活动租约在后续归还时自行关闭。
    /// </summary>
    public void Dispose()
    {
        lock (_returnGate)
        {
            if (Volatile.Read(ref _disposed) != 0)
                return;
            Volatile.Write(ref _disposed, 1);
        }
        List<Exception>? errors = null;
        while (_clients.TryTake(out var client))
        {
            try { client.Dispose(); }
            catch (Exception error) { (errors ??= []).Add(error); }
        }
        GC.SuppressFinalize(this);
        if (errors is not null)
            throw new AggregateException("Failed to close one or more idle TDengine clients.", errors);
    }
}
