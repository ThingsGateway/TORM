namespace TORM.TaosData;

/// <summary>
/// 表示从 TDengine 连接池独占租出的连接作用域。
/// </summary>
public sealed class TdengineClientLease : IDisposable
{
    /// <summary>租约来源池。</summary>
    private TdengineClientPool? _pool;
    /// <summary>当前租约独占的原生连接。</summary>
    private TdengineClient? _client;

    /// <summary>创建连接池内部租约。</summary>
    internal TdengineClientLease(TdengineClientPool pool, TdengineClient client)
    {
        _pool = pool;
        _client = client;
    }

    /// <summary>执行当前租约内的标量查询。</summary>
    public object? ExecuteScalar(string sql, long? requestId = null) => GetClient().ExecuteScalar(sql, requestId);

    /// <summary>打开当前租约内的结果 reader。</summary>
    public TdengineRowReader Query(string sql, long? requestId = null) => GetClient().Query(sql, requestId);

    /// <summary>返回尚未释放的独占连接。</summary>
    private TdengineClient GetClient() => _client ?? throw new ObjectDisposedException(nameof(TdengineClientLease));

    /// <summary>把独占连接归还来源池。</summary>
    public void Dispose()
    {
        var client = Interlocked.Exchange(ref _client, null);
        if (client == null)
            return;
        // 只有取得连接的释放者才能取走来源池，避免两个线程各拿走一半所有权。
        var pool = Interlocked.Exchange(ref _pool, null);
        if (pool != null)
            pool.Return(client);
        else
            client.Dispose();
    }
}
