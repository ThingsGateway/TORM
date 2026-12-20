

using System.Data.Common;
using System.Text;

namespace TORM;

/// <summary>
/// SQLite数据库维护实现
/// </summary>
public sealed class SqliteDbMaintenance : DbMaintenanceBase
{
    /// <summary>
    /// 构造函数
    /// </summary>
    /// <param name="ado">ADO操作对象</param>
    /// <param name="dbProvider">数据库提供程序</param>
    public SqliteDbMaintenance(AdoProvider ado, IDbProvider dbProvider) : base(ado, dbProvider)
    {
    }

    /// <summary>按当前配置取得驱动已解析的数据源和 PRAGMA 选项，避免配置切换后仍读取旧值。</summary>
    private SqliteConnectionOptions Options
    {
        get
        {
            var connectionString = Ado.ConnectionConfig.ConnectionString;
            return DbProvider is SqliteProvider sqlite
                ? sqlite.GetConnectionOptions(connectionString)
                : NormalizeConnectionString(connectionString);
        }
    }

    /// <summary>
    /// 日志模式（如 WAL、DELETE、MEMORY、OFF 等），null 表示未指定
    /// </summary>
    public string? JournalMode => Options.JournalMode;

    /// <summary>
    /// SQLite 同步模式（如 OFF、NORMAL、FULL、EXTRA 等），null 表示未指定
    /// </summary>
    public string? Synchronous => Options.Synchronous;

    /// <summary>SQLite 默认主数据库名称固定为 main。</summary>
    public override Task<string> GetDatabaseNameAsync(CancellationToken cancellationToken = default) => Task.FromResult("main");

    /// <summary>使用 SQLite 的 VACUUM INTO 创建一致快照，路径参数化且目标文件必须尚未存在。</summary>
    public override async Task BackupDatabaseAsync(string destinationPath, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(destinationPath);
        await Ado.ExecuteNonQueryAsync("VACUUM INTO @destination;", [Ado.CreateParameter("@destination", destinationPath)], cancellationToken).ConfigureAwait(false);
    }

    /// <summary>从包含 WAL 配置的原始连接串读取数据源，未指定时返回空值。</summary>
    public static string? GetDataSource(string connectionString)
        => GetDataSource(new DbConnectionStringBuilder { ConnectionString = connectionString });

    /// <summary>沿用原串中数据源别名的出现顺序，保留引号内的路径内容。</summary>
    private static string? GetDataSource(DbConnectionStringBuilder builder)
    {
        var key = FindOptionKey(builder, "DataSource", "Filename");
        return key is null ? null : Convert.ToString(builder[key], System.Globalization.CultureInfo.InvariantCulture);
    }

    /// <summary>替换数据源的全部别名，保留 WAL、同步策略和其他连接选项。</summary>
    public static string WithDataSource(string connectionString, string dataSource)
    {
        var builder = new DbConnectionStringBuilder { ConnectionString = connectionString };
        while (FindOptionKey(builder, "DataSource", "Filename") is { } key) builder.Remove(key);
        builder["Data Source"] = dataSource;
        return builder.ConnectionString;
    }

    /// <inheritdoc/>
    public override async Task<DbQueryResult> GetObjectMetadataAsync(string? keyword, int maxRows, CancellationToken cancellationToken = default)
    {
        var result = await Ado.QueryRowsAsync("SELECT name, type FROM sqlite_master WHERE type IN ('table', 'view') AND instr(lower(name), lower(@keyword)) > 0 ORDER BY name", maxRows, [Ado.CreateParameter("@keyword", keyword ?? string.Empty)], cancellationToken).ConfigureAwait(false);
        return new DbQueryResult(["TABLE_SCHEMA", "TABLE_NAME", "TABLE_TYPE"], result.Rows.Select(row => (IReadOnlyList<object?>)new object?[] { null, row[0], row[1] }).ToArray());
    }

    /// <inheritdoc/>
    public override async Task<DbQueryResult> GetColumnMetadataAsync(IReadOnlyList<(string? Schema, string Name)> tables, int maxRows, CancellationToken cancellationToken = default, int? maxRowsPerTable = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxRows);
        if (maxRowsPerTable.HasValue) ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxRowsPerTable.Value);
        var rows = new List<IReadOnlyList<object?>>(Math.Min(maxRows, 512));
        foreach (var table in tables)
        {
            if (rows.Count >= maxRows) break;
            var metadata = await Ado.QueryRowsAsync($"PRAGMA table_info({DbProvider.QuoteName(table.Name)})", Math.Min(maxRows - rows.Count, maxRowsPerTable ?? maxRows), cancellationToken: cancellationToken).ConfigureAwait(false);
            foreach (var row in metadata.Rows)
                rows.Add(new object?[] { table.Schema, table.Name, row[1], row[2], Convert.ToInt32(row[3]) == 0 ? "YES" : "NO", row[0] });
        }
        return new DbQueryResult(["TABLE_SCHEMA", "TABLE_NAME", "COLUMN_NAME", "DATA_TYPE", "IS_NULLABLE", "ORDINAL_POSITION"], rows);
    }

    /// <inheritdoc/>
    public override async Task CreateDatabaseAsync(CancellationToken cancellationToken = default)
    {
        var options = Options;
        var directory = Path.GetDirectoryName(options.DataSource?.Trim());
        if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
        {
            Directory.CreateDirectory(directory);
        }

        if (!string.IsNullOrEmpty(options.JournalMode))
        {
            await SetJournalModeAsync(options.JournalMode, cancellationToken).ConfigureAwait(false);
        }

        if (!string.IsNullOrEmpty(options.Synchronous))
        {
            await SetSynchronousAsync(options.Synchronous, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// 设置日志模式
    /// </summary>
    /// <param name="mode">日志模式（如 WAL、DELETE、MEMORY、OFF、PERSIST、TRUNCATE）</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns>是否成功设置</returns>
    public async Task<bool> SetJournalModeAsync(string mode, CancellationToken cancellationToken = default)
    {
        try
        {
            var result = (await Ado.ExecuteScalarAsync($"PRAGMA journal_mode={mode};", null, cancellationToken).ConfigureAwait(false))?.ToString();

            return result?.Equals(mode, StringComparison.OrdinalIgnoreCase) == true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// 设置同步模式
    /// </summary>
    /// <param name="mode">同步模式（如 OFF、NORMAL、FULL、EXTRA）</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns>是否成功设置</returns>
    public async Task<bool> SetSynchronousAsync(string mode, CancellationToken cancellationToken = default)
    {
        try
        {
            await Ado.ExecuteNonQueryAsync($"PRAGMA synchronous={mode};", null, cancellationToken).ConfigureAwait(false);
            return true;
        }
        catch
        {
            return false;
        }
    }

    internal static string CleanConnectionString(string connectionString)
    {
        return NormalizeConnectionString(connectionString).CleanedConnectionString;
    }

    /// <summary>一次解析同时取得文件路径、驱动连接串和需要单独设置的 SQLite 选项。</summary>
    internal static SqliteConnectionOptions NormalizeConnectionString(string connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
            return new(connectionString, connectionString, null, null, null);

        var builder = new DbConnectionStringBuilder { ConnectionString = connectionString };
        var source = GetDataSource(builder);
        var journalMode = RemoveOption(builder, "JournalMode");
        var synchronous = RemoveOption(builder, "Synchronous");
        return new(connectionString, builder.ConnectionString, source, journalMode, synchronous);
    }

    /// <summary>
    /// 从结构化连接串中读取并移除指定选项，返回值供数据库创建后应用 PRAGMA。
    /// </summary>
    private static string? RemoveOption(DbConnectionStringBuilder builder, string name)
    {
        var key = FindOptionKey(builder, name);
        if (key == null)
            return null;

        var value = Convert.ToString(builder[key], System.Globalization.CultureInfo.InvariantCulture)?.Trim();
        builder.Remove(key);
        return string.IsNullOrWhiteSpace(value) ? null : value;
    }

    /// <summary>
    /// 按忽略空格和大小写的规则查找连接串选项原始键名。
    /// </summary>
    private static string? FindOptionKey(DbConnectionStringBuilder builder, string name, string? alias = null)
    {
        foreach (string key in builder.Keys)
        {
            var normalized = key.Replace(" ", string.Empty, StringComparison.Ordinal);
            if (normalized.Equals(name, StringComparison.OrdinalIgnoreCase) ||
                normalized.Equals(alias, StringComparison.OrdinalIgnoreCase))
                return key;
        }
        return null;
    }

    /// <summary>SQLite 表标识符不区分大小写，存在性检查必须接受同一物理表的大小写别名。</summary>
    public override async Task<bool> TableExistsAsync(string tableName, CancellationToken cancellationToken = default)
    {
        var sql = "SELECT COUNT(1) FROM sqlite_master WHERE type='table' AND name=@tableName COLLATE NOCASE";
        var param = Ado.CreateParameter("@tableName", tableName);
        var result = await Ado.ExecuteScalarAsync(sql, [param], cancellationToken).ConfigureAwait(false);
        return Convert.ToInt64(result) > 0;
    }

    /// <inheritdoc/>
    public override async Task<List<string>> GetTableNamesAsync(CancellationToken cancellationToken = default)
    {
        var sql = "SELECT name FROM sqlite_master WHERE type='table' AND name NOT LIKE 'sqlite_%' ORDER BY name";
        var tables = new List<string>();
        using var reader = await Ado.ExecuteReaderAsync(sql, null, cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            tables.Add(reader.GetString(0));
        }
        return tables;
    }

    /// <inheritdoc/>
    public override async Task<List<string>> GetTableNamesByPatternAsync(string pattern, CancellationToken cancellationToken = default)
    {
        var sql = $"SELECT name FROM sqlite_master WHERE type='table' AND name NOT LIKE 'sqlite_%' AND name LIKE '{pattern.Replace("'", "''")}' ORDER BY name";
        var tables = new List<string>();
        using var reader = await Ado.ExecuteReaderAsync(sql, null, cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            tables.Add(reader.GetString(0));
        }
        return tables;
    }

    /// <inheritdoc/>
    public override async Task<List<DbColumnInfo>> GetColumnInfosAsync(string tableName, CancellationToken cancellationToken = default)
    {
        var sql = $"PRAGMA table_info('{tableName.Replace("'", "''")}')";
        var columns = new List<DbColumnInfo>();
        using var reader = await Ado.ExecuteReaderAsync(sql, null, cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            columns.Add(new DbColumnInfo
            {
                ColumnName = reader["name"]?.ToString() ?? string.Empty,
                DbTypeName = reader["type"]?.ToString() ?? string.Empty,
                IsNullable = Convert.ToInt64(reader["notnull"]) == 0,
                IsPrimaryKey = Convert.ToInt64(reader["pk"]) > 0,
            });
        }
        return columns;
    }

    /// <inheritdoc/>
    protected override async Task CreateTableCoreAsync(string tableName, List<DbColumnInfo> columns, CancellationToken cancellationToken)
    {
        var sb = new StringBuilder(Math.Max(columns.Count, 1) * 64);
        sb.Append($"CREATE TABLE IF NOT EXISTS {DbProvider.QuoteName(tableName)} (");
        var pkColumns = columns.Where(c => c.IsPrimaryKey).ToList();
        bool useInlinePK = pkColumns.Count == 1;

        for (int i = 0; i < columns.Count; i++)
        {
            var col = columns[i];
            if (i > 0) sb.Append(", ");
            sb.Append($"{DbProvider.QuoteName(col.ColumnName)} {col.DbTypeName}");
            if (col.IsPrimaryKey && useInlinePK) sb.Append(" PRIMARY KEY");
            if (col.IsIdentity && useInlinePK) sb.Append(" AUTOINCREMENT");
            if (!col.IsNullable && !col.IsPrimaryKey) sb.Append(" NOT NULL");
        }
        if (pkColumns.Count > 1)
        {
            sb.Append($", PRIMARY KEY ({string.Join(", ", pkColumns.Select(c => DbProvider.QuoteName(c.ColumnName)))})");
        }
        sb.Append(')');
        await Ado.ExecuteNonQueryAsync(sb.ToString(), null, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    protected override async Task AddColumnCoreAsync(string tableName, DbColumnInfo column, CancellationToken cancellationToken)
    {
        var sb = new StringBuilder(256);
        sb.Append($"ALTER TABLE {DbProvider.QuoteName(tableName)} ADD COLUMN {DbProvider.QuoteName(column.ColumnName)} {column.DbTypeName}");
        if (!column.IsNullable)
        {
            sb.Append(" NOT NULL DEFAULT ");
            sb.Append(GetAddColumnDefault(column));
        }
        await Ado.ExecuteNonQueryAsync(sb.ToString(), null, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// 为 SQLite 新增的非空列生成可应用于已有数据的默认值；SQLite 无独立日期类型，须按 CLR 类型区分 TEXT 列语义。
    /// </summary>
    private static string GetAddColumnDefault(DbColumnInfo column)
    {
        // TEXT 既承载字符串也承载日期时间，非字符串 CLR 类型不能使用空字符串默认，否则读取转换必然失败。
        if (column.ClrType != null && column.ClrType != typeof(string))
        {
            var clrType = Nullable.GetUnderlyingType(column.ClrType) ?? column.ClrType;
            if (clrType == typeof(DateTime)) return "'0001-01-01 00:00:00'";
            if (clrType == typeof(DateTimeOffset)) return "'0001-01-01T00:00:00+00:00'";
            if (clrType == typeof(TimeSpan)) return "'00:00:00'";
            if (clrType == typeof(Guid)) return "'00000000-0000-0000-0000-000000000000'";
            if (clrType == typeof(bool)) return "0";
        }
        var normalized = column.DbTypeName.ToUpperInvariant();
        if (normalized.Contains("CHAR") || normalized.Contains("TEXT") || normalized.Contains("CLOB"))
            return "''";
        if (normalized.Contains("BLOB"))
            return "X''";
        if (normalized.Contains("REAL") || normalized.Contains("FLOA") || normalized.Contains("DOUB") || normalized.Contains("DECIMAL"))
            return "0.0";
        return "0";
    }

    /// <inheritdoc/>
    protected override async Task<bool> DropTableCoreAsync(string tableName, CancellationToken cancellationToken)
    {
        var sql = $"DROP TABLE IF EXISTS {DbProvider.QuoteName(tableName)}";
        await Ado.ExecuteNonQueryAsync(sql, null, cancellationToken).ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc/>
    protected override async Task<bool> TruncateTableCoreAsync(string tableName, CancellationToken cancellationToken)
    {
        if (!await TableExistsAsync(tableName, cancellationToken).ConfigureAwait(false))
            return false;
        var ownTransaction = Ado.Transaction == null;
        if (ownTransaction)
            await Ado.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await Ado.ExecuteNonQueryAsync($"DELETE FROM {DbProvider.QuoteName(tableName)}", null, cancellationToken).ConfigureAwait(false);
            if (await TableExistsAsync("sqlite_sequence", cancellationToken).ConfigureAwait(false))
                await Ado.ExecuteNonQueryAsync("DELETE FROM sqlite_sequence WHERE name = @table COLLATE NOCASE", [DbProvider.CreateParameter("@table", tableName)], cancellationToken).ConfigureAwait(false);
            if (ownTransaction)
                await Ado.CommitTransactionAsync(cancellationToken).ConfigureAwait(false);
            return true;
        }
        catch
        {
            if (ownTransaction && Ado.Transaction != null)
                await Ado.RollbackTransactionAsync(CancellationToken.None).ConfigureAwait(false);
            throw;
        }
    }

    /// <inheritdoc/>
    protected override async Task CreateIndexCoreAsync(string tableName, string indexName, IReadOnlyList<string> columns, bool isUnique, IReadOnlyList<OrderByType>? orderByTypes, CancellationToken cancellationToken)
    {
        if (columns == null || columns.Count == 0)
            throw new ArgumentException("Index must contain at least one column", nameof(columns));

        var sb = new StringBuilder(256);
        sb.Append("CREATE ");
        if (isUnique) sb.Append("UNIQUE ");
        sb.Append($"INDEX IF NOT EXISTS {DbProvider.QuoteName(indexName)} ON {DbProvider.QuoteName(tableName)} (");
        for (int i = 0; i < columns.Count; i++)
        {
            if (i > 0) sb.Append(", ");
            sb.Append(DbProvider.QuoteName(columns[i]));
            if (orderByTypes != null && i < orderByTypes.Count && orderByTypes[i] == OrderByType.Desc)
                sb.Append(" DESC");
        }
        sb.Append(')');
        await Ado.ExecuteNonQueryAsync(sb.ToString(), null, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public override async Task<bool> IndexExistsAsync(string tableName, string indexName, string? schema = null, CancellationToken cancellationToken = default)
    {
        var schemaName = schema ?? "main";
        var masterTable = string.Equals(schemaName, "temp", StringComparison.OrdinalIgnoreCase)
            ? "sqlite_temp_master"
            : $"{DbProvider.QuoteName(schemaName)}.sqlite_master";
        var sql = $"SELECT COUNT(1) FROM {masterTable} WHERE type='index' AND tbl_name=@tableName COLLATE NOCASE AND name=@indexName COLLATE NOCASE";
        var parameters = new[]
        {
            Ado.CreateParameter("@tableName", tableName),
            Ado.CreateParameter("@indexName", indexName),
        };
        var result = await Ado.ExecuteScalarAsync(sql, parameters, cancellationToken).ConfigureAwait(false);
        return Convert.ToInt64(result) > 0;
    }

    /// <summary>索引名在库内唯一，先核对物理表归属；限定 main，避免同名临时索引遮蔽目标。</summary>
    protected override async Task<bool> DropIndexCoreAsync(string tableName, string indexName, CancellationToken cancellationToken)
    {
        if (!await IndexExistsAsync(tableName, indexName, cancellationToken: cancellationToken).ConfigureAwait(false))
            return false;
        await Ado.ExecuteNonQueryAsync($"DROP INDEX IF EXISTS main.{DbProvider.QuoteName(indexName)}", null, cancellationToken).ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc/>
    public override async Task<List<DbIndexInfo>> GetIndexInfosAsync(string tableName, CancellationToken cancellationToken = default)
    {
        var sql = $"PRAGMA index_list('{tableName.Replace("'", "''")}')";
        var indexes = new List<DbIndexInfo>();
        var indexData = new List<(string Name, bool IsUnique, bool IsPartial)>();

        using (var reader = await Ado.ExecuteReaderAsync(sql, null, cancellationToken).ConfigureAwait(false))
        {
            while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
            {
                var indexName = reader["name"]?.ToString() ?? string.Empty;
                var isUnique = Convert.ToInt64(reader["unique"]) == 1;
                var isPartial = Convert.ToInt64(reader["partial"]) == 1;
                var isPrimaryKey = string.Equals(reader["origin"]?.ToString(), "pk", StringComparison.OrdinalIgnoreCase);

                if (isPrimaryKey)
                    continue;

                indexData.Add((indexName, isUnique, isPartial));
            }
        }

        foreach (var (indexName, isUnique, isPartial) in indexData)
        {
            var indexInfo = new DbIndexInfo
            {
                IndexName = indexName,
                TableName = tableName,
                IsUnique = isUnique,
                IsPartial = isPartial,
                IsPrimaryKey = false,
                Columns = []
            };

            var indexColumnsSql = $"PRAGMA index_info('{indexName.Replace("'", "''")}')";
            using var colReader = await Ado.ExecuteReaderAsync(indexColumnsSql, null, cancellationToken).ConfigureAwait(false);
            while (await colReader.ReadAsync(cancellationToken).ConfigureAwait(false))
            {
                var colName = colReader["name"]?.ToString();
                if (!string.IsNullOrEmpty(colName))
                {
                    indexInfo.Columns.Add(colName);
                }
            }

            var indexOrderSql = $"PRAGMA index_xinfo('{indexName.Replace("'", "''")}')";
            using var orderReader = await Ado.ExecuteReaderAsync(indexOrderSql, null, cancellationToken).ConfigureAwait(false);
            while (await orderReader.ReadAsync(cancellationToken).ConfigureAwait(false))
            {
                var colName = orderReader["name"]?.ToString();
                if (!string.IsNullOrEmpty(colName))
                    indexInfo.OrderByTypes.Add(Convert.ToInt64(orderReader["desc"]) == 1 ? OrderByType.Desc : OrderByType.Asc);
            }

            indexes.Add(indexInfo);
        }

        return indexes;
    }

}

/// <summary>同一条原始连接串的不可变解析结果，区分驱动支持的选项与打开连接后应用的设置。</summary>
internal sealed class SqliteConnectionOptions(string connectionString, string cleanedConnectionString,
    string? dataSource, string? journalMode, string? synchronous)
{
    /// <summary>用于检查客户端是否切换了配置，包含尚未移除的 SQLite 扩展选项。</summary>
    internal string ConnectionString { get; } = connectionString;
    /// <summary>驱动和连接池共用的规范化连接串。</summary>
    internal string CleanedConnectionString { get; } = cleanedConnectionString;
    /// <summary>创建目录时使用的数据源，未指定时为空。</summary>
    internal string? DataSource { get; } = dataSource;
    /// <summary>由数据库维护阶段应用的日志模式。</summary>
    internal string? JournalMode { get; } = journalMode;
    /// <summary>由数据库维护阶段应用的同步模式。</summary>
    internal string? Synchronous { get; } = synchronous;
}
