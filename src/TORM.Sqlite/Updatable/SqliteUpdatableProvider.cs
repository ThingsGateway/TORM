//------------------------------------------------------------------------------
//  此代码版权声明为全文件覆盖，如有原作者特别声明，会在下方手动补充
//  此代码版权（除特别声明外的代码）归作者本人Diego所有
//  源代码使用协议遵循本仓库的开源协议及附加协议
//  Gitee源代码仓库：https://gitee.com/diego2098/ThingsGateway
//  Github源代码仓库：https://github.com/kimdiego2098/ThingsGateway
//  使用文档：https://runtime.thingsgateway.cn/
//  QQ群：605534569
//------------------------------------------------------------------------------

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
    public SqliteUpdatableProvider(IAdo ado, IDbProvider dbProvider, IEnumerable<T>? entities = null) : base(ado, dbProvider, entities) { }

    /// <inheritdoc/>
    /// <remarks>表达式或自定义条件使用基类构建器；已知单行使用 SQLite 单语句原子提交，批量和调用者已有事务仍整体提交或回滚。</remarks>
    public override async Task<int> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        if (_splitTableContext.EnableSplitTable && (_splitTableService != null || _rowCountSplitTableService != null))
        {
            return await ExecuteWithSplitTableAsync(cancellationToken).ConfigureAwait(false);
        }

        if (_setColumnSqlExpressions?.Count > 0 || _customWhereClause != null)
            return await base.ExecuteAsync(cancellationToken).ConfigureAwait(false);

        var entityList = _entities;
        if (entityList == null || !entityList.Any())
            return await base.ExecuteAsync(cancellationToken).ConfigureAwait(false);

        var updateColumns = GetUpdateColumns();
        if (updateColumns.Length == 0)
            return 0;

        var keyColumns = GetWhereColumns();

        int totalAffected = 0;
        var effectiveEntityInfo = GetEffectiveEntityInfo();
        var sql = _dbProvider.SqlBuilder.BuildUpdate(effectiveEntityInfo, updateColumns, keyColumns, null);

        var setParamNames = PreBuildParamNames(updateColumns, null);
        var whereParamNames = PreBuildParamNames(keyColumns, "w_");

        bool ownTransaction = _ado.Transaction == null
            && (!entityList.TryGetNonEnumeratedCount(out var count) || count != 1);
        if (ownTransaction)
            await _ado.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var connection = await _ado.GetOpenedConnectionAsync(cancellationToken).ConfigureAwait(false);
            using var command = connection.CreateCommand();
            command.CommandText = sql;
            command.Transaction = _ado.Transaction;

            var totalParams = updateColumns.Length + keyColumns.Count;
            var dbParameters = new SqliteParameter[totalParams];

            for (int i = 0; i < updateColumns.Length; i++)
            {
                var col = updateColumns[i];
                var sqliteType = Enum.Parse<SqliteType>(_dbProvider.DbBind.GetDbTypeName(col.PropertyType), true);
                dbParameters[i] = (SqliteParameter)_dbProvider.CreateParameter(setParamNames[i], sqliteType);
            }
            for (int i = 0; i < keyColumns.Count; i++)
            {
                var col = keyColumns[i];
                var sqliteType = Enum.Parse<SqliteType>(_dbProvider.DbBind.GetDbTypeName(col.PropertyType), true);
                dbParameters[updateColumns.Length + i] = (SqliteParameter)_dbProvider.CreateParameter(whereParamNames[i], sqliteType);
            }
            command.Parameters.Clear();
            command.Parameters.AddRange(dbParameters);

            foreach (var entity in entityList)
            {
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

            if (ownTransaction)
                await _ado.CommitTransactionAsync(cancellationToken).ConfigureAwait(false);
            return totalAffected;
        }
        catch
        {
            if (ownTransaction && _ado.Transaction != null)
                await _ado.RollbackTransactionAsync(cancellationToken).ConfigureAwait(false);
            throw;
        }
    }


}
