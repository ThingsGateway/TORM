

using Microsoft.Data.Sqlite;

namespace TORM;

/// <summary>
/// SQLite更新操作，优化性能：复用command/SQL/参数
/// </summary>
public class SqliteUpdatableProvider<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>
    : UpdatableProvider<T> where T : class
{
    /// <summary>
    /// 构造函数
    /// </summary>
    /// <param name="ado">ADO操作对象</param>
    /// <param name="dbProvider">数据库提供程序</param>
    /// <param name="entities">实体集合</param>
    public SqliteUpdatableProvider(AdoProvider ado, IDbProvider dbProvider, IEnumerable<T>? entities = null) : base(ado, dbProvider, entities) { }

    /// <inheritdoc/>
    /// <remarks>表达式或自定义条件使用基类构建器；实体输入只消费一次，已知单行使用单语句原子提交，达到原生批次门槛的集合复用原生语句，其余使用驱动命令。</remarks>
    public override async Task<int> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        if (_splitTableContext.EnableSplitTable && (_splitTableService != null || _rowCountSplitTableService != null))
        {
            return await ExecuteWithSplitTableAsync(cancellationToken).ConfigureAwait(false);
        }

        if (_setColumnSqlExpressions?.Count > 0 || _customWhereClause != null)
            return await base.ExecuteAsync(cancellationToken).ConfigureAwait(false);

        var entityList = _entities;
        if (entityList == null)
            return await base.ExecuteAsync(cancellationToken).ConfigureAwait(false);

        var hasKnownCount = entityList.TryGetNonEnumeratedCount(out var count);
        using var entities = entityList.GetEnumerator();
        if (!entities.MoveNext())
            return 0;

        var updateColumns = GetUpdateColumns();
        if (updateColumns.Length == 0)
            return 0;

        var keyColumns = GetWhereColumns();

        int totalAffected = 0;
        var effectiveEntityInfo = GetEffectiveEntityInfo();
        var sql = _dbProvider.SqlBuilder.BuildUpdate(effectiveEntityInfo, updateColumns, keyColumns, null);

        var setParamNames = PreBuildParamNames(updateColumns, null);
        var whereParamNames = PreBuildParamNames(keyColumns, "w_");

        var isSingleRow = hasKnownCount && count == 1;
        bool ownTransaction = _ado.Transaction == null && !isSingleRow;
        if (ownTransaction)
            await _ado.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var connection = await _ado.GetOpenedConnectionAsync(cancellationToken).ConfigureAwait(false);
            using System.Data.Common.DbCommand command = hasKnownCount && count >= SqliteNativeBatchCommand.MinimumBatchSize
                ? new SqliteNativeBatchCommand(connection)
                : new SqliteCommand(null, (SqliteConnection)connection);
            command.CommandText = sql;
            command.Transaction = _ado.Transaction;

            var totalParams = updateColumns.Length + keyColumns.Count;
            var dbParameters = new SqliteParameter[totalParams];

            for (int i = 0; i < updateColumns.Length; i++)
            {
                var col = updateColumns[i];
                var sqliteType = Enum.Parse<SqliteType>(_dbProvider.DbBind.GetDbTypeName(col.PropertyType), true);
                dbParameters[i] = SqliteNativeBatchCommand.CreateBatchParameter(command, _dbProvider, setParamNames[i], sqliteType);
            }
            for (int i = 0; i < keyColumns.Count; i++)
            {
                var col = keyColumns[i];
                var sqliteType = Enum.Parse<SqliteType>(_dbProvider.DbBind.GetDbTypeName(col.PropertyType), true);
                dbParameters[updateColumns.Length + i] = SqliteNativeBatchCommand.CreateBatchParameter(command, _dbProvider, whereParamNames[i], sqliteType);
            }
            command.Parameters.Clear();
            command.Parameters.AddRange(dbParameters);

            do
            {
                var entity = entities.Current;
                for (int i = 0; i < updateColumns.Length; i++)
                {
                    dbParameters[i].Value = GetConvertedValue(entity, updateColumns[i]) ?? DBNull.Value;
                }
                for (int i = 0; i < keyColumns.Count; i++)
                {
                    dbParameters[updateColumns.Length + i].Value = GetWhereConvertedValue(entity, keyColumns[i]) ?? DBNull.Value;
                }
                totalAffected += await _ado.ExecuteNonQueryAsync(command, dbParameters, cancellationToken).ConfigureAwait(false);
            }
            while (entities.MoveNext());

            if (ownTransaction)
                await _ado.CommitTransactionAsync(cancellationToken).ConfigureAwait(false);
            return totalAffected;
        }
        catch
        {
            if (ownTransaction && _ado.Transaction != null)
                await SqliteWriteTransaction.RollbackAfterFailureAsync(_ado).ConfigureAwait(false);
            throw;
        }
    }


}
