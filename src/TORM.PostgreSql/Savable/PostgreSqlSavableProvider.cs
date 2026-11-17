

using Npgsql;

using NpgsqlTypes;

using System.Data.Common;

namespace TORM;

/// <summary>
/// PostgreSQL插入或更新操作，使用 ON CONFLICT DO UPDATE 语法
/// </summary>
public class PostgreSqlSavableProvider<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T> : SavableProvider<T> where T : class
{
    /// <summary>
    /// 构造函数
    /// </summary>
    public PostgreSqlSavableProvider(AdoProvider ado, IDbProvider dbProvider, IEnumerable<T> entities) : base(ado, dbProvider, entities) { }

    /// <inheritdoc/>
    public override async Task<int> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        if (_splitTableEnabled)
            return await base.ExecuteAsync(cancellationToken).ConfigureAwait(false);
        var entityList = _entities as ICollection<T> ?? _entities.ToArray();
        if (entityList.Count == 0)
            return 0;

        if (!CanUseNativeUpsert())
            return await base.ExecuteAsync(cancellationToken).ConfigureAwait(false);

        var insertColumns = GetInsertColumns();
        var updateColumns = GetUpdateColumns(insertColumns);
        var conflictColumns = GetWhereColumns();
        var effectiveEntityInfo = GetEffectiveEntityInfo();
        var batchSize = _batchSize ?? 500;

        int totalAffected = 0;

        bool ownTransaction = _ado.Transaction == null;
        if (ownTransaction)
            await _ado.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            foreach (var batch in entityList.Chunk(batchSize))
            {
                var sql = _dbProvider.SqlBuilder.BuildUpsert(effectiveEntityInfo, insertColumns, updateColumns, conflictColumns, batch.Length);
                var dbParameters = new DbParameter[batch.Length * insertColumns.Length];
                int paramIndex = 0;

                for (int row = 0; row < batch.Length; row++)
                {
                    var entity = batch[row];
                    for (int col = 0; col < insertColumns.Length; col++)
                    {
                        var column = insertColumns[col];
                        var value = GetConvertedValue(entity, column);
                        dbParameters[paramIndex++] = CreateParameter($"@{column.ColumnName}_{row}", value, column);
                    }
                }

                totalAffected += await _ado.ExecuteNonQueryAsync(sql, dbParameters, cancellationToken).ConfigureAwait(false);
            }

            if (ownTransaction)
                await _ado.CommitTransactionAsync(cancellationToken).ConfigureAwait(false);
            return totalAffected;
        }
        catch
        {
            if (ownTransaction && _ado.Transaction != null)
                await _ado.RollbackTransactionAsync(CancellationToken.None).ConfigureAwait(false);
            throw;
        }
    }

    /// <summary>
    /// 创建PostgreSQL参数
    /// </summary>
    /// <param name="parameterName">参数名</param>
    /// <param name="value">参数值</param>
    /// <param name="column">列信息</param>
    /// <returns>DbParameter</returns>
    private static DbParameter CreateParameter(string parameterName, object? value, EntityColumnInfo column)
    {
        var param = new NpgsqlParameter(parameterName, value ?? DBNull.Value);
        if (column.IsJson)
        {
            param.NpgsqlDbType = NpgsqlDbType.Jsonb;
        }
        return param;
    }
}
