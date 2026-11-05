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
        if (Volatile.Read(ref _disposed) != 0 || !client.CheckHealth())
            client.Dispose();
        else
            _clients.Add(client);
        _slots.Release();
    }

    /// <summary>
    /// 关闭全部空闲连接，活动租约在后续归还时自行关闭。
    /// </summary>
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
            return;
        while (_clients.TryTake(out var client))
            client.Dispose();
        GC.SuppressFinalize(this);
    }
}
