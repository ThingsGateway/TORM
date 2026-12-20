

using System.Collections.Concurrent;

namespace TORM;

/// <summary>
/// OrmClient - 分表操作入口
/// </summary>
public partial class OrmClient
{
    /// <summary>显式搬移一条分表记录：保留完整主键，使用原快照定位旧表，将新快照写入新策略目标；删除和插入共用事务。</summary>
    public async Task<int> MoveSplitTableAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(
        T original, T replacement, string? asName = null, CancellationToken cancellationToken = default) where T : class
    {
        ArgumentNullException.ThrowIfNull(original);
        ArgumentNullException.ThrowIfNull(replacement);
        var client = GetClientForEntity<T>();
        var info = EntityInfo.GetEntityInfo<T>();
        var time = client.GetSplitTableService<T>();
        var rows = client.GetRowCountSplitTableService<T>();
        if (info.PrimaryKeys.Count == 0 || time == null && rows == null)
            throw new InvalidOperationException("Moving split records requires primary keys and a split-table strategy.");
        if (info.PrimaryKeys.Any(key => key.IsIdentity))
            throw new NotSupportedException("Explicit split moves require caller-assigned primary keys.");
        foreach (var key in info.PrimaryKeys)
            if (!System.Collections.StructuralComparisons.StructuralEqualityComparer.Equals(
                key.PropertyInfo.GetValueFast(original), key.PropertyInfo.GetValueFast(replacement)))
                throw new ArgumentException("Moving a split record must preserve every primary key.", nameof(replacement));
        var baseName = asName ?? info.TableName;
        await SplitTableWriteExecutor.ExecuteAsync(info, client.Ado, baseName, new[] { replacement }, time, rows, client.CodeFirst,
            async (chunk, table, token) =>
            {
                var affected = await client.DbProvider.CreateInsertable(client.Ado, chunk).As(table).ExecuteAsync(token).ConfigureAwait(false);
                if (affected != 1)
                    throw new InvalidOperationException("The replacement record was not inserted exactly once.");
                return new SplitTableWriteResult(affected, 0);
            }, cancellationToken, async token =>
            {
                var deleted = await client.Deletable(original).As(baseName).SplitTable().ExecuteAsync(token).ConfigureAwait(false);
                if (deleted != 1)
                    throw new InvalidOperationException("The original split record was not found exactly once.");
                return deleted;
            }).ConfigureAwait(false);
        return 1;
    }

    /// <summary>首次使用内置记录数分表策略时才分配服务缓存。</summary>
    private ConcurrentDictionary<Type, object>? _rowCountSplitServices;
    /// <summary>普通实体和外部提供的时间分表服务不需要此缓存。</summary>
    private ConcurrentDictionary<Type, object>? _splitTableServices;

    /// <summary>外部修改表结构或分表策略后，使当前数据库协调域的目录、容量和自动初始化状态重新读取。</summary>
    public void RefreshSplitTableMetadata() => SplitTableRuntime.Get(Ado).Invalidate();

    /// <summary>
    /// 获取实体对应的时间分表服务
    /// </summary>
    public ISplitTableService? GetSplitTableService<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>() where T : class
    {
        var entityInfo = EntityInfo.GetEntityInfo<T>();
        if (SplitTableService != null)
            return SplitTableService.Enable ? SplitTableService : null;

        if (entityInfo.SplitType == SplitTableType.None)
            return null;

        var services = LazyInitializer.EnsureInitialized(ref _splitTableServices, static () => new());
        return (ISplitTableService)services.GetOrAdd(
            typeof(T),
            static (_, splitType) => new DefaultSplitTableService(splitType), entityInfo.SplitType);
    }

    /// <summary>
    /// 获取实体对应的记录数分表服务
    /// </summary>
    public IRowCountSplitTableService? GetRowCountSplitTableService<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>() where T : class
    {
        var entityInfo = EntityInfo.GetEntityInfo<T>();
        if (entityInfo.MaxRowCount <= 0)
            return null;

        if (RowCountSplitTableService != null)
            return RowCountSplitTableService;

        var services = LazyInitializer.EnsureInitialized(ref _rowCountSplitServices, static () => new());
        return (IRowCountSplitTableService)services.GetOrAdd(
            typeof(T),
            static (_, maxRowCount) => new RowCountSplitTableService(maxRowCount), entityInfo.MaxRowCount);
    }

    /// <summary>
    /// 获取指定时间对应的分表名
    /// </summary>
    public string GetSplitTableName<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(DateTime dateTime, string? asName = null) where T : class
    {
        var entityInfo = EntityInfo.GetEntityInfo<T>().WithTableName(asName);
        var service = GetSplitTableService<T>()
            ?? throw new InvalidOperationException($"Entity {typeof(T).Name} is not configured for time-based table splitting");
        return SplitTableHelper.GetTableName(entityInfo, dateTime, service);
    }

    /// <summary>
    /// 获取时间范围内所有分表名
    /// </summary>
    public IReadOnlyList<string> GetSplitTableNames<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(DateTime startTime, DateTime endTime, string? asName = null) where T : class
    {
        if (startTime == DateTime.MinValue)
        {
            throw new ArgumentException("When startTime is DateTime.MinValue, database query is required to get existing table names, please use GetSplitTableNamesAsync async method", nameof(startTime));
        }

        var entityInfo = EntityInfo.GetEntityInfo<T>().WithTableName(asName);
        var service = GetSplitTableService<T>()
            ?? throw new InvalidOperationException($"Entity {typeof(T).Name} is not configured for time-based table splitting");
        return SplitTableHelper.GetTableNames(entityInfo, startTime, endTime, service);
    }

    /// <summary>
    /// 获取时间范围内所有分表名（异步，支持 DateTime.MinValue 查询现有表）
    /// </summary>
    public async Task<IReadOnlyList<string>> GetSplitTableNamesAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(DateTime startTime, DateTime endTime, string? asName = null, CancellationToken cancellationToken = default) where T : class
    {
        var entityInfo = EntityInfo.GetEntityInfo<T>().WithTableName(asName);
        var service = GetSplitTableService<T>()
            ?? throw new InvalidOperationException($"Entity {typeof(T).Name} is not configured for time-based table splitting");

        if (startTime == DateTime.MinValue)
        {
            return await GetExistingTablesByEndTimeAsync(entityInfo.TableName, service, endTime, cancellationToken).ConfigureAwait(false);
        }

        return SplitTableHelper.GetTableNames(entityInfo, startTime, endTime, service);
    }

    private Task<IReadOnlyList<string>> GetExistingTablesByEndTimeAsync(string baseTableName, ISplitTableService splitService, DateTime endTime, CancellationToken cancellationToken)
    {
        return SplitTableResolver.GetExistingTablesByEndTimeAsync(baseTableName, splitService, endTime, Ado, cancellationToken);
    }
}
