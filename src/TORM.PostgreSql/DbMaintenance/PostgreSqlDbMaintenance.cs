

using Npgsql;

using System.Text;

namespace TORM;

/// <summary>
/// PostgreSQL数据库维护实现
/// </summary>
public sealed class PostgreSqlDbMaintenance : DbMaintenanceBase
{
    /// <summary>
    /// 构造函数
    /// </summary>
    /// <param name="ado">ADO操作对象</param>
    /// <param name="dbProvider">数据库提供程序</param>
    public PostgreSqlDbMaintenance(AdoProvider ado, IDbProvider dbProvider) : base(ado, dbProvider)
    {
    }

    /// <inheritdoc/>
    protected override string ObjectMetadataSql => "SELECT TABLE_SCHEMA, TABLE_NAME, TABLE_TYPE FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_CATALOG = current_database() AND TABLE_SCHEMA NOT IN ('information_schema', 'pg_catalog') AND POSITION(LOWER(@keyword) IN LOWER(TABLE_NAME)) > 0 ORDER BY TABLE_SCHEMA, TABLE_NAME";

    /// <inheritdoc/>
    protected override string ColumnMetadataPredicate => "TABLE_CATALOG = current_database() AND TABLE_SCHEMA NOT IN ('information_schema', 'pg_catalog')";

    /// <inheritdoc/>
    public override async Task CreateDatabaseAsync(CancellationToken cancellationToken = default)
    {
        var connBuilder = new NpgsqlConnectionStringBuilder(Ado.ConnectionConfig.ConnectionString);
        var dbName = connBuilder.Database;
        if (string.IsNullOrEmpty(dbName)) return;

        connBuilder.Database = "postgres";
        using var conn = DbProvider.CreateConnection(connBuilder.ConnectionString);
        await conn.OpenAsync(cancellationToken).ConfigureAwait(false);

        // 检查数据库是否存在
        using var checkCmd = conn.CreateCommand();
        checkCmd.CommandText = $"SELECT 1 FROM pg_database WHERE datname='{dbName}'";
        var exists = await checkCmd.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
        if (exists == null)
        {
            using var createCmd = conn.CreateCommand();
            createCmd.CommandText = $"CREATE DATABASE \"{dbName}\"";
            await createCmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    /// <inheritdoc/>
    public override async Task<bool> TableExistsAsync(string tableName, CancellationToken cancellationToken = default)
    {
        var sql = "SELECT COUNT(1) FROM information_schema.tables WHERE table_schema=current_schema() AND table_name=@tableName";
        var param = Ado.CreateParameter("@tableName", tableName);
        var result = await Ado.ExecuteScalarAsync(sql, [param], cancellationToken).ConfigureAwait(false);
        return Convert.ToInt64(result) > 0;
    }

    /// <inheritdoc/>
    public override async Task<List<string>> GetTableNamesAsync(CancellationToken cancellationToken = default)
    {
        var sql = "SELECT table_name FROM information_schema.tables WHERE table_schema=current_schema() AND table_type='BASE TABLE' ORDER BY table_name";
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
        var sql = "SELECT tablename FROM pg_tables WHERE schemaname = current_schema() AND tablename LIKE @pattern ORDER BY tablename";
        var param = Ado.CreateParameter("@pattern", pattern);
        var tables = new List<string>();
        using var reader = await Ado.ExecuteReaderAsync(sql, [param], cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            tables.Add(reader.GetString(0));
        }
        return tables;
    }

    /// <inheritdoc/>
    public override async Task<List<DbColumnInfo>> GetColumnInfosAsync(string tableName, CancellationToken cancellationToken = default)
    {
        var sql = @"SELECT c.column_name, c.data_type, c.is_nullable, c.column_default,
                           CASE WHEN pk.column_name IS NOT NULL THEN true ELSE false END AS is_primary_key
                    FROM information_schema.columns c
                    LEFT JOIN (
                        SELECT kcu.column_name
                        FROM information_schema.table_constraints tc
                        JOIN information_schema.key_column_usage kcu ON tc.constraint_name = kcu.constraint_name AND tc.table_schema = kcu.table_schema
                        WHERE tc.table_name = @tableName AND tc.table_schema = current_schema() AND tc.constraint_type = 'PRIMARY KEY'
                    ) pk ON c.column_name = pk.column_name
                    WHERE c.table_name = @tableName AND c.table_schema = current_schema()
                    ORDER BY c.ordinal_position";
        var param = Ado.CreateParameter("@tableName", tableName);
        var columns = new List<DbColumnInfo>();
        using var reader = await Ado.ExecuteReaderAsync(sql, [param], cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            var columnDefault = reader["column_default"]?.ToString() ?? string.Empty;
            columns.Add(new DbColumnInfo
            {
                ColumnName = reader["column_name"]?.ToString() ?? string.Empty,
                DbTypeName = reader["data_type"]?.ToString() ?? string.Empty,
                IsNullable = string.Equals(reader["is_nullable"]?.ToString(), "YES", StringComparison.OrdinalIgnoreCase),
                IsPrimaryKey = Convert.ToBoolean(reader["is_primary_key"]),
                IsIdentity = columnDefault.Contains("nextval", StringComparison.OrdinalIgnoreCase),
            });
        }
        return columns;
    }

    /// <inheritdoc/>
    protected override async Task CreateTableCoreAsync(string tableName, List<DbColumnInfo> columns, CancellationToken cancellationToken)
    {
        var sb = new StringBuilder(Math.Max(columns.Count, 1) * 64);
        sb.Append($"CREATE TABLE IF NOT EXISTS {DbProvider.QuoteName(tableName)} (");
        var pkColumns = new List<string>();
        for (int i = 0; i < columns.Count; i++)
        {
            var col = columns[i];
            if (i > 0) sb.Append(", ");
            var dbType = col.IsIdentity ? (col.DbTypeName.Contains("bigint", StringComparison.OrdinalIgnoreCase) ? "BIGSERIAL" : "SERIAL") : col.DbTypeName;
            sb.Append($"{DbProvider.QuoteName(col.ColumnName)} {dbType}");
            if (!col.IsNullable && !col.IsIdentity) sb.Append(" NOT NULL");
            if (col.IsPrimaryKey) pkColumns.Add(col.ColumnName);
        }
        if (pkColumns.Count > 0)
        {
            sb.Append($", PRIMARY KEY ({string.Join(", ", pkColumns.Select(c => DbProvider.QuoteName(c)))})");
        }
        sb.Append(')');
        await Ado.ExecuteNonQueryAsync(sb.ToString(), null, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    protected override async Task AddColumnCoreAsync(string tableName, DbColumnInfo column, CancellationToken cancellationToken)
    {
        var sb = new StringBuilder(256);
        sb.Append($"ALTER TABLE {DbProvider.QuoteName(tableName)} ADD COLUMN {DbProvider.QuoteName(column.ColumnName)} {column.DbTypeName}");
        if (!column.IsNullable) sb.Append(" NOT NULL");
        await Ado.ExecuteNonQueryAsync(sb.ToString(), null, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    protected override async Task<bool> DropTableCoreAsync(string tableName, CancellationToken cancellationToken)
    {
        var sql = $"DROP TABLE IF EXISTS {DbProvider.QuoteName(tableName)} CASCADE";
        await Ado.ExecuteNonQueryAsync(sql, null, cancellationToken).ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc/>
    protected override async Task<bool> TruncateTableCoreAsync(string tableName, CancellationToken cancellationToken)
    {
        var sql = $"TRUNCATE TABLE {DbProvider.QuoteName(tableName)} RESTART IDENTITY CASCADE";
        await Ado.ExecuteNonQueryAsync(sql, null, cancellationToken).ConfigureAwait(false);
        return true;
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
        var sql = "SELECT COUNT(1) FROM pg_indexes WHERE schemaname=COALESCE(NULLIF(@schema,''),current_schema()) AND tablename=@tableName AND indexname=@indexName";
        var parameters = new[]
        {
            Ado.CreateParameter("@schema", schema ?? string.Empty),
            Ado.CreateParameter("@tableName", tableName),
            Ado.CreateParameter("@indexName", indexName),
        };
        var result = await Ado.ExecuteScalarAsync(sql, parameters, cancellationToken).ConfigureAwait(false);
        return Convert.ToInt64(result) > 0;
    }

    /// <summary>仅删除当前 schema 中归属指定物理表的索引，不能按全 schema 唯一名称误删邻表索引。</summary>
    protected override async Task<bool> DropIndexCoreAsync(string tableName, string indexName, CancellationToken cancellationToken)
    {
        var schema = Convert.ToString(await Ado.ExecuteScalarAsync(
            "SELECT schemaname FROM pg_indexes WHERE schemaname=current_schema() AND tablename=@tableName AND indexname=@indexName",
            [Ado.CreateParameter("@tableName", tableName), Ado.CreateParameter("@indexName", indexName)], cancellationToken).ConfigureAwait(false));
        if (string.IsNullOrEmpty(schema))
            return false;
        await Ado.ExecuteNonQueryAsync($"DROP INDEX IF EXISTS {DbProvider.QuoteName(schema)}.{DbProvider.QuoteName(indexName)}", null, cancellationToken).ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc/>
    public override async Task<List<DbIndexInfo>> GetIndexInfosAsync(string tableName, CancellationToken cancellationToken = default)
    {
        var sql = @"SELECT i.relname AS index_name, indisunique, ix.indpred IS NOT NULL AS is_partial, array_agg(a.attname ORDER BY array_position(ix.indkey, a.attnum)) AS columns,
                           array_agg((ix.indoption[array_position(ix.indkey, a.attnum)] & 1) = 1 ORDER BY array_position(ix.indkey, a.attnum)) AS orders
                    FROM pg_index ix
                    JOIN pg_class t ON t.oid = ix.indrelid
                    JOIN pg_class i ON i.oid = ix.indexrelid
                    JOIN pg_namespace n ON n.oid = t.relnamespace
                    JOIN pg_attribute a ON a.attrelid = t.oid AND a.attnum = ANY(ix.indkey)
                    WHERE n.nspname = current_schema() AND t.relname = @tableName AND NOT ix.indisprimary
                    GROUP BY i.relname, indisunique, is_partial";
        var param = Ado.CreateParameter("@tableName", tableName);
        var indexes = new List<DbIndexInfo>();
        using var reader = await Ado.ExecuteReaderAsync(sql, [param], cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            var indexName = reader["index_name"]?.ToString() ?? string.Empty;
            var columnsArray = reader["columns"] as string[] ?? [];
            var ordersArray = reader["orders"] as bool[] ?? [];
            indexes.Add(new DbIndexInfo
            {
                IndexName = indexName,
                TableName = tableName,
                IsUnique = Convert.ToBoolean(reader["indisunique"]),
                IsPartial = Convert.ToBoolean(reader["is_partial"]),
                Columns = columnsArray.ToList(),
                OrderByTypes = ordersArray.Select(order => order ? OrderByType.Desc : OrderByType.Asc).ToList(),
            });
        }
        return indexes;
    }
}
