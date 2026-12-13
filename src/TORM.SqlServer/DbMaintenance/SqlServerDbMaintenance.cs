

using Microsoft.Data.SqlClient;

using System.Text;

namespace TORM;

/// <summary>
/// SqlServer数据库维护实现
/// </summary>
public sealed class SqlServerDbMaintenance : DbMaintenanceBase
{
    /// <summary>
    /// 构造函数
    /// </summary>
    /// <param name="ado">ADO操作对象</param>
    /// <param name="dbProvider">数据库提供程序</param>
    public SqlServerDbMaintenance(AdoProvider ado, IDbProvider dbProvider) : base(ado, dbProvider)
    {
    }

    /// <inheritdoc/>
    protected override string ObjectMetadataSql => "SELECT TABLE_SCHEMA, TABLE_NAME, TABLE_TYPE FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_CATALOG = DB_NAME() AND CHARINDEX(LOWER(@keyword), LOWER(TABLE_NAME)) > 0 ORDER BY TABLE_SCHEMA, TABLE_NAME";

    /// <inheritdoc/>
    protected override string ColumnMetadataPredicate => "TABLE_CATALOG = DB_NAME()";

    /// <inheritdoc/>
    public override async Task CreateDatabaseAsync(CancellationToken cancellationToken = default)
    {
        var connBuilder = new SqlConnectionStringBuilder(Ado.ConnectionConfig.ConnectionString);
        var dbName = connBuilder.InitialCatalog;
        if (string.IsNullOrEmpty(dbName)) return;

        connBuilder.InitialCatalog = "master";
        using var conn = DbProvider.CreateConnection(connBuilder.ConnectionString);
        await conn.OpenAsync(cancellationToken).ConfigureAwait(false);
        using var cmd = conn.CreateCommand();
        cmd.CommandText = $"IF NOT EXISTS (SELECT 1 FROM sys.databases WHERE name = '{dbName}') CREATE DATABASE [{dbName}]";
        await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public override async Task<bool> TableExistsAsync(string tableName, CancellationToken cancellationToken = default)
    {
        var sql = "SELECT COUNT(1) FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_SCHEMA=SCHEMA_NAME() AND TABLE_NAME=@tableName";
        var param = Ado.CreateParameter("@tableName", tableName);
        var result = await Ado.ExecuteScalarAsync(sql, [param], cancellationToken).ConfigureAwait(false);
        return Convert.ToInt64(result) > 0;
    }

    /// <inheritdoc/>
    public override async Task<List<string>> GetTableNamesAsync(CancellationToken cancellationToken = default)
    {
        var sql = "SELECT TABLE_NAME FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_SCHEMA=SCHEMA_NAME() AND TABLE_TYPE='BASE TABLE' ORDER BY TABLE_NAME";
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
        var sql = "SELECT name FROM sys.tables WHERE schema_id=SCHEMA_ID() AND name LIKE @pattern ORDER BY name";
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
        var sql = @"SELECT c.COLUMN_NAME, c.DATA_TYPE, c.IS_NULLABLE, c.CHARACTER_MAXIMUM_LENGTH, c.NUMERIC_SCALE,
                           CASE WHEN pk.COLUMN_NAME IS NOT NULL THEN 1 ELSE 0 END AS IS_PK,
                           COLUMNPROPERTY(OBJECT_ID(c.TABLE_SCHEMA + '.' + c.TABLE_NAME), c.COLUMN_NAME, 'IsIdentity') AS IS_IDENTITY
                    FROM INFORMATION_SCHEMA.COLUMNS c
                    LEFT JOIN (
                        SELECT ku.COLUMN_NAME
                        FROM INFORMATION_SCHEMA.TABLE_CONSTRAINTS tc
                        JOIN INFORMATION_SCHEMA.KEY_COLUMN_USAGE ku ON tc.CONSTRAINT_NAME = ku.CONSTRAINT_NAME AND tc.CONSTRAINT_SCHEMA = ku.CONSTRAINT_SCHEMA
                        WHERE tc.TABLE_SCHEMA=SCHEMA_NAME() AND tc.TABLE_NAME = @tableName AND tc.CONSTRAINT_TYPE = 'PRIMARY KEY'
                    ) pk ON c.COLUMN_NAME = pk.COLUMN_NAME
                    WHERE c.TABLE_SCHEMA=SCHEMA_NAME() AND c.TABLE_NAME = @tableName
                    ORDER BY c.ORDINAL_POSITION";
        var param = Ado.CreateParameter("@tableName", tableName);
        var columns = new List<DbColumnInfo>();
        using var reader = await Ado.ExecuteReaderAsync(sql, [param], cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            var length = reader["CHARACTER_MAXIMUM_LENGTH"];
            var scale = reader["NUMERIC_SCALE"];
            columns.Add(new DbColumnInfo
            {
                ColumnName = reader["COLUMN_NAME"]?.ToString() ?? string.Empty,
                DbTypeName = reader["DATA_TYPE"]?.ToString() ?? string.Empty,
                IsNullable = string.Equals(reader["IS_NULLABLE"]?.ToString(), "YES", StringComparison.OrdinalIgnoreCase),
                IsPrimaryKey = Convert.ToInt32(reader["IS_PK"]) == 1,
                IsIdentity = Convert.ToInt32(reader["IS_IDENTITY"]) == 1,
                Length = length != DBNull.Value ? Convert.ToInt32(length) : null,
                DecimalDigits = scale != DBNull.Value ? Convert.ToInt32(scale) : null,
            });
        }
        return columns;
    }

    /// <inheritdoc/>
    /// <remarks>主键约束由数据库命名，避免合法表名中的右引号或最大长度被额外前缀破坏。</remarks>
    protected override async Task CreateTableCoreAsync(string tableName, List<DbColumnInfo> columns, CancellationToken cancellationToken)
    {
        var sb = new StringBuilder(Math.Max(columns.Count, 1) * 64);
        sb.Append("IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_SCHEMA=SCHEMA_NAME() AND TABLE_NAME=@tableName) ");
        sb.Append($"CREATE TABLE {DbProvider.QuoteName(tableName)} (");
        var pkColumns = new List<string>();
        for (int i = 0; i < columns.Count; i++)
        {
            var col = columns[i];
            if (i > 0) sb.Append(", ");
            sb.Append($"{DbProvider.QuoteName(col.ColumnName)} {col.DbTypeName}");
            if (col.IsIdentity) sb.Append(" IDENTITY(1,1)");
            if (!col.IsNullable) sb.Append(" NOT NULL");
            else sb.Append(" NULL");
            if (col.IsPrimaryKey) pkColumns.Add(col.ColumnName);
        }
        if (pkColumns.Count > 0)
        {
            sb.Append($", PRIMARY KEY ({string.Join(", ", pkColumns.Select(c => DbProvider.QuoteName(c)))})");
        }
        sb.Append(')');
        await Ado.ExecuteNonQueryAsync(sb.ToString(), [Ado.CreateParameter("@tableName", tableName)], cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    protected override async Task AddColumnCoreAsync(string tableName, DbColumnInfo column, CancellationToken cancellationToken)
    {
        var sb = new StringBuilder(256);
        sb.Append($"ALTER TABLE {DbProvider.QuoteName(tableName)} ADD {DbProvider.QuoteName(column.ColumnName)} {column.DbTypeName}");
        if (!column.IsNullable) sb.Append(" NOT NULL");
        else sb.Append(" NULL");
        await Ado.ExecuteNonQueryAsync(sb.ToString(), null, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    protected override async Task<bool> DropTableCoreAsync(string tableName, CancellationToken cancellationToken)
    {
        var sql = $"IF EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_SCHEMA=SCHEMA_NAME() AND TABLE_NAME=@tableName) DROP TABLE {DbProvider.QuoteName(tableName)}";
        await Ado.ExecuteNonQueryAsync(sql, [Ado.CreateParameter("@tableName", tableName)], cancellationToken).ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc/>
    protected override async Task<bool> TruncateTableCoreAsync(string tableName, CancellationToken cancellationToken)
    {
        var sql = $"TRUNCATE TABLE {DbProvider.QuoteName(tableName)}";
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
        var sql = "SELECT COUNT(1) FROM sys.indexes i INNER JOIN sys.tables t ON i.object_id=t.object_id INNER JOIN sys.schemas s ON t.schema_id=s.schema_id WHERE t.name=@tableName AND i.name=@indexName AND s.name=COALESCE(NULLIF(@schema,''),SCHEMA_NAME())";
        var parameters = new[]
        {
            Ado.CreateParameter("@tableName", tableName),
            Ado.CreateParameter("@indexName", indexName),
            Ado.CreateParameter("@schema", schema ?? string.Empty),
        };
        var result = await Ado.ExecuteScalarAsync(sql, parameters, cancellationToken).ConfigureAwait(false);
        return Convert.ToInt64(result) > 0;
    }

    /// <inheritdoc/>
    protected override async Task<bool> DropIndexCoreAsync(string tableName, string indexName, CancellationToken cancellationToken)
    {
        await Ado.ExecuteNonQueryAsync($"DROP INDEX {DbProvider.QuoteName(indexName)} ON {DbProvider.QuoteName(tableName)}", null, cancellationToken).ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc/>
    public override async Task<List<DbIndexInfo>> GetIndexInfosAsync(string tableName, CancellationToken cancellationToken = default)
    {
        var sql = @"SELECT i.name AS index_name, i.is_unique, i.has_filter AS is_partial,
                           STUFF((SELECT ',' + c2.name
                                  FROM sys.index_columns ic2
                                  JOIN sys.columns c2 ON ic2.object_id = c2.object_id AND ic2.column_id = c2.column_id
                                  WHERE ic2.object_id = i.object_id AND ic2.index_id = i.index_id
                                  ORDER BY ic2.key_ordinal, ic2.index_column_id
                                  FOR XML PATH(''), TYPE).value('.', 'NVARCHAR(MAX)'), 1, 1, '') AS columns,
                           STUFF((SELECT ',' + CASE WHEN ic2.is_descending_key = 1 THEN 'DESC' ELSE 'ASC' END
                                  FROM sys.index_columns ic2
                                  WHERE ic2.object_id = i.object_id AND ic2.index_id = i.index_id
                                  ORDER BY ic2.key_ordinal, ic2.index_column_id
                                  FOR XML PATH(''), TYPE).value('.', 'NVARCHAR(MAX)'), 1, 1, '') AS orders
                    FROM sys.indexes i
                    JOIN sys.tables t ON i.object_id = t.object_id
                    WHERE t.schema_id=SCHEMA_ID() AND t.name = @tableName AND i.is_primary_key = 0";
        var param = Ado.CreateParameter("@tableName", tableName);
        var indexes = new List<DbIndexInfo>();
        using var reader = await Ado.ExecuteReaderAsync(sql, [param], cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            var indexName = reader["index_name"]?.ToString() ?? string.Empty;
            var columnsStr = reader["columns"]?.ToString() ?? string.Empty;
            var ordersStr = reader["orders"]?.ToString() ?? string.Empty;
            indexes.Add(new DbIndexInfo
            {
                IndexName = indexName,
                TableName = tableName,
                IsUnique = Convert.ToBoolean(reader["is_unique"]),
                IsPartial = Convert.ToBoolean(reader["is_partial"]),
                Columns = columnsStr.Split(',').ToList(),
                OrderByTypes = ordersStr.Split(',', StringSplitOptions.RemoveEmptyEntries)
                    .Select(order => string.Equals(order, "DESC", StringComparison.OrdinalIgnoreCase) ? OrderByType.Desc : OrderByType.Asc)
                    .ToList(),
            });
        }
        return indexes;
    }
}
