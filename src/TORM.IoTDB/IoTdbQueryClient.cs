namespace TORM.IoTDB;

/// <summary>
/// 为显式 SQL 调用提供轻量查询门面，不伪装成关系型 Queryable。
/// </summary>
public sealed class IoTdbQueryClient
{
    /// <summary>
    /// 执行显式查询的双模型客户端。
    /// </summary>
    private readonly IoTdbClient _client;

    /// <summary>
    /// 使用 IoTDB 客户端创建查询门面。
    /// </summary>
    public IoTdbQueryClient(IoTdbClient client)
    {
        _client = client ?? throw new ArgumentNullException(nameof(client));
    }

    /// <summary>
    /// 执行显式 SQL 并返回字典行。
    /// </summary>
    public Task<IoTdbQueryResult> QueryAsync(string sql, CancellationToken cancellationToken = default, int maxRows = IoTdbQueryResult.DefaultMaxMaterializedRows) => _client.ExecuteQueryAsync(sql, cancellationToken, maxRows);

    /// <summary>
    /// 执行显式 SQL 并以异步枚举逐行返回，适合大结果集消费。
    /// </summary>
    public IAsyncEnumerable<IReadOnlyDictionary<string, object?>> QueryRowsAsync(string sql, CancellationToken cancellationToken = default) => _client.ExecuteQueryRowsAsync(sql, cancellationToken);

    /// <summary>
    /// 执行显式非查询 SQL。
    /// </summary>
    public Task<int> ExecuteAsync(string sql, CancellationToken cancellationToken = default) => _client.ExecuteNonQueryAsync(sql, cancellationToken);
}
