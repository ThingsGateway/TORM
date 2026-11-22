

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
    public SqliteInsertableProvider(AdoProvider ado, IDbProvider dbProvider, IEnumerable<T> entities) : base(ado, dbProvider, entities) { }

    /// <inheritdoc/>
    /// <remarks>输入只消费一次；已知单行沿用单语句原子提交，达到原生批次门槛的集合复用原生语句，其余使用驱动命令，外部事务保持完整边界。</remarks>
    public override async Task<int> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        if (_splitTableContext.EnableSplitTable && (_splitTableService != null || _rowCountSplitTableService != null))
        {
            return await ExecuteWithSplitTableAsync(cancellationToken).ConfigureAwait(false);
        }

        var insertColumns = GetInsertColumns();
        var entityList = _entities;
        var hasKnownCount = entityList.TryGetNonEnumeratedCount(out var count);
        using var entities = entityList.GetEnumerator();
        if (!entities.MoveNext())
            return 0;

        int totalAffected = 0;
        var effectiveEntityInfo = GetEffectiveEntityInfo();
        var sql = _dbProvider.SqlBuilder.BuildInsert(effectiveEntityInfo, insertColumns, isInline: false);

        var paramNames = PreBuildParamNames(insertColumns, null);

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

            var dbParameters = new SqliteParameter[insertColumns.Length];
            for (int i = 0; i < insertColumns.Length; i++)
            {
                var col = insertColumns[i];
                var sqliteType = Enum.Parse<SqliteType>(_dbProvider.DbBind.GetDbTypeName(col.PropertyType), true);
                dbParameters[i] = SqliteNativeBatchCommand.CreateBatchParameter(command, _dbProvider, paramNames[i], sqliteType);
            }
            command.Parameters.Clear();
            command.Parameters.AddRange(dbParameters);

            do
            {
                var entity = entities.Current;
                for (int i = 0; i < insertColumns.Length; i++)
                {
                    var col = insertColumns[i];
                    dbParameters[i].Value = GetConvertedValue(entity, col) ?? DBNull.Value;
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
