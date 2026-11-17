

using System.Data.Common;

namespace TORM;

/// <summary>
/// SqlServer插入或更新操作，使用 MERGE INTO 语法
/// </summary>
public class SqlServerSavableProvider<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T> : SavableProvider<T> where T : class
{
    /// <summary>
    /// 构造函数
    /// </summary>
    public SqlServerSavableProvider(AdoProvider ado, IDbProvider dbProvider, IEnumerable<T> entities) : base(ado, dbProvider, entities) { }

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
        var batchSize = _batchSize ?? 100;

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
                        dbParameters[paramIndex++] = _dbProvider.CreateParameter($"@{column.ColumnName}_{row}", value ?? DBNull.Value, column);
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
    /// 检查是否可以使用原生UPSERT
    /// </summary>
    /// <remarks>显式更新仅忽略插入列时使用传统路径，保证插入默认值和更新值同时正确。</remarks>
    protected override bool CanUseNativeUpsert()
    {
        if (_useLegacyMode)
            return false;

        if (_updateColumns != null && _entityInfo.Columns.Any(column => column.IsOnlyIgnoreInsert && _updateColumns.Contains(column.PropertyName)))
            return false;

        var whereColumns = GetWhereColumns();
        var whereColumnNames = new HashSet<string>(whereColumns.Select(c => c.ColumnName), StringComparer.OrdinalIgnoreCase);

        if (whereColumns.Any(c => c.IsIdentity))
            return false;

        return HasExactUniqueConstraint(whereColumnNames);
    }
}
