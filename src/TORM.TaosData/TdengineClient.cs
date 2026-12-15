using TDengine.Driver;
using TDengine.Driver.Client;
using TDengine.Driver.Client.Websocket;

namespace TORM.TaosData;

/// <summary>
/// 显式绑定 Native 或 WebSocket 的 TDengine 原生客户端 facade。
/// </summary>
public sealed class TdengineClient : IDisposable, IAsyncDisposable
{
    private readonly ITDengineClient _client;
    private int _disposed;

    /// <summary>
    /// 使用强类型配置打开固定协议客户端。
    /// </summary>
    public TdengineClient(TdengineConnectionOptions options)
        : this(options, DbDriver.Open(CreateBuilder(options)))
    {
    }

    /// <summary>接管已完成握手的固定协议客户端。</summary>
    private TdengineClient(TdengineConnectionOptions options, ITDengineClient client)
    {
        Options = options;
        _client = client;
        Capabilities = new TdengineCapabilities(false, false, false, true, true);
    }

    /// <summary>创建底层连接配置，并在打开连接前检查固定协议。</summary>
    private static ConnectionStringBuilder CreateBuilder(TdengineConnectionOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        options.Validate();
        return options.CreateDriverBuilder();
    }

    /// <summary>打开连接并等待 WebSocket 登录完成；Native 由其同步驱动建连。</summary>
    public static async ValueTask<TdengineClient> OpenAsync(TdengineConnectionOptions options, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var builder = CreateBuilder(options);
        var client = options.Protocol == TdengineProtocol.WebSocket
            ? await WSClient.OpenAsync(builder, cancellationToken).ConfigureAwait(false)
            : DbDriver.Open(builder);
        return new TdengineClient(options, client);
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

    /// <summary>提交 SQL 并等待影响行数，WebSocket 收发期间可取消。</summary>
    public async ValueTask<long> ExecuteAsync(string sql, CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed != 0, this);
        ArgumentException.ThrowIfNullOrWhiteSpace(sql);
        cancellationToken.ThrowIfCancellationRequested();
        return _client is WSClient webSocket
            ? await webSocket.ExecAsync(sql, ReqId.GetReqId(), cancellationToken).ConfigureAwait(false)
            : _client.Exec(sql);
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

    /// <summary>等待查询返回结果标识并交付独占其生命周期的 reader。</summary>
    public async ValueTask<TdengineRowReader> QueryAsync(string sql, CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed != 0, this);
        ArgumentException.ThrowIfNullOrWhiteSpace(sql);
        cancellationToken.ThrowIfCancellationRequested();
        var rows = _client is WSClient webSocket
            ? await webSocket.QueryAsync(sql, ReqId.GetReqId(), cancellationToken).ConfigureAwait(false)
            : _client.Query(sql);
        try
        {
            return new TdengineRowReader(rows);
        }
        catch
        {
            await TdengineRowReader.ReleaseRowsAsync(rows).ConfigureAwait(false);
            throw;
        }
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
            rows.Add(CopyRow(reader, columns.Length));
        }
        cancellationToken.ThrowIfCancellationRequested();
        return new DbQueryResult(columns, rows);
    }

    /// <summary>按指定上限读取结果并释放服务器端结果，WebSocket 查询和取块期间均可取消。</summary>
    public async ValueTask<DbQueryResult> QueryRowsAsync(string sql, int maxRows, CancellationToken cancellationToken = default)
    {
        if (_client is not WSClient)
            return QueryRows(sql, maxRows, cancellationToken);

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxRows);
        var reader = await QueryAsync(sql, cancellationToken).ConfigureAwait(false);
        await using (reader.ConfigureAwait(false))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var columns = reader.Columns.Select(static column => column.Name).ToArray();
            var rows = new List<IReadOnlyList<object?>>(Math.Min(maxRows, 256));
            while (rows.Count < maxRows && await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
            {
                cancellationToken.ThrowIfCancellationRequested();
                rows.Add(CopyRow(reader, columns.Length));
            }
            cancellationToken.ThrowIfCancellationRequested();
            return new DbQueryResult(columns, rows);
        }
    }

    /// <summary>在读取下一行之前保存当前行的列值。</summary>
    private static object?[] CopyRow(TdengineRowReader reader, int columnCount)
    {
        var values = new object?[columnCount];
        for (var index = 0; index < values.Length; index++)
            values[index] = reader.GetValue(index);
        return values;
    }

    /// <summary>
    /// 执行只返回一个值的查询；空结果返回 null。
    /// </summary>
    public object? ExecuteScalar(string sql, long? requestId = null)
    {
        using var reader = Query(sql, requestId);
        return reader.Read() ? reader.GetValue(0) : null;
    }

    /// <summary>等待第一行并释放底层结果；空结果返回 <see langword="null"/>。</summary>
    public async ValueTask<object?> ExecuteScalarAsync(string sql, CancellationToken cancellationToken = default)
    {
        var reader = await QueryAsync(sql, cancellationToken).ConfigureAwait(false);
        await using (reader.ConfigureAwait(false))
        {
            return await reader.ReadAsync(cancellationToken).ConfigureAwait(false) ? reader.GetValue(0) : null;
        }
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

    /// <summary>等待 WebSocket 会话完整退出，Native 按驱动原有接口释放。</summary>
    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
            return;
        if (_client is WSClient webSocket)
            await webSocket.CloseAsync().ConfigureAwait(false);
        else
            _client.Dispose();
        GC.SuppressFinalize(this);
    }
}

