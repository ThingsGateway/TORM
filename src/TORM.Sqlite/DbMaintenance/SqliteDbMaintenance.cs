//------------------------------------------------------------------------------
//  此代码版权声明为全文件覆盖，如有原作者特别声明，会在下方手动补充
//  此代码版权（除特别声明外的代码）归作者本人Diego所有
//  源代码使用协议遵循本仓库的开源协议及附加协议
//  Gitee源代码仓库：https://gitee.com/diego2098/ThingsGateway
//  Github源代码仓库：https://github.com/kimdiego2098/ThingsGateway
//  使用文档：https://thingsgateway.cn/
//  QQ群：605534569
//------------------------------------------------------------------------------

using System.Text;
using System.Text.RegularExpressions;

namespace TORM;

/// <summary>
/// SQLite数据库维护实现
/// </summary>
public sealed partial class SqliteDbMaintenance : DbMaintenanceBase
{
    private readonly string? _journalMode;
    private readonly string? _synchronous;

    /// <summary>
    /// 构造函数
    /// </summary>
    /// <param name="ado">ADO操作对象</param>
    /// <param name="dbProvider">数据库提供程序</param>
    public SqliteDbMaintenance(IAdo ado, IDbProvider dbProvider) : base(ado, dbProvider)
    {
        var options = NormalizeConnectionString(ado.ConnectionConfig.ConnectionString);
        _journalMode = options.JournalMode;
        _synchronous = options.Synchronous;
        // 驱动可能不支持直接在连接字符串中设置日志模式和同步模式，因此先提取并移除相关参数，后续通过 PRAGMA 命令设置
        ado.ConnectionConfig.ConnectionString = options.CleanedConnectionString;
    }

    /// <summary>
    /// 日志模式（如 WAL、DELETE、MEMORY、OFF 等），null 表示未指定
    /// </summary>
    public string? JournalMode => _journalMode;

    /// <summary>
    /// SQLite 同步模式（如 OFF、NORMAL、FULL、EXTRA 等），null 表示未指定
    /// </summary>
    public string? Synchronous => _synchronous;

    /// <inheritdoc/>
    public override async Task CreateDatabaseAsync(CancellationToken cancellationToken = default)
    {
        // SQLite数据库文件在连接时自动创建，无需额外操作
        var dir = GetDatabaseFilePath(Ado.ConnectionConfig.ConnectionString);
        // 解析目录
        var directory = Path.GetDirectoryName(dir);
        if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
        {
            Directory.CreateDirectory(directory);
        }

        if (!string.IsNullOrEmpty(_journalMode))
        {
            await SetJournalModeAsync(_journalMode, cancellationToken).ConfigureAwait(false);
        }

        if (!string.IsNullOrEmpty(_synchronous))
        {
            await SetSynchronousAsync(_synchronous, cancellationToken).ConfigureAwait(false);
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

    private static string? GetDatabaseFilePath(string connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
            return null;

        // 正则匹配 Data Source=xxx;
        var match = SqlitePath().Match(connectionString);
        if (!match.Success)
            return null;

        var path = match.Groups["path"].Value.Trim();

        // 内存数据库特殊处理
        if (path.Equals(":memory:", StringComparison.OrdinalIgnoreCase))
            return null;

        return path;
    }

    internal static string CleanConnectionString(string connectionString)
    {
        return NormalizeConnectionString(connectionString).CleanedConnectionString;
    }

    internal static (string CleanedConnectionString, string? JournalMode, string? Synchronous) NormalizeConnectionString(string connectionString)
    {
        var (journalMode, cleanedConnectionString) = ParseAndRemoveJournalMode(connectionString);
        var (synchronous, finalConnectionString) = ParseAndRemoveSynchronous(cleanedConnectionString);
        return (finalConnectionString, journalMode, synchronous);
    }

    private static (string? JournalMode, string CleanedConnectionString) ParseAndRemoveJournalMode(string connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
            return (null, connectionString);

        var match = JournalModeRegex().Match(connectionString);
        if (match.Success)
        {
            var journalMode = match.Groups["mode"].Value.Trim();
            var cleaned = JournalModeRegex().Replace(connectionString, "").Trim();
            while (cleaned.Contains(";;"))
                cleaned = cleaned.Replace(";;", ";");
            cleaned = cleaned.TrimStart(';').TrimEnd(';');
            return (journalMode, cleaned);
        }

        return (null, connectionString);
    }

    private static (string? Synchronous, string CleanedConnectionString) ParseAndRemoveSynchronous(string connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
            return (null, connectionString);

        var match = SynchronousRegex().Match(connectionString);
        if (match.Success)
        {
            var synchronous = match.Groups["mode"].Value.Trim();
            var cleaned = SynchronousRegex().Replace(connectionString, "").Trim();
            while (cleaned.Contains(";;"))
                cleaned = cleaned.Replace(";;", ";");
            cleaned = cleaned.TrimStart(';').TrimEnd(';');
            return (synchronous, cleaned);
        }

        return (null, connectionString);
    }

    /// <inheritdoc/>
    public override async Task<bool> TableExistsAsync(string tableName, CancellationToken cancellationToken = default)
    {
        var sql = "SELECT COUNT(1) FROM sqlite_master WHERE type='table' AND name=@tableName";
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
    public override async Task CreateTableAsync(string tableName, List<DbColumnInfo> columns, CancellationToken cancellationToken = default)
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
    public override async Task AddColumnAsync(string tableName, DbColumnInfo column, CancellationToken cancellationToken = default)
    {
        var sb = new StringBuilder(256);
        sb.Append($"ALTER TABLE {DbProvider.QuoteName(tableName)} ADD COLUMN {DbProvider.QuoteName(column.ColumnName)} {column.DbTypeName}");
        if (!column.IsNullable) sb.Append(" NOT NULL DEFAULT ''");
        await Ado.ExecuteNonQueryAsync(sb.ToString(), null, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public override async Task<bool> DropTableAsync(string tableName, CancellationToken cancellationToken = default)
    {
        var sql = $"DROP TABLE IF EXISTS {DbProvider.QuoteName(tableName)}";
        await Ado.ExecuteNonQueryAsync(sql, null, cancellationToken).ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc/>
    public override async Task<bool> TruncateTableAsync(string tableName, CancellationToken cancellationToken = default)
    {
        var columns = await GetColumnInfosAsync(tableName, cancellationToken).ConfigureAwait(false);
        if (columns.Count == 0)
            return false;

        await DropTableAsync(tableName, cancellationToken).ConfigureAwait(false);
        await CreateTableAsync(tableName, columns, cancellationToken).ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc/>
    public override async Task CreateIndexAsync(string tableName, string indexName, IReadOnlyList<string> columns, bool isUnique = false, IReadOnlyList<OrderByType>? orderByTypes = null, CancellationToken cancellationToken = default)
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
    public override async Task<bool> IndexExistsAsync(string indexName, CancellationToken cancellationToken = default)
    {
        var sql = "SELECT COUNT(1) FROM sqlite_master WHERE type='index' AND name=@indexName";
        var param = Ado.CreateParameter("@indexName", indexName);
        var result = await Ado.ExecuteScalarAsync(sql, [param], cancellationToken).ConfigureAwait(false);
        return Convert.ToInt64(result) > 0;
    }

    /// <inheritdoc/>
    public override async Task<List<DbIndexInfo>> GetIndexInfosAsync(string tableName, CancellationToken cancellationToken = default)
    {
        var sql = $"PRAGMA index_list('{tableName.Replace("'", "''")}')";
        var indexes = new List<DbIndexInfo>();
        var indexData = new List<(string Name, bool IsUnique)>();

        using (var reader = await Ado.ExecuteReaderAsync(sql, null, cancellationToken).ConfigureAwait(false))
        {
            while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
            {
                var indexName = reader["name"]?.ToString() ?? string.Empty;
                var isUnique = Convert.ToInt64(reader["unique"]) == 1;
                var isPrimaryKey = reader["origin"]?.ToString() == "c";

                if (isPrimaryKey)
                    continue;

                indexData.Add((indexName, isUnique));
            }
        }

        foreach (var (indexName, isUnique) in indexData)
        {
            var indexInfo = new DbIndexInfo
            {
                IndexName = indexName,
                TableName = tableName,
                IsUnique = isUnique,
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

            indexes.Add(indexInfo);
        }

        return indexes;
    }

    [GeneratedRegex(@"Data Source\s*=\s*(?<path>[^;]+)", RegexOptions.IgnoreCase, "zh-CN")]
    private static partial Regex SqlitePath();

    [GeneratedRegex(@"Journal\s*Mode\s*=\s*(?<mode>[^;]+)", RegexOptions.IgnoreCase, "zh-CN")]
    private static partial Regex JournalModeRegex();

    [GeneratedRegex(@"Synchronous\s*=\s*(?<mode>[^;]+)", RegexOptions.IgnoreCase, "zh-CN")]
    private static partial Regex SynchronousRegex();
}
