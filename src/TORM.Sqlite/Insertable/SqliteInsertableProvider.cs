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
/// SQLite插入操作，优化性能：复用command/SQL/参数
/// </summary>
public class SqliteInsertableProvider<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>
    : InsertableProvider<T> where T : class
{
    /// <summary>
    /// 构造函数
    /// </summary>
    /// <param name="ado">ADO操作对象</param>
    /// <param name="dbProvider">数据库提供程序</param>
    /// <param name="entities">实体集合</param>
    public SqliteInsertableProvider(IAdo ado, IDbProvider dbProvider, IEnumerable<T> entities) : base(ado, dbProvider, entities) { }

    /// <inheritdoc/>
    /// <remarks>已知只有一行时使用 SQLite 单语句原子提交，避免参数构造期间持有写锁；批量和外部事务仍保持完整事务边界。</remarks>
    public override async Task<int> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        if (_splitTableContext.EnableSplitTable && (_splitTableService != null || _rowCountSplitTableService != null))
        {
            return await ExecuteWithSplitTableAsync(cancellationToken).ConfigureAwait(false);
        }

        var insertColumns = GetInsertColumns();
        var entityList = _entities;
        if (!entityList.Any())
            return 0;

        int totalAffected = 0;
        var effectiveEntityInfo = GetEffectiveEntityInfo();
        var sql = _dbProvider.SqlBuilder.BuildInsert(effectiveEntityInfo, insertColumns, isInline: false);

        var paramNames = PreBuildParamNames(insertColumns, null);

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

            var dbParameters = new SqliteParameter[insertColumns.Length];
            for (int i = 0; i < insertColumns.Length; i++)
            {
                var col = insertColumns[i];
                var sqliteType = Enum.Parse<SqliteType>(_dbProvider.DbBind.GetDbTypeName(col.PropertyType), true);
                dbParameters[i] = (SqliteParameter)_dbProvider.CreateParameter(paramNames[i], sqliteType);
            }
            command.Parameters.Clear();
            command.Parameters.AddRange(dbParameters);

            foreach (var entity in entityList)
            {
                for (int i = 0; i < insertColumns.Length; i++)
                {
                    var col = insertColumns[i];
                    dbParameters[i].Value = GetConvertedValue(entity, col) ?? DBNull.Value;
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
