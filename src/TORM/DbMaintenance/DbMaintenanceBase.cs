

using TUtility.StringExtension;

namespace TORM;

/// <summary>
/// 数据库维护基类
/// </summary>
public abstract class DbMaintenanceBase : IDbMaintenance
{
    /// <summary>
    /// ADO操作对象
    /// </summary>
    protected IAdo Ado { get; }
    /// <summary>
    /// 数据库提供程序
    /// </summary>
    protected IDbProvider DbProvider { get; }

    /// <summary>
    /// 构造函数
    /// </summary>
    /// <param name="ado">ADO操作对象</param>
    /// <param name="dbProvider">数据库提供程序</param>
    protected DbMaintenanceBase(IAdo ado, IDbProvider dbProvider)
    {
        Ado = ado;
        DbProvider = dbProvider;
    }

    /// <inheritdoc/>
    public abstract Task CreateDatabaseAsync(CancellationToken cancellationToken = default);

    /// <inheritdoc/>
    public abstract Task<bool> TableExistsAsync(string tableName, CancellationToken cancellationToken = default);

    /// <inheritdoc/>
    public abstract Task<List<string>> GetTableNamesAsync(CancellationToken cancellationToken = default);

    /// <inheritdoc/>
    public abstract Task<List<string>> GetTableNamesByPatternAsync(string pattern, CancellationToken cancellationToken = default);

    /// <inheritdoc/>
    public abstract Task<List<DbColumnInfo>> GetColumnInfosAsync(string tableName, CancellationToken cancellationToken = default);

    /// <inheritdoc/>
    public virtual async Task CreateTableAsync(string tableName, List<DbColumnInfo> columns, CancellationToken cancellationToken = default)
    {
        await CreateTableCoreAsync(tableName, columns, cancellationToken).ConfigureAwait(false);
        NotifyTableChanged(tableName, false);
    }

    /// <summary>提供程序只执行建表，统一入口负责分表目录失效。</summary>
    protected abstract Task CreateTableCoreAsync(string tableName, List<DbColumnInfo> columns, CancellationToken cancellationToken);

    /// <inheritdoc/>
    public virtual async Task AddColumnAsync(string tableName, DbColumnInfo column, CancellationToken cancellationToken = default)
    {
        await AddColumnCoreAsync(tableName, column, cancellationToken).ConfigureAwait(false);
        NotifyTableChanged(tableName, false);
    }

    /// <summary>提供程序执行列变更，成功后统一撤销该表的自动初始化状态。</summary>
    protected abstract Task AddColumnCoreAsync(string tableName, DbColumnInfo column, CancellationToken cancellationToken);

    /// <inheritdoc/>
    public virtual async Task<bool> DropTableAsync(string tableName, CancellationToken cancellationToken = default)
    {
        var result = await DropTableCoreAsync(tableName, cancellationToken).ConfigureAwait(false);
        if (result)
            NotifyTableChanged(tableName, true);
        return result;
    }

    /// <summary>提供程序执行删除，统一入口同步清理目录和容量。</summary>
    protected abstract Task<bool> DropTableCoreAsync(string tableName, CancellationToken cancellationToken);

    /// <inheritdoc/>
    public virtual Task<bool> DropTableAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(CancellationToken cancellationToken = default) where T : class
    {
        return DropTableAsync(typeof(T), cancellationToken);
    }

    /// <inheritdoc/>
    public virtual Task<bool> DropTableAsync([DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] Type entityType, CancellationToken cancellationToken = default)
    {
        var entityInfo = EntityInfo.GetEntityInfo(entityType);
        return DropTableAsync(entityInfo.TableName, cancellationToken);
    }

    /// <inheritdoc/>
    public virtual async Task<bool> TruncateTableAsync(string tableName, CancellationToken cancellationToken = default)
    {
        var result = await TruncateTableCoreAsync(tableName, cancellationToken).ConfigureAwait(false);
        if (result)
            NotifyTableChanged(tableName, true);
        return result;
    }

    /// <summary>提供程序清空数据，统一入口撤销容量快照。</summary>
    protected abstract Task<bool> TruncateTableCoreAsync(string tableName, CancellationToken cancellationToken);

    /// <summary>维护成功及事务结束都会清理派生状态，避免回滚后继续使用已撤销的目录。</summary>
    protected void NotifyTableChanged(string tableName, bool resetCounts)
    {
        var runtime = SplitTableRuntime.Get(Ado);
        runtime.InvalidateTable(tableName, resetCounts);
        if (Ado.Transaction != null)
            Ado.EnlistTransactionCompletion(_ => runtime.InvalidateTable(tableName, resetCounts));
    }

    /// <inheritdoc/>
    public virtual Task<bool> TruncateTableAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(string asName = default, CancellationToken cancellationToken = default) where T : class
    {
        var entityInfo = EntityInfo.GetEntityInfo<T>();
        if (!asName.IsNullOrEmpty())
        {
            entityInfo = entityInfo.WithTableName(asName);
        }
        return TruncateTableAsync(entityInfo.TableName, cancellationToken);
    }

    /// <inheritdoc/>
    public virtual Task<bool> TruncateTableAsync(string tableName, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] Type entityType, CancellationToken cancellationToken = default)
    {
        var entityInfo = EntityInfo.GetEntityInfo(entityType).WithTableName(tableName);
        return TruncateTableAsync(entityInfo.TableName, cancellationToken);
    }

    /// <inheritdoc/>
    public virtual async Task<int> TruncateSplitTablesAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(DateTime startTime, DateTime endTime, string asName, SplitTableType? splitTableType = null, CancellationToken cancellationToken = default) where T : class
    {
        var info = EntityInfo.GetEntityInfo<T>().WithTableName(asName);
        var tables = await ResolveMaintenanceTablesAsync(info, startTime, endTime, splitTableType, cancellationToken).ConfigureAwait(false);
        var count = 0;
        foreach (var table in tables)
            if (await TruncateTableAsync(table, cancellationToken).ConfigureAwait(false))
                count++;
        return count;
    }

    /// <inheritdoc/>
    public virtual async Task<int> DropSplitTablesAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(DateTime startTime, DateTime endTime, string asName, SplitTableType? splitTableType = null, CancellationToken cancellationToken = default) where T : class
    {
        var info = EntityInfo.GetEntityInfo<T>().WithTableName(asName);
        var tables = await ResolveMaintenanceTablesAsync(info, startTime, endTime, splitTableType, cancellationToken).ConfigureAwait(false);
        var count = 0;
        foreach (var table in tables)
            if (await DropTableAsync(table, cancellationToken).ConfigureAwait(false))
                count++;
        return count;
    }

    /// <summary>维护与查询共用真实目录，覆盖时间、行数及混合策略；错误和取消均向调用方传播。</summary>
    private Task<IReadOnlyList<string>> ResolveMaintenanceTablesAsync(EntityInfo info, DateTime startTime, DateTime endTime,
        SplitTableType? splitType, CancellationToken cancellationToken)
    {
        var type = splitType ?? info.SplitType;
        var time = Ado.ConnectionConfig.SplitTableService ?? new DefaultSplitTableService(type);
        ISplitTableService? enabledTime = time.Enable ? time : null;
        IRowCountSplitTableService? rows = info.MaxRowCount > 0
            ? Ado.ConnectionConfig.RowCountSplitTableService ?? new RowCountSplitTableService(info.MaxRowCount) : null;
        return SplitTableResolver.GetSplitTableNamesAsync(info.TableName, SplitTableContext.CrossTable(startTime, endTime), enabledTime, rows, Ado, cancellationToken);
    }

    /// <inheritdoc/>
    public virtual async Task CreateIndexAsync(string tableName, string indexName, IReadOnlyList<string> columns, bool isUnique = false, IReadOnlyList<OrderByType>? orderByTypes = null, CancellationToken cancellationToken = default)
    {
        await CreateIndexCoreAsync(tableName, indexName, columns, isUnique, orderByTypes, cancellationToken).ConfigureAwait(false);
        NotifyTableChanged(tableName, false);
    }

    /// <summary>索引 DDL 与目录状态的通知分离，所有提供程序使用同一失效边界。</summary>
    protected abstract Task CreateIndexCoreAsync(string tableName, string indexName, IReadOnlyList<string> columns, bool isUnique, IReadOnlyList<OrderByType>? orderByTypes, CancellationToken cancellationToken);

    /// <inheritdoc/>
    public abstract Task<bool> IndexExistsAsync(string tableName, string indexName, string? schema = null, CancellationToken cancellationToken = default);

    /// <inheritdoc/>
    public virtual async Task<bool> DropIndexAsync(string tableName, string indexName, CancellationToken cancellationToken = default)
    {
        var result = await DropIndexCoreAsync(tableName, indexName, cancellationToken).ConfigureAwait(false);
        if (result)
            NotifyTableChanged(tableName, false);
        return result;
    }

    /// <summary>提供程序删除索引，未实现时保留明确的不支持错误。</summary>
    protected virtual Task<bool> DropIndexCoreAsync(string tableName, string indexName, CancellationToken cancellationToken)
    {
        throw new NotSupportedException($"Database maintenance does not support dropping index {indexName}.");
    }

    /// <inheritdoc/>
    public abstract Task<List<DbIndexInfo>> GetIndexInfosAsync(string tableName, CancellationToken cancellationToken = default);
}
