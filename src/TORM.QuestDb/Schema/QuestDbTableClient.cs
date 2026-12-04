using QuestDbDriver;

namespace TORM.QuestDb;

/// <summary>
/// 直接使用 QuestDbClient 执行原生表维护。
/// </summary>
public sealed class QuestDbTableClient
{
    private readonly QuestDbClient _client;

    /// <summary>
    /// 创建 QuestDB 表维护客户端。
    /// </summary>
    public QuestDbTableClient(QuestDbClient client)
    {
        _client = client ?? throw new ArgumentNullException(nameof(client));
    }

    /// <summary>将目录返回的原生类型映射为 CLR 类型，未识别的扩展类型保留字符串语义。</summary>
    public static Type GetClrType(string dataType) => dataType.Trim().ToUpperInvariant() switch
    {
        "BOOLEAN" => typeof(bool),
        "BYTE" => typeof(sbyte),
        "SHORT" => typeof(short),
        "INT" => typeof(int),
        "LONG" => typeof(long),
        "FLOAT" => typeof(float),
        "DOUBLE" => typeof(double),
        "DATE" or "TIMESTAMP" or "TIMESTAMP_NS" => typeof(DateTime),
        "BINARY" => typeof(byte[]),
        _ => typeof(string)
    };

    /// <summary>有界读取表目录，调用方可额外读取一行判断截断。</summary>
    public Task<TORM.DbQueryResult> GetTablesAsync(int maxRows, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxRows);
        var sql = QuestDbSqlBuilder.Instance.BuildPagedQuery("SELECT table_name FROM tables()", maxRows, 0);
        return _client.QueryRowsAsync(sql, maxRows, cancellationToken);
    }

    /// <summary>每表限额后合并读取列，表名按字面量转义，总行数仍由调用方控制。</summary>
    public Task<TORM.DbQueryResult> GetColumnsAsync(IReadOnlyList<string> tableNames, int maxRows, CancellationToken cancellationToken = default, int? maxRowsPerTable = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxRows);
        if (maxRowsPerTable.HasValue) ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxRowsPerTable.Value);
        if (tableNames.Count == 0) return Task.FromResult(new TORM.DbQueryResult([], []));
        var sql = string.Join(" UNION ALL ", tableNames.Select((name, index) =>
        {
            var query = $"SELECT {QuestDbSqlLiteralEncoder.Encode(name)} AS table_name, \"column\", type FROM table_columns({QuestDbSqlLiteralEncoder.Encode(name)})";
            return maxRowsPerTable.HasValue
                ? $"SELECT * FROM ({QuestDbSqlBuilder.Instance.BuildPagedQuery(query, Math.Min(maxRows, maxRowsPerTable.Value), 0)}) AS column_metadata_{index}"
                : query;
        }));
        return _client.QueryRowsAsync(QuestDbSqlBuilder.Instance.BuildPagedQuery(sql, maxRows, 0), maxRows, cancellationToken);
    }

    /// <summary>
    /// 确保实体对应的 QuestDB 表存在。
    /// </summary>
    public Task EnsureTableAsync<[System.Diagnostics.CodeAnalysis.DynamicallyAccessedMembers(System.Diagnostics.CodeAnalysis.DynamicallyAccessedMemberTypes.All)] T>(string? tableName = null, CancellationToken cancellationToken = default) where T : class
    {
        var schema = QuestDbSchema.FromType<T>();
        return EnsureTableAsync(schema, tableName, cancellationToken);
    }

    /// <summary>
    /// 使用已解析 schema 创建 QuestDB 表。
    /// </summary>
    public async Task EnsureTableAsync(QuestDbSchema schema, string? tableName = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(schema);
        var target = tableName ?? schema.Table.TableName;
        QuestDbIdentifier.Validate(target, nameof(tableName));
        var definitions = schema.Columns.Select(BuildColumnDefinition);
        var sql = $"CREATE TABLE IF NOT EXISTS {QuestDbIdentifier.Quote(target)} ({string.Join(", ", definitions)}) TIMESTAMP({QuestDbIdentifier.Quote(schema.Timestamp.Name)})";
        if (schema.Table.PartitionBy != QuestDbPartitionBy.None)
            sql += $" PARTITION BY {schema.Table.PartitionBy.ToString().ToUpperInvariant()}";
        if (!string.IsNullOrWhiteSpace(schema.Table.Ttl))
            sql += $" TTL {schema.Table.Ttl}";
        if (schema.Table.Wal)
            sql += " WAL";
        if (!schema.Table.O3)
            sql += " DISABLE O3";
        await _client.ExecuteAsync(sql, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// 查询指定表是否存在。
    /// </summary>
    public async Task<bool> TableExistsAsync(string tableName, CancellationToken cancellationToken = default)
    {
        QuestDbIdentifier.Validate(tableName, nameof(tableName));
        var result = await _client.QueryAsync($"SELECT count(*) FROM tables() WHERE table_name = {QuestDbSqlLiteralEncoder.Encode(tableName)}", cancellationToken).ConfigureAwait(false);
        if (result.Dataset == null || result.Dataset.Count == 0 || result.Dataset[0].Count == 0)
            return false;
        var value = result.Dataset[0][0];
        return value is System.Text.Json.JsonElement element
            ? element.GetInt64() > 0
            : Convert.ToInt64(value, System.Globalization.CultureInfo.InvariantCulture) > 0;
    }

    /// <summary>
    /// 清空指定 QuestDB 表。
    /// </summary>
    public Task<long> TruncateAsync(string tableName, CancellationToken cancellationToken = default)
    {
        QuestDbIdentifier.Validate(tableName, nameof(tableName));
        return _client.ExecuteAsync($"TRUNCATE TABLE {QuestDbIdentifier.Quote(tableName)}", cancellationToken);
    }

    /// <summary>
    /// 删除指定 QuestDB 表。
    /// </summary>
    public Task<long> DropTableAsync(string tableName, CancellationToken cancellationToken = default)
    {
        QuestDbIdentifier.Validate(tableName, nameof(tableName));
        return _client.ExecuteAsync($"DROP TABLE IF EXISTS {QuestDbIdentifier.Quote(tableName)}", cancellationToken);
    }

    /// <summary>
    /// 构建字段、Symbol 或 timestamp 列定义。
    /// </summary>
    private static string BuildColumnDefinition(QuestDbColumnDefinition column)
    {
        var definition = $"{QuestDbIdentifier.Quote(column.Name)} {column.DataType}";
        if (column.Kind == QuestDbColumnKind.Symbol && column.Indexed) definition += " INDEX";
        if (column.Kind == QuestDbColumnKind.Symbol && !column.Cached) definition += " NOCACHE";
        return definition;
    }
}
