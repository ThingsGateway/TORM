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

    /// <summary>目录类型遵循 Native 模型名称，事件时间映射为日期而普通值保留数值类型。</summary>
    public static Type GetClrType(string dataType) => dataType.Trim().ToUpperInvariant() switch
    {
        "BOOLEAN" => typeof(bool),
        "INT32" => typeof(int),
        "INT64" => typeof(long),
        "FLOAT" => typeof(float),
        "DOUBLE" => typeof(double),
        "DATE" or "TIMESTAMP" => typeof(DateTime),
        "BLOB" => typeof(byte[]),
        _ => typeof(string)
    };

    /// <summary>
    /// 执行显式 SQL 并返回字典行。
    /// </summary>
    public Task<IoTdbQueryResult> QueryAsync(string sql, CancellationToken cancellationToken = default, int maxRows = IoTdbQueryResult.DefaultMaxMaterializedRows) => _client.ExecuteQueryAsync(sql, cancellationToken, maxRows);

    /// <summary>
    /// 执行显式 SQL 并以异步枚举逐行返回，适合大结果集消费。
    /// </summary>
    public IAsyncEnumerable<IReadOnlyDictionary<string, object?>> QueryRowsAsync(string sql, CancellationToken cancellationToken = default) => _client.ExecuteQueryRowsAsync(sql, cancellationToken);

    /// <summary>消费到指定行数即关闭游标，保留首行固定列序而不触发全量物化超限异常。</summary>
    public async Task<DbQueryResult> ReadRowsAsync(string sql, int maxRows, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxRows);
        var rows = new List<IReadOnlyList<object?>>(Math.Min(maxRows, 256));
        string[] columns = [];
        await foreach (var row in QueryRowsAsync(sql, cancellationToken).ConfigureAwait(false))
        {
            if (rows.Count == 0) columns = row.Keys.ToArray();
            var values = new object?[columns.Length];
            for (var index = 0; index < values.Length; index++) values[index] = row.GetValueOrDefault(columns[index]);
            rows.Add(values);
            if (rows.Count >= maxRows) break;
        }
        return new DbQueryResult(columns, rows);
    }

    /// <summary>按模型列出数据库目录。</summary>
    public Task<DbQueryResult> GetDatabasesAsync(int maxRows, CancellationToken cancellationToken = default)
        => ReadRowsAsync("SHOW DATABASES", maxRows, cancellationToken);

    /// <summary>以数据库目录探测连接，首行后关闭游标，多个数据库也不会触发物化超限。</summary>
    public async Task TestConnectionAsync(CancellationToken cancellationToken = default)
        => _ = await GetDatabasesAsync(1, cancellationToken).ConfigureAwait(false);

    /// <summary>列出树模型时间序列；表模型应使用表目录方法。</summary>
    public Task<DbQueryResult> GetTimeSeriesAsync(int maxRows, CancellationToken cancellationToken = default)
        => ReadRowsAsync("SHOW TIMESERIES", maxRows, cancellationToken);

    /// <summary>在显式配置数据库中列出表，不依赖会话默认库。</summary>
    public Task<DbQueryResult> GetTablesAsync(int maxRows, CancellationToken cancellationToken = default)
        => ReadRowsAsync($"SHOW TABLES FROM {IoTdbIdentifier.Quote(_client.Options.Database!)}", maxRows, cancellationToken);

    /// <summary>读取显式配置数据库中指定表的列及角色。</summary>
    public Task<DbQueryResult> GetColumnsAsync(string tableName, int maxRows, CancellationToken cancellationToken = default)
        => ReadRowsAsync($"DESCRIBE {IoTdbIdentifier.Quote(_client.Options.Database!)}.{IoTdbIdentifier.Quote(tableName)}", maxRows, cancellationToken);

    /// <summary>
    /// 执行显式非查询 SQL。
    /// </summary>
    public Task<int> ExecuteAsync(string sql, CancellationToken cancellationToken = default) => _client.ExecuteNonQueryAsync(sql, cancellationToken);
}
