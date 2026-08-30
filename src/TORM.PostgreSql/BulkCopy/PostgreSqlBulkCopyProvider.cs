//------------------------------------------------------------------------------
//  此代码版权声明为全文件覆盖，如有原作者特别声明，会在下方手动补充
//  此代码版权（除特别声明外的代码）归作者本人Diego所有
//  源代码使用协议遵循本仓库的开源协议及附加协议
//  Gitee源代码仓库：https://gitee.com/diego2098/ThingsGateway
//  Github源代码仓库：https://github.com/kimdiego2098/ThingsGateway
//  使用文档：https://runtime.thingsgateway.cn/
//  QQ群：605534569
//------------------------------------------------------------------------------

using Npgsql;

using NpgsqlTypes;

using System.Text;

namespace TORM;

/// <summary>
/// PostgreSQL 大数据批量操作，使用原生Npgsql COPY协议
/// </summary>
public class PostgreSqlBulkCopyProvider<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T> : BulkCopyProvider<T> where T : class
{
    /// <summary>
    /// 构造函数
    /// </summary>
    /// <param name="ado">ADO操作对象</param>
    /// <param name="dbProvider">数据库提供程序</param>
    public PostgreSqlBulkCopyProvider(IAdo ado, IDbProvider dbProvider) : base(ado, dbProvider) { }

    /// <inheritdoc/>
    public override async Task<int> BulkInsertAsync(IEnumerable<T> entities, CancellationToken cancellationToken = default)
    {
        if (_splitTableContext.EnableSplitTable && (_splitTableService != null || _rowCountSplitTableService != null))
        {
            return await BulkInsertWithSplitTableAsync(entities, cancellationToken).ConfigureAwait(false);
        }

        var insertColumns = GetInsertColumns();
        var connection = await _ado.GetOpenedConnectionAsync(cancellationToken).ConfigureAwait(false);
        var npgsqlConnection = (NpgsqlConnection)connection;

        var copySql = BuildCopySql(GetTableName(), insertColumns);
        using var writer = await npgsqlConnection.BeginBinaryImportAsync(copySql, cancellationToken).ConfigureAwait(false);

        int count = 0;
        foreach (var entity in entities)
        {
            await writer.StartRowAsync(cancellationToken).ConfigureAwait(false);
            foreach (var col in insertColumns)
            {
                var value = col.PropertyInfo.GetValueFast(entity);
                if (col.IsJson)
                {
                    var jsonStr = value != null
                        ? _dbProvider.DbBind.SerializeJsonValue(value) as string
                        : null;
                    if (jsonStr != null)
                        await writer.WriteAsync(jsonStr, NpgsqlDbType.Jsonb, cancellationToken).ConfigureAwait(false);
                    else
                        await writer.WriteNullAsync(cancellationToken).ConfigureAwait(false);
                }
                else
                {
                    var converted = _dbProvider.DbBind.ConvertParameterValue(value, col.PropertyType);
                    if (converted is null or DBNull)
                        await writer.WriteNullAsync(cancellationToken).ConfigureAwait(false);
                    else
                        await writer.WriteAsync(converted, cancellationToken).ConfigureAwait(false);
                }
            }
            count++;
        }

        await writer.CompleteAsync(cancellationToken).ConfigureAwait(false);
        return count;
    }

    /// <inheritdoc/>
    protected override BulkCopyProvider<T> CreateInstanceForTable(string tableName)
    {
        var instance = new PostgreSqlBulkCopyProvider<T>(_ado, _dbProvider);
        instance._whereColumnNames = _whereColumnNames;
        instance._updateColumnNames = _updateColumnNames;
        instance._tableNameOverride = tableName;
        instance.BatchSize = BatchSize;
        return instance;
    }

    /// <inheritdoc/>
    public override async Task<int> BulkUpdateAsync(IEnumerable<T> entities, CancellationToken cancellationToken = default)
    {
        var keyColumns = GetWhereColumns();
        var updateColumns = GetUpdateColumns(keyColumns);
        if (updateColumns.Length == 0)
            throw new InvalidOperationException($"Entity {typeof(T).Name} has no updatable columns");

        // PostgreSQL: 创建临时表 → COPY → UPDATE FROM
        var allColumns = _entityInfo.Columns.Where(c => !c.IsIdentity).ToArray();
        var tempTableName = $"tmp_{GetTableName()}_{Guid.NewGuid():N}";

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
                // COPY数据到临时表
                var npgsqlConnection = (NpgsqlConnection)connection;
                var copySql = BuildCopySql(tempTableName, allColumns);
                using (var writer = await npgsqlConnection.BeginBinaryImportAsync(copySql, cancellationToken).ConfigureAwait(false))
                {
                    foreach (var entity in entities)
                    {
                        await writer.StartRowAsync(cancellationToken).ConfigureAwait(false);
                        await WriteEntityColumnsAsync(writer, entity, allColumns, cancellationToken).ConfigureAwait(false);
                    }
                    await writer.CompleteAsync(cancellationToken).ConfigureAwait(false);
                }

                // UPDATE FROM
                var updateSql = BuildUpdateFromSql(tempTableName, updateColumns, keyColumns);

                var result = await _ado.ExecuteNonQueryAsync(updateSql, null, cancellationToken).ConfigureAwait(false);

                if (ownTransaction)
                    await _ado.CommitTransactionAsync(cancellationToken).ConfigureAwait(false);
                return result;
            }
            finally
            {

                var result = await _ado.ExecuteNonQueryAsync($"DROP TABLE IF EXISTS \"{tempTableName}\"", null, cancellationToken).ConfigureAwait(false);

            }
        }
        catch
        {
            if (ownTransaction && _ado.Transaction != null)
                await _ado.RollbackTransactionAsync(cancellationToken).ConfigureAwait(false);
            throw;
        }
    }

    /// <inheritdoc/>
    /// <remarks>临时表保留全部源列，冲突更新可直接读取仅更新列。</remarks>
    public override async Task<int> BulkMergeAsync(IEnumerable<T> entities, CancellationToken cancellationToken = default)
    {
        var keyColumns = GetWhereColumns();
        var updateColumns = GetUpdateColumns(keyColumns);
        if (updateColumns.Length == 0)
            throw new InvalidOperationException($"Entity {typeof(T).Name} has no updatable columns");
        // PostgreSQL: 创建临时表 → COPY → INSERT ... ON CONFLICT ... DO UPDATE
        var allColumns = _entityInfo.Columns.Where(c => !c.IsIdentity).ToArray();
        var tempTableName = $"tmp_{GetTableName()}_{Guid.NewGuid():N}";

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
                var npgsqlConnection = (NpgsqlConnection)connection;
                var copySql = BuildCopySql(tempTableName, allColumns);
                using (var writer = await npgsqlConnection.BeginBinaryImportAsync(copySql, cancellationToken).ConfigureAwait(false))
                {
                    foreach (var entity in entities)
                    {
                        await writer.StartRowAsync(cancellationToken).ConfigureAwait(false);
                        await WriteEntityColumnsAsync(writer, entity, allColumns, cancellationToken).ConfigureAwait(false);
                    }
                    await writer.CompleteAsync(cancellationToken).ConfigureAwait(false);
                }

                var upsertSql = BuildInsertOnConflictFromTempSql(tempTableName, GetInsertColumns(), updateColumns, keyColumns);

                var result = await _ado.ExecuteNonQueryAsync(upsertSql, null, cancellationToken).ConfigureAwait(false);

                if (ownTransaction)
                    await _ado.CommitTransactionAsync(cancellationToken).ConfigureAwait(false);
                return result;
            }
            finally
            {
                await _ado.ExecuteNonQueryAsync($"DROP TABLE IF EXISTS \"{tempTableName}\"", null, cancellationToken).ConfigureAwait(false);

            }
        }
        catch
        {
            if (ownTransaction && _ado.Transaction != null)
                await _ado.RollbackTransactionAsync(cancellationToken).ConfigureAwait(false);
            throw;
        }
    }

    private async Task WriteEntityColumnsAsync(NpgsqlBinaryImporter writer, T entity, IReadOnlyList<EntityColumnInfo> columns, CancellationToken cancellationToken)
    {
        foreach (var col in columns)
        {
            var value = col.PropertyInfo.GetValueFast(entity);
            if (col.IsJson)
            {
                var jsonStr = value != null
                    ? _dbProvider.DbBind.SerializeJsonValue(value) as string
                    : null;
                if (jsonStr != null)
                    await writer.WriteAsync(jsonStr, NpgsqlDbType.Jsonb, cancellationToken).ConfigureAwait(false);
                else
                    await writer.WriteNullAsync(cancellationToken).ConfigureAwait(false);
            }
            else
            {
                var converted = _dbProvider.DbBind.ConvertParameterValue(value, col.PropertyType);
                if (converted is null or DBNull)
                    await writer.WriteNullAsync(cancellationToken).ConfigureAwait(false);
                else
                    await writer.WriteAsync(converted, cancellationToken).ConfigureAwait(false);
            }
        }
    }

    private static string BuildCopySql(string tableName, IReadOnlyList<EntityColumnInfo> columns)
    {
        var colList = string.Join(", ", columns.Select(c => $"\"{c.ColumnName}\""));
        return $"COPY \"{tableName}\" ({colList}) FROM STDIN (FORMAT BINARY)";
    }

    private string BuildCreateTempTableSql(string tempTableName, IReadOnlyList<EntityColumnInfo> columns)
    {
        using var sb = new ValueStringBuilder();
        sb.Append($"CREATE TEMP TABLE \"{tempTableName}\" (");
        for (int i = 0; i < columns.Count; i++)
        {
            if (i > 0) sb.Append(", ");
            sb.Append($"\"{columns[i].ColumnName}\" ");
            if (columns[i].IsJson)
                sb.Append("jsonb");
            else
                sb.Append(_dbProvider.DbBind.GetDbTypeName(columns[i].PropertyType));
        }
        sb.Append(')');
        return sb.ToString();
    }

    private string BuildUpdateFromSql(string tempTableName, IReadOnlyList<EntityColumnInfo> updateColumns, IReadOnlyList<EntityColumnInfo> primaryKeys)
    {
        using var sb = new ValueStringBuilder();
        sb.Append($"UPDATE \"{GetTableName()}\" SET ");
        for (int i = 0; i < updateColumns.Count; i++)
        {
            if (i > 0) sb.Append(", ");
            sb.Append($"\"{updateColumns[i].ColumnName}\" = s.\"{updateColumns[i].ColumnName}\"");
        }
        sb.Append($" FROM \"{tempTableName}\" s WHERE ");
        for (int i = 0; i < primaryKeys.Count; i++)
        {
            if (i > 0) sb.Append(" AND ");
            sb.Append($"\"{GetTableName()}\".\"{primaryKeys[i].ColumnName}\" = s.\"{primaryKeys[i].ColumnName}\"");
        }
        return sb.ToString();
    }

    private string BuildInsertOnConflictFromTempSql(string tempTableName, IReadOnlyList<EntityColumnInfo> insertColumns, IReadOnlyList<EntityColumnInfo> updateColumns, IReadOnlyList<EntityColumnInfo> primaryKeys)
    {
        using var sb = new ValueStringBuilder();
        sb.Append($"INSERT INTO \"{GetTableName()}\" (");
        for (int i = 0; i < insertColumns.Count; i++)
        {
            if (i > 0) sb.Append(", ");
            sb.Append($"\"{insertColumns[i].ColumnName}\"");
        }
        sb.Append(") SELECT ");
        for (int i = 0; i < insertColumns.Count; i++)
        {
            if (i > 0) sb.Append(", ");
            sb.Append($"\"{insertColumns[i].ColumnName}\"");
        }
        sb.Append($" FROM \"{tempTableName}\" ON CONFLICT(");
        for (int i = 0; i < primaryKeys.Count; i++)
        {
            if (i > 0) sb.Append(", ");
            sb.Append($"\"{primaryKeys[i].ColumnName}\"");
        }
        sb.Append(") DO UPDATE SET ");
        for (int i = 0; i < updateColumns.Count; i++)
        {
            if (i > 0) sb.Append(", ");
            var column = updateColumns[i];
            sb.Append($"\"{column.ColumnName}\" = ");
            if (!column.IsOnlyIgnoreInsert)
            {
                sb.Append($"EXCLUDED.\"{column.ColumnName}\"");
                continue;
            }
            sb.Append($"(SELECT source.\"{column.ColumnName}\" FROM \"{tempTableName}\" source WHERE ");
            for (var keyIndex = 0; keyIndex < primaryKeys.Count; keyIndex++)
            {
                if (keyIndex > 0)
                    sb.Append(" AND ");
                var key = primaryKeys[keyIndex].ColumnName;
                sb.Append($"source.\"{key}\" = EXCLUDED.\"{key}\"");
            }
            sb.Append(')');
        }
        return sb.ToString();
    }
}
