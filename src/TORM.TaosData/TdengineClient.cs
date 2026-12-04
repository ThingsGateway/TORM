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

    /// <summary>逐行物化指定上限的查询结果；读前读后观察取消，释放仍由同步调用完整持有。</summary>
    public DbQueryResult QueryRows(string sql, int maxRows, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxRows);
        cancellationToken.ThrowIfCancellationRequested();
        using var reader = Query(sql);
        cancellationToken.ThrowIfCancellationRequested();
        var columns = reader.Columns.Select(column => column.Name).ToArray();
        var rows = new List<IReadOnlyList<object?>>(Math.Min(maxRows, 256));
        while (rows.Count < maxRows)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!reader.Read()) break;
            cancellationToken.ThrowIfCancellationRequested();
            var values = new object?[columns.Length];
            for (var index = 0; index < values.Length; index++) values[index] = reader.GetValue(index);
            rows.Add(values);
        }
        cancellationToken.ThrowIfCancellationRequested();
        return new DbQueryResult(columns, rows);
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

    /// <summary>用最小只读语句验证服务器执行能力，连接可用性探测仍由 CheckHealth 提供。</summary>
    public void TestConnection() => _ = ExecuteScalar("SELECT 1");

    /// <summary>
    /// 释放 Native 连接或 WebSocket 会话。
    /// </summary>
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 0) _client.Dispose();
        GC.SuppressFinalize(this);
    }
}

