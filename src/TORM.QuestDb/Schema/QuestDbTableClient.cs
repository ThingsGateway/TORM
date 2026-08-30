using QuestDbDriver;

namespace TORM.QuestDb;

/// <summary>
/// 直接使用 QuestDbClient 执行原生表维护，不实现 TORM ICodeFirst。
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
