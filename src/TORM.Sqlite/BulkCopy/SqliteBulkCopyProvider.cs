//------------------------------------------------------------------------------
//  此代码版权声明为全文件覆盖，如有原作者特别声明，会在下方手动补充
//  此代码版权（除特别声明外的代码）归作者本人Diego所有
//  源代码使用协议遵循本仓库的开源协议及附加协议
//  Gitee源代码仓库：https://gitee.com/diego2098/ThingsGateway
//  Github源代码仓库：https://github.com/kimdiego2098/ThingsGateway
//  使用文档：https://runtime.thingsgateway.cn/
//  QQ群：605534569
//------------------------------------------------------------------------------

namespace TORM;

/// <summary>
/// SQLite 大数据批量操作，直接使用 Insertable/Updatable/Savable 实现
/// </summary>
public class SqliteBulkCopyProvider<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T> : BulkCopyProvider<T> where T : class
{
    /// <summary>
    /// 构造函数
    /// </summary>
    /// <param name="ado">ADO操作对象</param>
    /// <param name="dbProvider">数据库提供程序</param>
    public SqliteBulkCopyProvider(IAdo ado, IDbProvider dbProvider) : base(ado, dbProvider) { }

    /// <inheritdoc/>
    public override async Task<int> BulkInsertAsync(IEnumerable<T> entities, CancellationToken cancellationToken = default)
    {
        if (_splitTableContext.EnableSplitTable && (_splitTableService != null || _rowCountSplitTableService != null))
        {
            return await BulkInsertWithSplitTableAsync(entities, cancellationToken).ConfigureAwait(false);
        }

        var insertable = _dbProvider.CreateInsertable<T>(_ado, entities);
        if (_tableNameOverride != null)
            insertable.As(_tableNameOverride);
        return await insertable.ExecuteAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    protected override BulkCopyProvider<T> CreateInstanceForTable(string tableName)
    {
        var instance = new SqliteBulkCopyProvider<T>(_ado, _dbProvider);
        instance._whereColumnNames = _whereColumnNames;
        instance._updateColumnNames = _updateColumnNames;
        instance._tableNameOverride = tableName;
        instance.BatchSize = BatchSize;
        return instance;
    }

    /// <inheritdoc/>
    public override Task<int> BulkUpdateAsync(IEnumerable<T> entities, CancellationToken cancellationToken = default)
    {
        var updatable = _dbProvider.CreateUpdatable<T>(_ado, entities);
        if (_tableNameOverride != null)
            updatable.As(_tableNameOverride);
        if (_whereColumnNames != null)
            updatable.WhereColumns(_whereColumnNames.ToArray());
        if (_updateColumnNames != null)
        {
            var updateColumns = GetUpdateColumns(GetWhereColumns());
            if (updateColumns.Length == 0)
                throw new InvalidOperationException($"Entity {typeof(T).Name} has no updatable columns");
            updatable.UpdateColumns(updateColumns.Select(c => c.PropertyName).ToArray());
        }
        return updatable.ExecuteAsync(cancellationToken);
    }

    /// <inheritdoc/>
    public override Task<int> BulkMergeAsync(IEnumerable<T> entities, CancellationToken cancellationToken = default)
    {
        var savable = _dbProvider.CreateSavable<T>(_ado, entities);
        if (_tableNameOverride != null)
            savable.As(_tableNameOverride);
        if (_whereColumnNames != null)
            savable.WhereColumns(_whereColumnNames);
        if (_updateColumnNames != null)
        {
            var updateColumns = GetUpdateColumns(GetWhereColumns());
            if (updateColumns.Length == 0)
                throw new InvalidOperationException($"Entity {typeof(T).Name} has no updatable columns");
            savable.UpdateColumns(updateColumns.Select(c => c.PropertyName).ToArray());
        }
        return savable.ExecuteAsync(cancellationToken);
    }
}
