//------------------------------------------------------------------------------
//  此代码版权声明为全文件覆盖，如有原作者特别声明，会在下方手动补充
//  此代码版权（除特别声明外的代码）归作者本人Diego所有
//  源代码使用协议遵循本仓库的开源协议及附加协议
//  Gitee源代码仓库：https://gitee.com/diego2098/ThingsGateway
//  Github源代码仓库：https://github.com/kimdiego2098/ThingsGateway
//  使用文档：https://thingsgateway.cn/
//  QQ群：605534569
//------------------------------------------------------------------------------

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
    public SqlServerSavableProvider(IAdo ado, IDbProvider dbProvider, IEnumerable<T> entities) : base(ado, dbProvider, entities) { }

    /// <inheritdoc/>
    public override async Task<int> ExecuteAsync(CancellationToken cancellationToken = default)
    {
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
                        dbParameters[paramIndex++] = _dbProvider.CreateParameter($"@{column.ColumnName}_{row}", value ?? DBNull.Value);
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
                await _ado.RollbackTransactionAsync(cancellationToken).ConfigureAwait(false);
            throw;
        }
    }

    /// <summary>
    /// 检查是否可以使用原生UPSERT
    /// </summary>
    protected override bool CanUseNativeUpsert()
    {
        if (_useLegacyMode)
            return false;

        var whereColumns = GetWhereColumns();
        var whereColumnNames = new HashSet<string>(whereColumns.Select(c => c.ColumnName), StringComparer.OrdinalIgnoreCase);

        foreach (var col in whereColumns)
        {
            if (col.IsIdentity)
                return false;

            if (col.IsPrimaryKey)
                continue;

            var hasUniqueIndex = _entityInfo.Indexes?.Any(idx =>
                idx.IsUnique &&
                whereColumnNames.IsSubsetOf(idx.Columns)) == true;

            if (!hasUniqueIndex)
                return false;
        }
        return true;
    }
}
