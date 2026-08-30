//------------------------------------------------------------------------------
//  此代码版权声明为全文件覆盖，如有原作者特别声明，会在下方手动补充
//  此代码版权（除特别声明外的代码）归作者本人Diego所有
//  源代码使用协议遵循本仓库的开源协议及附加协议
//  Gitee源代码仓库：https://gitee.com/diego2098/ThingsGateway
//  Github源代码仓库：https://github.com/kimdiego2098/ThingsGateway
//  使用文档：https://runtime.thingsgateway.cn/
//  QQ群：605534569
//------------------------------------------------------------------------------

using MySqlConnector;

using System.Text;

namespace TORM;

/// <summary>
/// MySQL数据库维护实现
/// </summary>
public sealed class MySqlDbMaintenance : DbMaintenanceBase
{
    /// <summary>
    /// 构造函数
    /// </summary>
    /// <param name="ado">ADO操作对象</param>
    /// <param name="dbProvider">数据库提供程序</param>
    public MySqlDbMaintenance(IAdo ado, IDbProvider dbProvider) : base(ado, dbProvider)
    {
    }

    /// <inheritdoc/>
    public override async Task CreateDatabaseAsync(CancellationToken cancellationToken = default)
    {
        var connBuilder = new MySqlConnectionStringBuilder(Ado.ConnectionConfig.ConnectionString);
        var dbName = connBuilder.Database;
        if (string.IsNullOrEmpty(dbName)) return;

        connBuilder.Database = string.Empty;
        using var conn = DbProvider.CreateConnection(connBuilder.ConnectionString);
        await conn.OpenAsync(cancellationToken).ConfigureAwait(false);

        using var cmd = conn.CreateCommand();
        cmd.CommandText = $"CREATE DATABASE IF NOT EXISTS `{dbName}` DEFAULT CHARACTER SET utf8mb4 COLLATE utf8mb4_general_ci";
        await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public override async Task<bool> TableExistsAsync(string tableName, CancellationToken cancellationToken = default)
    {
        var connBuilder = new MySqlConnectionStringBuilder(Ado.ConnectionConfig.ConnectionString);
        var sql = "SELECT COUNT(1) FROM information_schema.TABLES WHERE TABLE_SCHEMA=@dbName AND TABLE_NAME=@tableName";
        var parameters = new[]
        {
            Ado.CreateParameter("@dbName", connBuilder.Database),
            Ado.CreateParameter("@tableName", tableName),
        };
        var result = await Ado.ExecuteScalarAsync(sql, parameters, cancellationToken).ConfigureAwait(false);
        return Convert.ToInt64(result) > 0;
    }

    /// <inheritdoc/>
    public override async Task<List<string>> GetTableNamesAsync(CancellationToken cancellationToken = default)
    {
        var sql = "SHOW TABLES";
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
        var connBuilder = new MySqlConnectionStringBuilder(Ado.ConnectionConfig.ConnectionString);
        var sql = "SELECT table_name FROM information_schema.tables WHERE table_schema = @dbName AND table_name LIKE @pattern ORDER BY table_name";
        var parameters = new[]
        {
            Ado.CreateParameter("@dbName", connBuilder.Database),
            Ado.CreateParameter("@pattern", pattern),
        };
        var tables = new List<string>();
        using var reader = await Ado.ExecuteReaderAsync(sql, parameters, cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            tables.Add(reader.GetString(0));
        }
        return tables;
    }

    /// <inheritdoc/>
    public override async Task<List<DbColumnInfo>> GetColumnInfosAsync(string tableName, CancellationToken cancellationToken = default)
    {
        var connBuilder = new MySqlConnectionStringBuilder(Ado.ConnectionConfig.ConnectionString);
        var sql = @"SELECT COLUMN_NAME, COLUMN_TYPE, IS_NULLABLE, COLUMN_KEY, EXTRA
                     FROM information_schema.COLUMNS
                     WHERE TABLE_SCHEMA=@dbName AND TABLE_NAME=@tableName
                     ORDER BY ORDINAL_POSITION";
        var parameters = new[]
        {
            Ado.CreateParameter("@dbName", connBuilder.Database),
            Ado.CreateParameter("@tableName", tableName),
        };
        var columns = new List<DbColumnInfo>();
        using var reader = await Ado.ExecuteReaderAsync(sql, parameters, cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            columns.Add(new DbColumnInfo
            {
                ColumnName = reader["COLUMN_NAME"]?.ToString() ?? string.Empty,
                DbTypeName = reader["COLUMN_TYPE"]?.ToString() ?? string.Empty,
                IsNullable = string.Equals(reader["IS_NULLABLE"]?.ToString(), "YES", StringComparison.OrdinalIgnoreCase),
                IsPrimaryKey = string.Equals(reader["COLUMN_KEY"]?.ToString(), "PRI", StringComparison.OrdinalIgnoreCase),
                IsIdentity = reader["EXTRA"]?.ToString()?.Contains("auto_increment", StringComparison.OrdinalIgnoreCase) == true,
            });
        }
        return columns;
    }

    /// <inheritdoc/>
    public override async Task CreateTableAsync(string tableName, List<DbColumnInfo> columns, CancellationToken cancellationToken = default)
    {
        var sb = new StringBuilder(Math.Max(columns.Count, 1) * 64);
        sb.Append($"CREATE TABLE IF NOT EXISTS {DbProvider.QuoteName(tableName)} (");
        var pkColumns = new List<string>();
        for (int i = 0; i < columns.Count; i++)
        {
            var col = columns[i];
            if (i > 0) sb.Append(", ");
            sb.Append($"{DbProvider.QuoteName(col.ColumnName)} {col.DbTypeName}");
            if (col.IsIdentity) sb.Append(" AUTO_INCREMENT");
            if (!col.IsNullable) sb.Append(" NOT NULL");
            else sb.Append(" NULL");
            if (col.IsPrimaryKey) pkColumns.Add(col.ColumnName);
        }
        if (pkColumns.Count > 0)
        {
            sb.Append($", PRIMARY KEY ({string.Join(", ", pkColumns.Select(c => DbProvider.QuoteName(c)))})");
        }
        sb.Append(") ENGINE=InnoDB DEFAULT CHARSET=utf8mb4");
        await Ado.ExecuteNonQueryAsync(sb.ToString(), null, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public override async Task AddColumnAsync(string tableName, DbColumnInfo column, CancellationToken cancellationToken = default)
    {
        var sb = new StringBuilder(256);
        sb.Append($"ALTER TABLE {DbProvider.QuoteName(tableName)} ADD COLUMN {DbProvider.QuoteName(column.ColumnName)} {column.DbTypeName}");
        if (!column.IsNullable) sb.Append(" NOT NULL");
        else sb.Append(" NULL");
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
        var sql = $"TRUNCATE TABLE {DbProvider.QuoteName(tableName)}";
        await Ado.ExecuteNonQueryAsync(sql, null, cancellationToken).ConfigureAwait(false);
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
        sb.Append($"INDEX {DbProvider.QuoteName(indexName)} ON {DbProvider.QuoteName(tableName)} (");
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
        var connBuilder = new MySqlConnectionStringBuilder(Ado.ConnectionConfig.ConnectionString);
        var sql = "SELECT COUNT(1) FROM information_schema.STATISTICS WHERE TABLE_SCHEMA=@dbName AND TABLE_NAME=@tableName AND INDEX_NAME=@indexName";
        var parameters = new[]
        {
            Ado.CreateParameter("@dbName", schema ?? connBuilder.Database),
            Ado.CreateParameter("@tableName", tableName),
            Ado.CreateParameter("@indexName", indexName),
        };
        var result = await Ado.ExecuteScalarAsync(sql, parameters, cancellationToken).ConfigureAwait(false);
        return Convert.ToInt64(result) > 0;
    }

    /// <inheritdoc/>
    public override async Task<bool> DropIndexAsync(string tableName, string indexName, CancellationToken cancellationToken = default)
    {
        var sql = $"ALTER TABLE {DbProvider.QuoteName(tableName)} DROP INDEX {DbProvider.QuoteName(indexName)}";
        await Ado.ExecuteNonQueryAsync(sql, null, cancellationToken).ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc/>
    public override async Task<List<DbIndexInfo>> GetIndexInfosAsync(string tableName, CancellationToken cancellationToken = default)
    {
        var connBuilder = new MySqlConnectionStringBuilder(Ado.ConnectionConfig.ConnectionString);
        var sql = @"SELECT INDEX_NAME, NON_UNIQUE, GROUP_CONCAT(COLUMN_NAME ORDER BY SEQ_IN_INDEX) AS COLUMNS,
                           GROUP_CONCAT(CASE WHEN COLLATION = 'D' THEN 'DESC' ELSE 'ASC' END ORDER BY SEQ_IN_INDEX) AS ORDERS
                    FROM information_schema.STATISTICS
                    WHERE TABLE_SCHEMA=@dbName AND TABLE_NAME=@tableName AND INDEX_NAME != 'PRIMARY'
                    GROUP BY INDEX_NAME, NON_UNIQUE";
        var parameters = new[]
        {
            Ado.CreateParameter("@dbName", connBuilder.Database),
            Ado.CreateParameter("@tableName", tableName),
        };
        var indexes = new List<DbIndexInfo>();
        using var reader = await Ado.ExecuteReaderAsync(sql, parameters, cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            var indexName = reader["INDEX_NAME"]?.ToString() ?? string.Empty;
            var columnsStr = reader["COLUMNS"]?.ToString() ?? string.Empty;
            var ordersStr = reader["ORDERS"]?.ToString() ?? string.Empty;
            indexes.Add(new DbIndexInfo
            {
                IndexName = indexName,
                TableName = tableName,
                IsUnique = Convert.ToInt64(reader["NON_UNIQUE"]) == 0,
                Columns = columnsStr.Split(',').ToList(),
                OrderByTypes = ordersStr.Split(',', StringSplitOptions.RemoveEmptyEntries)
                    .Select(order => string.Equals(order, "DESC", StringComparison.OrdinalIgnoreCase) ? OrderByType.Desc : OrderByType.Asc)
                    .ToList(),
            });
        }
        return indexes;
    }
}
