//------------------------------------------------------------------------------
//  此代码版权声明为全文件覆盖，如有原作者特别声明，会在下方手动补充
//  此代码版权（除特别声明外的代码）归作者本人Diego所有
//  源代码使用协议遵循本仓库的开源协议及附加协议
//  Gitee源代码仓库：https://gitee.com/diego2098/ThingsGateway
//  Github源代码仓库：https://github.com/kimdiego2098/ThingsGateway
//  使用文档：https://runtime.thingsgateway.cn/
//  QQ群：605534569
//------------------------------------------------------------------------------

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
    private bool _disposed;

    /// <summary>
    /// 构造函数
    /// </summary>
    /// <param name="builder">连接字符串构建器</param>
    public QuestDbClient(ConnectionStringBuilder builder)
    {
        _builder = builder;
        _httpClient = CreateHttpClient();
    }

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
            var task = _httpClient.GetAsync($"{_builder.GetBaseUrl()}/status");
            task.Wait(TimeSpan.FromSeconds(5));
            return task.Result.IsSuccessStatusCode;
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
        if (_disposed)
            return;

        _httpClient.Dispose();
        _disposed = true;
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
