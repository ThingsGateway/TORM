using System.Text.RegularExpressions;

namespace TORM.TaosData;

/// <summary>
/// TDengine stable 普通列定义。
/// </summary>
/// <param name="Name">列名。</param>
/// <param name="DataType">TDengine 数据类型。</param>
public sealed record TdengineColumnDefinition(string Name, string DataType);

/// <summary>
/// TDengine stable TAG 定义。
/// </summary>
/// <param name="Name">TAG 名称。</param>
/// <param name="DataType">TDengine 数据类型。</param>
public sealed record TdengineTagDefinition(string Name, string DataType);

/// <summary>
/// TDengine stable 结构定义。
/// </summary>
/// <param name="Name">stable 名称。</param>
/// <param name="Columns">包含主时间列的普通列。</param>
/// <param name="Tags">至少一个 TAG。</param>
public sealed record TdengineStableDefinition(string Name, IReadOnlyList<TdengineColumnDefinition> Columns, IReadOnlyList<TdengineTagDefinition> Tags);

/// <summary>
/// 直接使用原生客户端维护 database、stable、subtable 和 KEEP。
/// </summary>
public sealed partial class TdengineSchemaClient
{
    private readonly TdengineClient _client;

    /// <summary>驱动类型表只建立一次，目录逐列解析不重复分配枚举数组。</summary>
    private static readonly Dictionary<string, Type> ColumnTypes = Enum.GetValues<TDengine.Driver.TDengineDataType>()
        .GroupBy(type => TDengine.Driver.TDengineConstant.GetFieldTypeName((sbyte)type), StringComparer.OrdinalIgnoreCase)
        .ToDictionary(group => group.Key, group => TDengine.Driver.TDengineConstant.ScanType((sbyte)group.First()), StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// 创建绑定单个 TDengine 原生连接的 schema 客户端。
    /// </summary>
    public TdengineSchemaClient(TdengineClient client)
    {
        _client = client ?? throw new ArgumentNullException(nameof(client));
    }

    /// <summary>复用底层驱动的类型名称和 CLR 扫描映射，不在业务层维护 TDengine 类型表。</summary>
    public static Type GetClrType(string dataType)
    {
        var name = dataType.Trim();
        var length = name.IndexOf('(');
        if (length >= 0) name = name[..length].TrimEnd();
        return name.Equals("JSON", StringComparison.OrdinalIgnoreCase) ? typeof(string) : ColumnTypes.GetValueOrDefault(name, typeof(string));
    }

    /// <summary>有界读取数据库目录，额外探测行由调用方预算决定。</summary>
    public DbQueryResult GetDatabases(int maxRows, CancellationToken cancellationToken = default)
        => _client.QueryRows("SHOW DATABASES", maxRows, cancellationToken);

    /// <summary>按行数上限等待数据库目录并释放查询结果。</summary>
    public ValueTask<DbQueryResult> GetDatabasesAsync(int maxRows, CancellationToken cancellationToken = default)
        => _client.QueryRowsAsync("SHOW DATABASES", maxRows, cancellationToken);

    /// <summary>读取当前数据库的超级表目录。</summary>
    public DbQueryResult GetStables(int maxRows, CancellationToken cancellationToken = default)
        => _client.QueryRows("SHOW STABLES", maxRows, cancellationToken);

    /// <summary>按行数上限等待当前数据库的超级表目录。</summary>
    public ValueTask<DbQueryResult> GetStablesAsync(int maxRows, CancellationToken cancellationToken = default)
        => _client.QueryRowsAsync("SHOW STABLES", maxRows, cancellationToken);

    /// <summary>读取当前数据库的普通表和子表目录。</summary>
    public DbQueryResult GetTables(int maxRows, CancellationToken cancellationToken = default)
        => _client.QueryRows("SHOW TABLES", maxRows, cancellationToken);

    /// <summary>按行数上限等待当前数据库的普通表和子表目录。</summary>
    public ValueTask<DbQueryResult> GetTablesAsync(int maxRows, CancellationToken cancellationToken = default)
        => _client.QueryRowsAsync("SHOW TABLES", maxRows, cancellationToken);

    /// <summary>读取列与 TAG 原始元数据，具体业务角色由调用方投影。</summary>
    public DbQueryResult GetColumns(string tableName, int maxRows, CancellationToken cancellationToken = default)
        => _client.QueryRows(DescribeTableSql(tableName), maxRows, cancellationToken);

    /// <summary>等待已校验的表的列与 TAG 元数据，达到行数上限即释放结果。</summary>
    public ValueTask<DbQueryResult> GetColumnsAsync(string tableName, int maxRows, CancellationToken cancellationToken = default)
        => _client.QueryRowsAsync(DescribeTableSql(tableName), maxRows, cancellationToken);

    /// <summary>为同步和异步读取生成带已校验表名的字段查询。</summary>
    private static string DescribeTableSql(string tableName) => $"DESCRIBE {QuoteIdentifier(tableName)}";

    /// <summary>
    /// 确保数据库存在。
    /// </summary>
    public long EnsureDatabase(string database)
    {
        return _client.Execute(CreateDatabaseSql(database));
    }

    /// <summary>等待目标数据库存在后再允许打开绑定该库的客户端。</summary>
    public ValueTask<long> EnsureDatabaseAsync(string database, CancellationToken cancellationToken = default)
        => _client.ExecuteAsync(CreateDatabaseSql(database), cancellationToken);

    /// <summary>生成建库语句，由同步和异步客户端共同使用。</summary>
    private static string CreateDatabaseSql(string database) => $"CREATE DATABASE IF NOT EXISTS {QuoteIdentifier(database)}";

    /// <summary>
    /// 确保 stable 按指定普通列和 TAG 定义存在。
    /// </summary>
    public long EnsureStable(TdengineStableDefinition definition)
        => _client.Execute(CreateStableSql(definition));

    /// <summary>提交超级表定义，并等待服务器确认。</summary>
    public ValueTask<long> EnsureStableAsync(TdengineStableDefinition definition, CancellationToken cancellationToken = default)
        => _client.ExecuteAsync(CreateStableSql(definition), cancellationToken);

    /// <summary>校验超级表定义并生成对应的建表语句。</summary>
    private static string CreateStableSql(TdengineStableDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        if (definition.Columns.Count == 0) throw new ArgumentException("TDengine stable requires at least one timestamp column.", nameof(definition));
        if (definition.Tags.Count == 0) throw new ArgumentException("TDengine stable requires at least one tag.", nameof(definition));
        var columns = definition.Columns.Select(column => $"{QuoteIdentifier(column.Name)} {ValidateDataType(column.DataType)}");
        var tags = definition.Tags.Select(tag => $"{QuoteIdentifier(tag.Name)} {ValidateDataType(tag.DataType)}");
        return $"CREATE STABLE IF NOT EXISTS {QuoteIdentifier(definition.Name)} ({string.Join(", ", columns)}) TAGS ({string.Join(", ", tags)})";
    }

    /// <summary>
    /// 确保子表使用指定 stable 和 TAG 值存在。
    /// </summary>
    public long EnsureSubtable(string subtable, string stable, IReadOnlyList<object?> tagValues)
        => _client.Execute(CreateSubtableSql(subtable, stable, tagValues));

    /// <summary>等待子表和 TAG 创建完成，后续写入可以直接引用子表。</summary>
    public ValueTask<long> EnsureSubtableAsync(string subtable, string stable, IReadOnlyList<object?> tagValues,
        CancellationToken cancellationToken = default)
        => _client.ExecuteAsync(CreateSubtableSql(subtable, stable, tagValues), cancellationToken);

    /// <summary>生成带引用校验和 TAG 值编码的子表创建语句。</summary>
    private static string CreateSubtableSql(string subtable, string stable, IReadOnlyList<object?> tagValues)
    {
        ArgumentNullException.ThrowIfNull(tagValues);
        if (tagValues.Count == 0) throw new ArgumentException("TDengine subtable requires tag values.", nameof(tagValues));
        return $"CREATE TABLE IF NOT EXISTS {QuoteIdentifier(subtable)} USING {QuoteIdentifier(stable)} TAGS ({string.Join(", ", tagValues.Select(TdengineSqlLiteralEncoder.Encode))})";
    }

    /// <summary>
    /// 设置 stable 的数据保留天数。
    /// </summary>
    public long SetKeep(string stable, int days)
        => _client.Execute(CreateKeepSql(stable, days));

    /// <summary>等待服务器保存合法的数据保留期限。</summary>
    public ValueTask<long> SetKeepAsync(string stable, int days, CancellationToken cancellationToken = default)
        => _client.ExecuteAsync(CreateKeepSql(stable, days), cancellationToken);

    /// <summary>使用已校验的保留天数生成超级表修改语句。</summary>
    private static string CreateKeepSql(string stable, int days)
    {
        if (days < 1) throw new ArgumentOutOfRangeException(nameof(days), days, "TDengine KEEP days must be positive.");
        return $"ALTER STABLE {QuoteIdentifier(stable)} KEEP {days}";
    }

    /// <summary>
    /// 校验并引用单段 TDengine 标识符。
    /// </summary>
    public static string QuoteIdentifier(string identifier)
    {
        if (string.IsNullOrWhiteSpace(identifier) || identifier.Length > 192 || !IdentifierPattern().IsMatch(identifier))
            throw new ArgumentException($"TDengine identifier '{identifier}' is invalid.", nameof(identifier));
        return $"`{identifier}`";
    }

    /// <summary>
    /// 校验 TDengine 列类型，阻止任意 SQL 结构进入 schema。
    /// </summary>
    private static string ValidateDataType(string dataType)
    {
        var normalized = dataType?.Trim().ToUpperInvariant();
        if (string.IsNullOrWhiteSpace(normalized) || !DataTypePattern().IsMatch(normalized))
            throw new ArgumentException($"TDengine data type '{dataType}' is invalid.", nameof(dataType));
        return normalized;
    }

    /// <summary>生成 TDengine 标识符校验表达式。</summary>
    [GeneratedRegex("^[A-Za-z_][A-Za-z0-9_]*$", RegexOptions.CultureInvariant)]
    private static partial Regex IdentifierPattern();

    /// <summary>生成 TDengine 数据类型白名单表达式。</summary>
    [GeneratedRegex("^(TIMESTAMP|BOOL|TINYINT|SMALLINT|INT|BIGINT|TINYINT UNSIGNED|SMALLINT UNSIGNED|INT UNSIGNED|BIGINT UNSIGNED|FLOAT|DOUBLE|BINARY\\([1-9][0-9]*\\)|VARCHAR\\([1-9][0-9]*\\)|NCHAR\\([1-9][0-9]*\\)|VARBINARY\\([1-9][0-9]*\\)|JSON|GEOMETRY\\([1-9][0-9]*\\))$", RegexOptions.CultureInvariant)]
    private static partial Regex DataTypePattern();
}
