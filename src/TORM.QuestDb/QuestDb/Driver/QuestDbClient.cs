

using System.Globalization;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace QuestDbDriver;

/// <summary>
/// QuestDB REST API查询响应
/// </summary>
public class QueryResponse
{
    /// <summary>
    /// 查询ID
    /// </summary>
    [JsonPropertyName("queryId")]
    public long QueryId { get; set; }

    /// <summary>
    /// 列定义
    /// </summary>
    [JsonPropertyName("columns")]
    public List<ColumnInfo>? Columns { get; set; }

    /// <summary>
    /// 数据集
    /// </summary>
    [JsonPropertyName("dataset")]
    public List<List<System.Text.Json.JsonElement?>>? Dataset { get; set; }

    /// <summary>
    /// 影响行数（INSERT/DELETE）
    /// </summary>
    [JsonPropertyName("affectedRows")]
    public long AffectedRowsValue { get; set; }

    /// <summary>
    /// 更新行数（UPDATE）
    /// </summary>
    [JsonPropertyName("updated")]
    public long UpdatedRows { get; set; }

    /// <summary>
    /// DML状态
    /// </summary>
    [JsonPropertyName("dml")]
    public string? DmlStatus { get; set; }

    /// <summary>
    /// 错误信息
    /// </summary>
    [JsonPropertyName("error")]
    public string? Error { get; set; }

    /// <summary>
    /// 影响行数
    /// </summary>
    [JsonIgnore]
    public long AffectedRows => UpdatedRows > 0 ? UpdatedRows : AffectedRowsValue;

    /// <summary>
    /// 是否有错误
    /// </summary>
    [JsonIgnore]
    public bool HasError => !string.IsNullOrEmpty(Error);
}

/// <summary>
/// 列信息
/// </summary>
public class ColumnInfo
{
    /// <summary>
    /// 列名
    /// </summary>
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// 列类型
    /// </summary>
    [JsonPropertyName("type")]
    public string Type { get; set; } = string.Empty;
}

/// <summary>
/// CSV导入响应
/// </summary>
public class ImpResponse
{
    /// <summary>
    /// 服务端返回的原始响应内容，便于导入失败时诊断被拒绝行。
    /// </summary>
    [JsonIgnore]
    public string? ResponseContent { get; set; }

    /// <summary>
    /// 状态
    /// </summary>
    public string status { get; set; }

    /// <summary>
    /// 表名
    /// </summary>
    public string location { get; set; }

    /// <summary>
    /// 拒绝行数
    /// </summary>
    public long rowsRejected { get; set; }

    /// <summary>
    /// 导入行数
    /// </summary>
    public long rowsImported { get; set; }

    /// <summary>
    /// 是否包含表头
    /// </summary>
    public bool header { get; set; }

    /// <summary>
    /// 列信息
    /// </summary>
    public Column[] columns { get; set; }
}

/// <summary>
/// 列信息
/// </summary>
public class Column
{
    /// <summary>
    /// 列名
    /// </summary>
    public string name { get; set; }

    /// <summary>
    /// 列类型
    /// </summary>
    public string type { get; set; }

    /// <summary>
    /// 列大小
    /// </summary>
    public int size { get; set; }

    /// <summary>
    /// 错误数
    /// </summary>
    public int errors { get; set; }
}


/// <summary>
/// CSV导入Schema项
/// </summary>
public class SchemaItem
{
    /// <summary>
    /// 列名
    /// </summary>
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// 列类型
    /// </summary>
    [JsonPropertyName("type")]
    public string Type { get; set; } = string.Empty;

    /// <summary>
    /// 时间格式模式（仅TIMESTAMP类型需要）
    /// </summary>
    [JsonPropertyName("pattern")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Pattern { get; set; }
}

/// <summary>
/// QuestDB REST API客户端
/// </summary>
public sealed class QuestDbClient : IDisposable
{
    private readonly HttpClient _httpClient;
    private readonly ConnectionStringBuilder _builder;
    /// <summary>响应头已交还调用方后，客户端退出仍须取消流式正文读取。</summary>
    private readonly CancellationTokenSource _disposeCancellation = new();
    /// <summary>保存令牌以避免并发退出释放取消源后再次读取其Token属性。</summary>
    private readonly CancellationToken _disposeToken;
    /// <summary>保证并发释放只取消和回收一次客户端资源。</summary>
    private int _disposed;

    /// <summary>
    /// 构造函数
    /// </summary>
    /// <param name="builder">连接字符串构建器</param>
    public QuestDbClient(ConnectionStringBuilder builder)
    {
        _builder = builder;
        _disposeToken = _disposeCancellation.Token;
        _httpClient = CreateHttpClient();
    }

    /// <summary>通过最小只读查询测试 REST 连接，保留原始驱动异常及取消。</summary>
    public async Task TestConnectionAsync(CancellationToken cancellationToken = default)
        => _ = await QueryAsync("SELECT 1", cancellationToken).ConfigureAwait(false);

    /// <summary>把 REST 响应投影为有界 CLR 行，避免调用方依赖 JSON 驱动结构。</summary>
    public async Task<TORM.DbQueryResult> QueryRowsAsync(string sql, int maxRows, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxRows);
        var response = await QueryLimitedAsync(sql, maxRows, maxRows, cancellationToken).ConfigureAwait(false);
        var columns = response.Columns?.Select(column => column.Name).ToArray() ?? [];
        var rows = new List<IReadOnlyList<object?>>(Math.Min(maxRows, response.Dataset?.Count ?? 0));
        if (response.Dataset is not null)
            foreach (var row in response.Dataset)
            {
                cancellationToken.ThrowIfCancellationRequested();
                rows.Add(row.Select(value => value.HasValue ? ConvertQueryValue(value.Value) : null).ToArray());
            }
        return new TORM.DbQueryResult(columns, rows);
    }

    /// <summary>限制脚本物化行数，向服务端多请求一行用于检测超限，并在额外行开始时停止读取。</summary>
    public Task<QueryResponse> QueryBoundedAsync(string sql, int maxRows, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxRows);
        return QueryLimitedAsync(sql, maxRows, (long)maxRows + 1, cancellationToken);
    }

    /// <summary>只在有界入口启用流式响应，正文读取沿用原HTTP超时与调用方取消边界。</summary>
    private async Task<QueryResponse> QueryLimitedAsync(string sql, int maxRows, long requestLimit, CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
        // ResponseHeadersRead之后HttpClient.Dispose不负责正在消费的正文，由客户端生命周期一并取消。
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _disposeToken);
        timeout.CancelAfter(_httpClient.Timeout);
        var token = timeout.Token;
        var url = $"{_builder.GetBaseUrl()}/exec?query={Uri.EscapeDataString(sql)}&limit={requestLimit.ToString(CultureInfo.InvariantCulture)}";
        using var response = await _httpClient.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            var content = await response.Content.ReadAsStringAsync(token).ConfigureAwait(false);
            throw new QuestDbException($"SQL query failed, status code: {response.StatusCode}, response: {content}");
        }

        using var stream = await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
        var result = await QuestDbBoundedQueryReader.ReadAsync(stream, maxRows, token).ConfigureAwait(false);
        if (result.HasError)
            throw new QuestDbException($"Execution error: {result.Error}");
        return result;
    }

    /// <summary>保持整数与小数精度，复杂值转换为独立 JSON 节点。</summary>
    private static object? ConvertQueryValue(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.Null or JsonValueKind.Undefined => null,
        JsonValueKind.True => true,
        JsonValueKind.False => false,
        JsonValueKind.String => value.GetString() ?? string.Empty,
        JsonValueKind.Number when value.TryGetInt64(out var integer) => integer,
        JsonValueKind.Number when value.TryGetDecimal(out var number) => number,
        JsonValueKind.Number when value.TryGetDouble(out var number) && double.IsFinite(number) => number,
        JsonValueKind.Array or JsonValueKind.Object => (object?)System.Text.Json.Nodes.JsonNode.Parse(value.GetRawText()),
        _ => value.GetRawText()
    };

    private HttpClient CreateHttpClient()
    {
#pragma warning disable CA2000 // HttpClient 会接管 handler 的释放
        var handler = new HttpClientHandler
        {
            CheckCertificateRevocationList = true
        };

        var client = new HttpClient(handler)
        {
            Timeout = TimeSpan.FromSeconds(_builder.ReadTimeout)
        };
#pragma warning restore CA2000

        if (!string.IsNullOrEmpty(_builder.Username) || !string.IsNullOrEmpty(_builder.Password))
        {
            var authValue = Convert.ToBase64String(
                Encoding.UTF8.GetBytes($"{_builder.Username}:{_builder.Password}"));
            client.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue("Basic", authValue);
        }

        return client;
    }

    /// <summary>
    /// 执行SQL查询，返回结果集
    /// </summary>
    /// <param name="sql">SQL语句</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns>查询响应</returns>
    public async Task<QueryResponse> QueryAsync(string sql, CancellationToken cancellationToken = default)
    {
        var url = $"{_builder.GetBaseUrl()}/exec?query={Uri.EscapeDataString(sql)}";

        using var response = await _httpClient.GetAsync(url, cancellationToken).ConfigureAwait(false);
        var content = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        // 代理或鉴权错误也可能返回合法JSON，不能把HTTP失败反序列化为查询成功。
        if (!response.IsSuccessStatusCode)
            throw new QuestDbException($"SQL query failed, status code: {response.StatusCode}, response: {content}");

        var queryResponse = JsonSerializer.Deserialize(content, QuestDbJsonSerializerContext.Default.QueryResponse);
        if (queryResponse == null)
        {
            throw new QuestDbException("Unable to parse response content");
        }

        if (queryResponse.HasError)
        {
            throw new QuestDbException($"Execution error: {queryResponse.Error}");
        }

        return queryResponse;
    }

    /// <summary>
    /// 执行SQL语句，返回影响行数
    /// </summary>
    /// <param name="sql">SQL语句</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns>影响行数</returns>
    public async Task<long> ExecuteAsync(string sql, CancellationToken cancellationToken = default)
    {
        var response = await QueryAsync(sql, cancellationToken).ConfigureAwait(false);
        return response.AffectedRows;
    }

    /// <summary>
    /// 通过CSV流式导入数据（流方式）
    /// </summary>
    /// <param name="csvStream">CSV数据流</param>
    /// <param name="tableName">目标表名</param>
    /// <param name="schema">Schema JSON（可选）</param>
    /// <param name="timestampColumn">时间戳列名（可选）</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns>导入响应</returns>
    /// <remarks>多部分请求对象统一接管Schema和CSV内容的释放。</remarks>
    public async Task<ImpResponse> ImportCsvStreamAsync(Stream csvStream, string tableName, string? schema = null, string? timestampColumn = null, CancellationToken cancellationToken = default)
    {
        var boundary = "---------------" + DateTime.UtcNow.Ticks.ToString("x", CultureInfo.InvariantCulture);

        using var content = new MultipartFormDataContent(boundary);

#pragma warning disable CA2000
        if (!string.IsNullOrEmpty(schema))
        {
            content.Add(new StringContent(schema), "schema");
        }

        var streamContent = new StreamContent(csvStream);
        streamContent.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        content.Add(streamContent, "data", "data.csv");
#pragma warning restore CA2000

        var query = System.Web.HttpUtility.ParseQueryString(string.Empty);
        query["name"] = tableName;

        query["fmt"] = "json";
        query["forceHeader"] = "true";

        if (!string.IsNullOrEmpty(timestampColumn))
            query["timestamp"] = timestampColumn;

        content.Headers.Remove("Content-Type");
        content.Headers.TryAddWithoutValidation("Content-Type", "multipart/form-data; boundary=" + boundary);

        var url = $"{_builder.GetBaseUrl()}/imp?{query}";
        using var response = await _httpClient.PostAsync(url, content, cancellationToken).ConfigureAwait(false);
        var responseContent = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            throw new QuestDbException($"CSV import failed, status code: {response.StatusCode}, response: {responseContent}");
        }
        var impResponse = JsonSerializer.Deserialize(responseContent, QuestDbJsonSerializerContext.Default.ImpResponse);
        if (impResponse == null)
            throw new QuestDbException($"Unable to parse CSV import response: {responseContent}");
        impResponse.ResponseContent = responseContent;

        if (!string.Equals(impResponse.status, "OK", StringComparison.OrdinalIgnoreCase))
        {
            throw new QuestDbException($"CSV import error: {impResponse.status}");
        }

        return impResponse;
    }

    /// <summary>
    /// 检查连接是否可用
    /// </summary>
    /// <returns>是否可用</returns>
    public bool IsAvailable()
    {
        try
        {
            // 五秒截止要取消实际请求，状态响应也必须由本次探测独立释放。
            using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            using var request = new HttpRequestMessage(HttpMethod.Get, $"{_builder.GetBaseUrl()}/status");
            using var response = _httpClient.Send(request, cancellation.Token);
            return response.IsSuccessStatusCode;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// 释放资源
    /// </summary>
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
            return;

        try { _disposeCancellation.Cancel(); }
        finally
        {
            _httpClient.Dispose();
            _disposeCancellation.Dispose();
        }
    }
}

/// <summary>
/// QuestDB异常
/// </summary>
public class QuestDbException : Exception
{
    /// <summary>
    /// 构造函数
    /// </summary>
    /// <param name="message">错误消息</param>
    public QuestDbException(string message) : base(message) { }

    /// <summary>
    /// 构造函数
    /// </summary>
    /// <param name="message">错误消息</param>
    /// <param name="innerException">内部异常</param>
    public QuestDbException(string message, Exception innerException) : base(message, innerException) { }
}
