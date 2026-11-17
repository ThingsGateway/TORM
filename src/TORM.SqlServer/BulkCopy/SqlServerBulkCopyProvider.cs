

using Microsoft.Data.SqlClient;

using System.Data;
using System.Text;

namespace TORM;

/// <summary>
/// SQL Server 大数据批量操作，使用原生SqlBulkCopy
/// </summary>
public class SqlServerBulkCopyProvider<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T> : BulkCopyProvider<T> where T : class
{
    /// <summary>
    /// 构造函数
    /// </summary>
    /// <param name="ado">ADO操作对象</param>
    /// <param name="dbProvider">数据库提供程序</param>
    public SqlServerBulkCopyProvider(AdoProvider ado, IDbProvider dbProvider) : base(ado, dbProvider) { }

    /// <inheritdoc/>
    public override async Task<int> BulkInsertAsync(IEnumerable<T> entities, CancellationToken cancellationToken = default)
    {
        if (_splitTableContext.EnableSplitTable && (_splitTableService != null || _rowCountSplitTableService != null))
        {
            return await BulkInsertWithSplitTableAsync(entities, cancellationToken).ConfigureAwait(false);
        }

        var insertColumns = GetInsertColumns();
        var connection = await _ado.GetOpenedConnectionAsync(cancellationToken).ConfigureAwait(false);
        var sqlConnection = (SqlConnection)connection;

        using var bulkCopy = _ado.Transaction is SqlTransaction sqlTransaction
            ? new SqlBulkCopy(sqlConnection, SqlBulkCopyOptions.Default, sqlTransaction)
            : new SqlBulkCopy(sqlConnection);
        bulkCopy.DestinationTableName = GetTableName();
        bulkCopy.BatchSize = BatchSize;

        foreach (var column in insertColumns)
        {
            bulkCopy.ColumnMappings.Add(column.ColumnName, column.ColumnName);
        }

        var totalRows = 0;
        foreach (var batch in ChunkEntities(entities))
        {
            using var dataTable = BuildDataTable(batch, insertColumns);
            await bulkCopy.WriteToServerAsync(dataTable, cancellationToken).ConfigureAwait(false);
            totalRows += dataTable.Rows.Count;
        }

        return totalRows;
    }

    /// <inheritdoc/>
    protected override BulkCopyProvider<T> CreateInstanceForTable(string tableName)
    {
        var instance = new SqlServerBulkCopyProvider<T>(_ado, _dbProvider);
        instance._whereColumnNames = _whereColumnNames;
        instance._updateColumnNames = _updateColumnNames;
        instance._tableNameOverride = tableName;
        instance.BatchSize = BatchSize;
        return instance;
    }

    /// <inheritdoc/>
    /// <remarks>临时表通过 tempdb 中的对象标识判断是否存在，清理支持 SQL Server 2016 以前的版本。</remarks>
    public override async Task<int> BulkUpdateAsync(IEnumerable<T> entities, CancellationToken cancellationToken = default)
    {
        if (_splitTableContext.EnableSplitTable)
            return await BulkModifyWithSplitTableAsync(entities, false, cancellationToken).ConfigureAwait(false);
        var keyColumns = GetWhereColumns();
        var updateColumns = GetUpdateColumns(keyColumns);
        if (updateColumns.Length == 0)
            throw new InvalidOperationException($"Entity {typeof(T).Name} has no updatable columns");

        // 使用临时表 + MERGE策略
        var allColumns = _entityInfo.Columns.Where(c => !c.IsIdentity).ToArray();
        var tempTableName = $"#tmp_{GetTableName()}_{Guid.NewGuid():N}";

        bool ownTransaction = _ado.Transaction == null;
        if (ownTransaction)
            await _ado.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var connection = await _ado.GetOpenedConnectionAsync(cancellationToken).ConfigureAwait(false);

            // 1. 创建临时表
            var createTempSql = BuildCreateTempTableSql(tempTableName, allColumns);

            await _ado.ExecuteNonQueryAsync(createTempSql, null, cancellationToken).ConfigureAwait(false);

            try
            {
                // 2. BulkCopy数据到临时表
                var sqlConnection = (SqlConnection)connection;
                using (var bulkCopy = _ado.Transaction is SqlTransaction tran1
                    ? new SqlBulkCopy(sqlConnection, SqlBulkCopyOptions.Default, tran1)
                    : new SqlBulkCopy(sqlConnection))
                {
                    bulkCopy.DestinationTableName = tempTableName;
                    bulkCopy.BatchSize = BatchSize;
                    using var dataTable = BuildDataTable(entities, allColumns);
                    foreach (DataColumn dc in dataTable.Columns)
                    {
                        bulkCopy.ColumnMappings.Add(dc.ColumnName, dc.ColumnName);
                    }
                    await bulkCopy.WriteToServerAsync(dataTable, cancellationToken).ConfigureAwait(false);
                }

                // 3. MERGE更新
                var mergeSql = BuildMergeUpdateSql(tempTableName, updateColumns, keyColumns);

                var result = await _ado.ExecuteNonQueryAsync(mergeSql, null, cancellationToken).ConfigureAwait(false);

                if (ownTransaction)
                    await _ado.CommitTransactionAsync(cancellationToken).ConfigureAwait(false);
                return result;
            }
            finally
            {
                // 4. 删除临时表

                await _ado.ExecuteNonQueryAsync($"IF OBJECT_ID(@tempTableName, N'U') IS NOT NULL DROP TABLE [{tempTableName}]", [_ado.CreateParameter("@tempTableName", $"tempdb..[{tempTableName}]")], CancellationToken.None).ConfigureAwait(false);


            }
        }
        catch
        {
            if (ownTransaction && _ado.Transaction != null)
                await _ado.RollbackTransactionAsync(CancellationToken.None).ConfigureAwait(false);
            throw;
        }
    }

    /// <inheritdoc/>
    /// <remarks>临时表保留全部源列，MERGE 可直接同时读取插入列与仅更新列；清理通过 tempdb 中的对象标识判断是否存在，支持 SQL Server 2016 以前的版本。</remarks>
    public override async Task<int> BulkMergeAsync(IEnumerable<T> entities, CancellationToken cancellationToken = default)
    {
        if (_splitTableContext.EnableSplitTable)
            return await BulkModifyWithSplitTableAsync(entities, true, cancellationToken).ConfigureAwait(false);
        var keyColumns = GetWhereColumns();
        var updateColumns = GetUpdateColumns(keyColumns);
        if (updateColumns.Length == 0)
            throw new InvalidOperationException($"Entity {typeof(T).Name} has no updatable columns");
        var allColumns = _entityInfo.Columns.Where(c => !c.IsIdentity).ToArray();
        var tempTableName = $"#tmp_{GetTableName()}_{Guid.NewGuid():N}";

        bool ownTransaction = _ado.Transaction == null;
        if (ownTransaction)
            await _ado.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var connection = await _ado.GetOpenedConnectionAsync(cancellationToken).ConfigureAwait(false);

            var createTempSql = BuildCreateTempTableSql(tempTableName, allColumns);

            await _ado.ExecuteNonQueryAsync(createTempSql, null, cancellationToken).ConfigureAwait(false);

            try
            {
                var sqlConnection = (SqlConnection)connection;
                using (var bulkCopy = _ado.Transaction is SqlTransaction sqlTransaction
                    ? new SqlBulkCopy(sqlConnection, SqlBulkCopyOptions.Default, sqlTransaction)
                    : new SqlBulkCopy(sqlConnection))
                {
                    bulkCopy.DestinationTableName = tempTableName;
                    bulkCopy.BatchSize = BatchSize;
                    using var dataTable = BuildDataTable(entities, allColumns);
                    foreach (DataColumn dataColumn in dataTable.Columns)
                    {
                        bulkCopy.ColumnMappings.Add(dataColumn.ColumnName, dataColumn.ColumnName);
                    }
                    await bulkCopy.WriteToServerAsync(dataTable, cancellationToken).ConfigureAwait(false);
                }

                var mergeSql = BuildMergeUpsertSql(tempTableName, GetInsertColumns(), updateColumns, keyColumns);

                var result = await _ado.ExecuteNonQueryAsync(mergeSql, null, cancellationToken).ConfigureAwait(false);

                if (ownTransaction)
                    await _ado.CommitTransactionAsync(cancellationToken).ConfigureAwait(false);
                return result;
            }
            finally
            {
                await _ado.ExecuteNonQueryAsync($"IF OBJECT_ID(@tempTableName, N'U') IS NOT NULL DROP TABLE [{tempTableName}]", [_ado.CreateParameter("@tempTableName", $"tempdb..[{tempTableName}]")], CancellationToken.None).ConfigureAwait(false);

            }
        }
        catch
        {
            if (ownTransaction && _ado.Transaction != null)
                await _ado.RollbackTransactionAsync(CancellationToken.None).ConfigureAwait(false);
            throw;
        }
    }

    [UnconditionalSuppressMessage("Trimming", "IL2072", Justification = "<Pending>")]
    private DataTable BuildDataTable(IEnumerable<T> entities, IReadOnlyList<EntityColumnInfo> columns)
    {
        var dataTable = new DataTable();
        foreach (var col in columns)
        {
            var colType = Nullable.GetUnderlyingType(col.PropertyType) ?? col.PropertyType;
            if (col.IsJson)
                dataTable.Columns.Add(col.ColumnName, typeof(string));
            else if (colType.IsEnum)
                dataTable.Columns.Add(col.ColumnName, typeof(int));
            else
                dataTable.Columns.Add(col.ColumnName, colType);
        }

        foreach (var entity in entities)
        {
            var row = dataTable.NewRow();
            foreach (var col in columns)
            {
                var value = col.PropertyInfo.GetValueFast(entity);
                if (col.IsJson)
                    row[col.ColumnName] = _dbProvider.DbBind.SerializeJsonValue(value) ?? (object)DBNull.Value;
                else
                    row[col.ColumnName] = _dbProvider.DbBind.ConvertParameterValue(value, col.PropertyType) ?? DBNull.Value;
            }
            dataTable.Rows.Add(row);
        }

        return dataTable;
    }

    /// <summary>
    /// 按 BatchSize 分块，避免一次性物化全部待写入数据。
    /// </summary>
    protected virtual IEnumerable<T[]> ChunkEntities(IEnumerable<T> entities)
    {
        var batchSize = BatchSize > 0 ? BatchSize : 100000;
        return entities.Chunk(batchSize);
    }

    private string BuildCreateTempTableSql(string tempTableName, IReadOnlyList<EntityColumnInfo> columns)
    {
        using var sb = new ValueStringBuilder();
        sb.Append($"CREATE TABLE [{tempTableName}] (");
        for (int i = 0; i < columns.Count; i++)
        {
            if (i > 0) sb.Append(", ");
            var colDbType = columns[i].IsJson
                ? "NVARCHAR(MAX)"
                : _dbProvider.DbBind.GetDbTypeName(columns[i].PropertyType);
            sb.Append($"[{columns[i].ColumnName}] {colDbType}");
        }
        sb.Append(')');
        return sb.ToString();
    }

    private string BuildMergeUpdateSql(string tempTableName, IReadOnlyList<EntityColumnInfo> updateColumns, IReadOnlyList<EntityColumnInfo> primaryKeys)
    {
        using var sb = new ValueStringBuilder();
        sb.Append($"MERGE INTO [{GetTableName()}] AS target USING [{tempTableName}] AS source ON ");
        for (int i = 0; i < primaryKeys.Count; i++)
        {
            if (i > 0) sb.Append(" AND ");
            var left = "target." + _dbProvider.QuoteName(primaryKeys[i].ColumnName);
            var right = "source." + _dbProvider.QuoteName(primaryKeys[i].ColumnName);
            sb.Append(primaryKeys[i].IsNullable ? _dbProvider.SqlBuilder.GetNullSafeEqualityExpression(left, right) : left + " = " + right);
        }
        sb.Append(" WHEN MATCHED THEN UPDATE SET ");
        for (int i = 0; i < updateColumns.Count; i++)
        {
            if (i > 0) sb.Append(", ");
            sb.Append($"target.[{updateColumns[i].ColumnName}] = source.[{updateColumns[i].ColumnName}]");
        }
        sb.Append(';');
        return sb.ToString();
    }

    private string BuildMergeUpsertSql(string tempTableName, IReadOnlyList<EntityColumnInfo> insertColumns, IReadOnlyList<EntityColumnInfo> updateColumns, IReadOnlyList<EntityColumnInfo> primaryKeys)
    {
        using var sb = new ValueStringBuilder();
        sb.Append($"MERGE INTO [{GetTableName()}] AS target USING [{tempTableName}] AS source ON ");
        for (int i = 0; i < primaryKeys.Count; i++)
        {
            if (i > 0) sb.Append(" AND ");
            sb.Append($"target.[{primaryKeys[i].ColumnName}] = source.[{primaryKeys[i].ColumnName}]");
        }
        sb.Append(" WHEN MATCHED THEN UPDATE SET ");
        for (int i = 0; i < updateColumns.Count; i++)
        {
            if (i > 0) sb.Append(", ");
            sb.Append($"target.[{updateColumns[i].ColumnName}] = source.[{updateColumns[i].ColumnName}]");
        }
        sb.Append(" WHEN NOT MATCHED THEN INSERT (");
        for (int i = 0; i < insertColumns.Count; i++)
        {
            if (i > 0) sb.Append(", ");
            sb.Append($"[{insertColumns[i].ColumnName}]");
        }
        sb.Append(") VALUES (");
        for (int i = 0; i < insertColumns.Count; i++)
        {
            if (i > 0) sb.Append(", ");
            sb.Append($"source.[{insertColumns[i].ColumnName}]");
        }
        sb.Append(");");
        return sb.ToString();
    }
}
