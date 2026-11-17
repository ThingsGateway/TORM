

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
    public SqliteBulkCopyProvider(AdoProvider ado, IDbProvider dbProvider) : base(ado, dbProvider) { }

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
        if (_splitTableContext.EnableSplitTable)
            return BulkModifyWithSplitTableAsync(entities, false, cancellationToken);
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
        if (_splitTableContext.EnableSplitTable)
            return BulkModifyWithSplitTableAsync(entities, true, cancellationToken);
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
