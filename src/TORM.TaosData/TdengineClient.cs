using TDengine.Driver;
using TDengine.Driver.Client;

namespace TORM.TaosData;

/// <summary>
/// 显式绑定 Native 或 WebSocket 的 TDengine 原生客户端 facade。
/// </summary>
public sealed class TdengineClient : IDisposable
{
    private readonly ITDengineClient _client;
    private int _disposed;

    /// <summary>
    /// 使用强类型配置打开固定协议客户端。
    /// </summary>
    public TdengineClient(TdengineConnectionOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        options.Validate();
        Options = options;
        var builder = options.CreateDriverBuilder();
        _client = DbDriver.Open(builder);
        Capabilities = options.Protocol == TdengineProtocol.Native
            ? new TdengineCapabilities(false, false, false, true, true)
            : new TdengineCapabilities(false, false, false, true, true);
    }

    /// <summary>连接配置。</summary>
    public TdengineConnectionOptions Options { get; }
    /// <summary>当前 transport 的真实能力。</summary>
    public TdengineCapabilities Capabilities { get; }

    /// <summary>
    /// 执行非查询 SQL 并返回影响行数。
    /// </summary>
    public long Execute(string sql, long? requestId = null)
    {
        ObjectDisposedException.ThrowIf(_disposed != 0, this);
        ArgumentException.ThrowIfNullOrWhiteSpace(sql);
        return requestId.HasValue ? _client.Exec(sql, requestId.Value) : _client.Exec(sql);
    }

    /// <summary>
    /// 打开直接拥有底层 result 的行 reader。
    /// </summary>
    public TdengineRowReader Query(string sql, long? requestId = null)
    {
        ObjectDisposedException.ThrowIf(_disposed != 0, this);
        ArgumentException.ThrowIfNullOrWhiteSpace(sql);
        return new TdengineRowReader(requestId.HasValue ? _client.Query(sql, requestId.Value) : _client.Query(sql));
    }

    /// <summary>
    /// 执行只返回一个值的查询；空结果返回 null。
    /// </summary>
    public object? ExecuteScalar(string sql, long? requestId = null)
    {
        using var reader = Query(sql, requestId);
        return reader.Read() ? reader.GetValue(0) : null;
    }

    /// <summary>
    /// 使用 TDengine 原生 Schemaless 协议写入。
    /// </summary>
    public TdengineWriteResult SchemalessInsert(string[] lines, TDengineSchemalessProtocol protocol, TDengineSchemalessPrecision precision, int ttl = 0, long? requestId = null)
    {
        ObjectDisposedException.ThrowIf(_disposed != 0, this);
        ArgumentNullException.ThrowIfNull(lines);
        if (lines.Length == 0) throw new ArgumentException("TDengine Schemaless batch cannot be empty.", nameof(lines));
        var effectiveRequestId = requestId ?? ReqId.GetReqId();
        try
        {
            _client.SchemalessInsert(lines, protocol, precision, ttl, effectiveRequestId);
            return new TdengineWriteResult(lines.Length, lines.Length, 0, effectiveRequestId, TdengineCommitState.Committed);
        }
        catch (TDengineError exception)
        {
            throw new TdengineWriteException("TDengine server rejected the Schemaless batch.", TdengineCommitState.Rejected, effectiveRequestId, exception);
        }
        catch (Exception exception)
        {
            throw new TdengineWriteException("TDengine Schemaless batch commit state is unknown.", TdengineCommitState.Unknown, effectiveRequestId, exception);
        }
    }

    /// <summary>
    /// 检查当前固定协议连接是否可用。
    /// </summary>
    public bool CheckHealth() => _disposed == 0 && _client.ConnectionAvailable();

    /// <summary>
    /// 释放 Native 连接或 WebSocket 会话。
    /// </summary>
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 0) _client.Dispose();
        GC.SuppressFinalize(this);
    }
}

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
        var pool = Interlocked.Exchange(ref _pool, null);
        if (client == null)
            return;
        if (pool != null)
            pool.Return(client);
        else
            client.Dispose();
    }
}
