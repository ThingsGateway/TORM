//------------------------------------------------------------------------------
//  此代码版权声明为全文件覆盖，如有原作者特别声明，会在下方手动补充
//  此代码版权（除特别声明外的代码）归作者本人Diego所有
//  源代码使用协议遵循本仓库的开源协议及附加协议
//  Gitee源代码仓库：https://gitee.com/diego2098/ThingsGateway
//  Github源代码仓库：https://github.com/kimdiego2098/ThingsGateway
//  使用文档：https://thingsgateway.cn/
//  QQ群：605534569
//------------------------------------------------------------------------------

using System.Collections.Concurrent;

namespace TORM;

/// <summary>
/// OrmClient - 分表操作入口
/// </summary>
public sealed partial class OrmClient
{
    private readonly ConcurrentDictionary<Type, object> _rowCountSplitServices = new();

    /// <summary>
    /// 获取实体对应的时间分表服务
    /// </summary>
    internal ISplitTableService? GetSplitTableService<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>() where T : class
    {
        var entityInfo = EntityInfo.GetEntityInfo<T>();
        if (entityInfo.SplitType == SplitTableType.None)
            return null;

        return SplitTableService ?? new DefaultSplitTableService(entityInfo.SplitType);
    }

    /// <summary>
    /// 获取实体对应的记录数分表服务
    /// </summary>
    internal IRowCountSplitTableService? GetRowCountSplitTableService<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>() where T : class
    {
        var entityInfo = EntityInfo.GetEntityInfo<T>();
        if (entityInfo.MaxRowCount <= 0)
            return null;

        if (RowCountSplitTableService != null)
            return RowCountSplitTableService;

        return (IRowCountSplitTableService)_rowCountSplitServices.GetOrAdd(
            typeof(T),
            _ => new RowCountSplitTableService(entityInfo.MaxRowCount));
    }

    /// <summary>
    /// 获取所有需要查询的分表名（自动处理时间分表、记录数分表、混合策略）
    /// </summary>
    private static async Task<IReadOnlyList<string>> GetAllSplitTableNamesAsync<T>(
        OrmClient client,
        EntityInfo entityInfo,
        DateTime? startTime,
        DateTime? endTime,
        ISplitTableService? splitService,
        IRowCountSplitTableService? rowCountService,
        CancellationToken cancellationToken) where T : class
    {
        var result = new List<string>();

        if (splitService == null && rowCountService == null)
        {
            result.Add(entityInfo.TableName);
            return result;
        }

        if (rowCountService != null && splitService != null)
        {
            var timeTables = startTime.HasValue && endTime.HasValue
                ? splitService.GetTableNames(entityInfo.TableName, startTime.Value, endTime.Value)
                : [entityInfo.TableName];

            foreach (var timeTable in timeTables)
            {
                var rowTables = await rowCountService.GetTableNamesAsync(timeTable, client.Ado, cancellationToken).ConfigureAwait(false);
                result.AddRange(rowTables);
            }
        }
        else if (rowCountService != null)
        {
            var tables = await rowCountService.GetTableNamesAsync(entityInfo.TableName, client.Ado, cancellationToken).ConfigureAwait(false);
            result.AddRange(tables);
        }
        else if (splitService != null && startTime.HasValue && endTime.HasValue)
        {
            var tables = splitService.GetTableNames(entityInfo.TableName, startTime.Value, endTime.Value);
            result.AddRange(tables);
        }
        else
        {
            result.Add(entityInfo.TableName);
        }

        return result;
    }

    /// <summary>
    /// 获取指定时间对应的分表名
    /// </summary>
    public string GetSplitTableName<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(DateTime dateTime, string asName = null) where T : class
    {
        var entityInfo = EntityInfo.GetEntityInfo<T>().WithTableName(asName);
        var service = GetSplitTableService<T>()
            ?? throw new InvalidOperationException($"实体 {typeof(T).Name} 未配置时间分表");
        return SplitTableHelper.GetTableName(entityInfo, dateTime, service);
    }

    /// <summary>
    /// 获取时间范围内所有分表名
    /// </summary>
    public IReadOnlyList<string> GetSplitTableNames<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(DateTime startTime, DateTime endTime, string asName = null) where T : class
    {
        var entityInfo = EntityInfo.GetEntityInfo<T>().WithTableName(asName);
        var service = GetSplitTableService<T>()
            ?? throw new InvalidOperationException($"实体 {typeof(T).Name} 未配置时间分表");
        return SplitTableHelper.GetTableNames(entityInfo, startTime, endTime, service);
    }

    /// <summary>
    /// 对分表实体执行插入操作，自动按分表策略路由到正确的表
    /// </summary>
    public async Task<int> SplitInsertableAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(IEnumerable<T> entities, string asName = null, CancellationToken cancellationToken = default) where T : class
    {
        var client = GetClientForEntity<T>();
        var entityInfo = EntityInfo.GetEntityInfo<T>().WithTableName(asName);
        var splitService = client.GetSplitTableService<T>();
        var rowCountService = client.GetRowCountSplitTableService<T>();

        if (splitService == null && rowCountService == null)
        {
            return await client.Insertable(entities).As(asName).ExecuteAsync(cancellationToken).ConfigureAwait(false);
        }

        int totalAffected = 0;

        if (rowCountService != null && splitService != null)
        {
            var timeGroups = SplitTableHelper.GroupByTimeTable(entityInfo, entities, splitService);
            foreach (var (_, (timeTableName, groupEntities)) in timeGroups)
            {
                var finalTableName = await rowCountService.GetTableNameAsync(timeTableName, client.Ado, cancellationToken).ConfigureAwait(false);
                await EnsureSplitTableExistsAsync<T>(client, entityInfo, finalTableName, cancellationToken).ConfigureAwait(false);

                var insertable = client.DbProvider.CreateInsertable<T>(client.Ado, groupEntities);
                insertable.As(finalTableName);
                var affected = await insertable.ExecuteAsync(cancellationToken).ConfigureAwait(false);
                totalAffected += affected;
                rowCountService.NotifyInserted(finalTableName, affected);
            }
        }
        else if (rowCountService != null)
        {
            var finalTableName = await rowCountService.GetTableNameAsync(entityInfo.TableName, client.Ado, cancellationToken).ConfigureAwait(false);
            await EnsureSplitTableExistsAsync<T>(client, entityInfo, finalTableName, cancellationToken).ConfigureAwait(false);

            var insertable = client.DbProvider.CreateInsertable<T>(client.Ado, entities);
            insertable.As(finalTableName);
            var affected = await insertable.ExecuteAsync(cancellationToken).ConfigureAwait(false);
            totalAffected += affected;
            rowCountService.NotifyInserted(finalTableName, affected);
        }
        else
        {
            var groups = SplitTableHelper.GroupByTable(entityInfo, entities, splitService!);
            foreach (var (tableName, groupEntities) in groups)
            {
                await EnsureSplitTableExistsAsync<T>(client, entityInfo, tableName, cancellationToken).ConfigureAwait(false);

                var insertable = client.DbProvider.CreateInsertable<T>(client.Ado, groupEntities);
                insertable.As(tableName);
                totalAffected += await insertable.ExecuteAsync(cancellationToken).ConfigureAwait(false);
            }
        }

        return totalAffected;
    }

    /// <summary>
    /// 对分表实体执行Saveable操作，自动按分表策略路由到正确的表
    /// 注意：对于记录数分表，由于无法确定数据在哪个分表，此方法等同于 SplitInsertableAsync
    /// </summary>
    public async Task<int> SplitSaveableAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(IEnumerable<T> entities, string asName = null, CancellationToken cancellationToken = default) where T : class
    {
        var client = GetClientForEntity<T>();
        var entityInfo = EntityInfo.GetEntityInfo<T>().WithTableName(asName);
        var splitService = client.GetSplitTableService<T>();
        var rowCountService = client.GetRowCountSplitTableService<T>();

        if (splitService == null && rowCountService == null)
        {
            return await client.Saveable(entities).As(asName).ExecuteAsync(cancellationToken).ConfigureAwait(false);
        }

        if (rowCountService != null)
        {
            return await SplitInsertableAsync(entities, asName, cancellationToken).ConfigureAwait(false);
        }

        var groups = SplitTableHelper.GroupByTable(entityInfo, entities, splitService!);
        int totalAffected = 0;

        foreach (var (tableName, groupEntities) in groups)
        {
            await EnsureSplitTableExistsAsync<T>(client, entityInfo, tableName, cancellationToken).ConfigureAwait(false);

            var saveable = client.DbProvider.CreateSaveable<T>(client.Ado, groupEntities);
            saveable.As(tableName);
            totalAffected += await saveable.ExecuteAsync(cancellationToken).ConfigureAwait(false);
        }

        return totalAffected;
    }

    /// <summary>
    /// 确保分表存在，如果不存在则通过CodeFirst创建
    /// </summary>
    private static async Task EnsureSplitTableExistsAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(
        OrmClient client, EntityInfo entityInfo, string tableName, CancellationToken cancellationToken) where T : class
    {
        if (client.CodeFirst != null)
        {
            await client.CodeFirst.InitTableAsync(tableName, entityInfo, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// 对分表实体执行更新操作，自动按分表策略路由到正确的表
    /// </summary>
    public async Task<int> SplitUpdateableAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(IEnumerable<T> entities, Action<IUpdateable<T>>? configure = null, string asName = null, CancellationToken cancellationToken = default) where T : class
    {
        var client = GetClientForEntity<T>();
        var entityInfo = EntityInfo.GetEntityInfo<T>().WithTableName(asName);
        var splitService = client.GetSplitTableService<T>();
        var rowCountService = client.GetRowCountSplitTableService<T>();

        if (splitService == null && rowCountService == null)
        {
            var updateable = client.DbProvider.CreateUpdateable<T>(client.Ado, entities);
            configure?.Invoke(updateable);
            return await updateable.As(asName).ExecuteAsync(cancellationToken).ConfigureAwait(false);
        }

        int totalAffected = 0;

        if (rowCountService != null && splitService != null)
        {
            var timeGroups = SplitTableHelper.GroupByTimeTable(entityInfo, entities, splitService);
            foreach (var (_, (timeTableName, groupEntities)) in timeGroups)
            {
                var tableNames = await rowCountService.GetTableNamesAsync(timeTableName, client.Ado, cancellationToken).ConfigureAwait(false);
                foreach (var tableName in tableNames)
                {
                    var updateable = client.DbProvider.CreateUpdateable<T>(client.Ado, groupEntities);
                    updateable.As(tableName);
                    configure?.Invoke(updateable);
                    totalAffected += await updateable.ExecuteAsync(cancellationToken).ConfigureAwait(false);
                }
            }
        }
        else if (rowCountService != null)
        {
            var tableNames = await rowCountService.GetTableNamesAsync(entityInfo.TableName, client.Ado, cancellationToken).ConfigureAwait(false);
            foreach (var tableName in tableNames)
            {
                var updateable = client.DbProvider.CreateUpdateable<T>(client.Ado, entities);
                updateable.As(tableName);
                configure?.Invoke(updateable);
                totalAffected += await updateable.ExecuteAsync(cancellationToken).ConfigureAwait(false);
            }
        }
        else
        {
            var groups = SplitTableHelper.GroupByTable(entityInfo, entities, splitService!);
            foreach (var (tableName, groupEntities) in groups)
            {
                var updateable = client.DbProvider.CreateUpdateable<T>(client.Ado, groupEntities);
                updateable.As(tableName);
                configure?.Invoke(updateable);
                totalAffected += await updateable.ExecuteAsync(cancellationToken).ConfigureAwait(false);
            }
        }

        return totalAffected;
    }

    /// <summary>
    /// 对分表实体执行删除操作，自动按分表策略路由到正确的表
    /// </summary>
    public async Task<int> SplitDeleteableAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(IEnumerable<T> entities, string asName = null, CancellationToken cancellationToken = default) where T : class
    {
        var client = GetClientForEntity<T>();
        var entityInfo = EntityInfo.GetEntityInfo<T>().WithTableName(asName);
        var splitService = client.GetSplitTableService<T>();
        var rowCountService = client.GetRowCountSplitTableService<T>();

        if (splitService == null && rowCountService == null)
        {
            return await client.Deleteable(entities).As(asName).ExecuteAsync(cancellationToken).ConfigureAwait(false);
        }

        int totalAffected = 0;

        if (rowCountService != null && splitService != null)
        {
            var timeGroups = SplitTableHelper.GroupByTimeTable(entityInfo, entities, splitService);
            foreach (var (_, (timeTableName, groupEntities)) in timeGroups)
            {
                var tableNames = await rowCountService.GetTableNamesAsync(timeTableName, client.Ado, cancellationToken).ConfigureAwait(false);
                foreach (var tableName in tableNames)
                {
                    var deleteable = client.DbProvider.CreateDeleteable<T>(client.Ado, groupEntities);
                    deleteable.As(tableName);
                    totalAffected += await deleteable.ExecuteAsync(cancellationToken).ConfigureAwait(false);
                }
            }
        }
        else if (rowCountService != null)
        {
            var tableNames = await rowCountService.GetTableNamesAsync(entityInfo.TableName, client.Ado, cancellationToken).ConfigureAwait(false);
            foreach (var tableName in tableNames)
            {
                var deleteable = client.DbProvider.CreateDeleteable<T>(client.Ado, entities);
                deleteable.As(tableName);
                totalAffected += await deleteable.ExecuteAsync(cancellationToken).ConfigureAwait(false);
            }
        }
        else
        {
            var groups = SplitTableHelper.GroupByTable(entityInfo, entities, splitService!);
            foreach (var (tableName, groupEntities) in groups)
            {
                var deleteable = client.DbProvider.CreateDeleteable<T>(client.Ado, groupEntities);
                deleteable.As(tableName);
                totalAffected += await deleteable.ExecuteAsync(cancellationToken).ConfigureAwait(false);
            }
        }

        return totalAffected;
    }

    /// <summary>
    /// 对分表执行条件删除操作，自动跨所有分表执行（时间分表可指定范围）
    /// </summary>
    public async Task<int> SplitDeleteableAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(Action<IDeleteable<T>> configure, string asName = null, DateTime? startTime = null, DateTime? endTime = null, CancellationToken cancellationToken = default) where T : class
    {
        var client = GetClientForEntity<T>();
        var entityInfo = EntityInfo.GetEntityInfo<T>().WithTableName(asName);
        var splitService = client.GetSplitTableService<T>();
        var rowCountService = client.GetRowCountSplitTableService<T>();

        if (splitService == null && rowCountService == null)
        {
            var deleteable = client.DbProvider.CreateDeleteable<T>(client.Ado);
            configure(deleteable);
            return await deleteable.As(asName).ExecuteAsync(cancellationToken).ConfigureAwait(false);
        }

        var tableNames = await GetAllSplitTableNamesAsync<T>(client, entityInfo, startTime, endTime, splitService, rowCountService, cancellationToken).ConfigureAwait(false);
        int totalAffected = 0;

        foreach (var tableName in tableNames)
        {
            try
            {
                var deleteable = client.DbProvider.CreateDeleteable<T>(client.Ado);
                deleteable.As(tableName);
                configure(deleteable);
                totalAffected += await deleteable.ExecuteAsync(cancellationToken).ConfigureAwait(false);
            }
            catch
            {
            }
        }

        return totalAffected;
    }

    /// <summary>
    /// 对分表执行条件更新操作，自动跨所有分表执行（时间分表可指定范围）
    /// </summary>
    public async Task<int> SplitUpdateableAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(T entity, Action<IUpdateable<T>> configure, string asName = null, DateTime? startTime = null, DateTime? endTime = null, CancellationToken cancellationToken = default) where T : class
    {
        var client = GetClientForEntity<T>();
        var entityInfo = EntityInfo.GetEntityInfo<T>().WithTableName(asName);
        var splitService = client.GetSplitTableService<T>();
        var rowCountService = client.GetRowCountSplitTableService<T>();

        if (splitService == null && rowCountService == null)
        {
            var updateable = client.DbProvider.CreateUpdateable<T>(client.Ado, [entity]);
            configure(updateable);
            return await updateable.As(asName).ExecuteAsync(cancellationToken).ConfigureAwait(false);
        }

        var tableNames = await GetAllSplitTableNamesAsync<T>(client, entityInfo, startTime, endTime, splitService, rowCountService, cancellationToken).ConfigureAwait(false);
        int totalAffected = 0;

        foreach (var tableName in tableNames)
        {
            try
            {
                var updateable = client.DbProvider.CreateUpdateable<T>(client.Ado, [entity]);
                updateable.As(tableName);
                configure(updateable);
                totalAffected += await updateable.ExecuteAsync(cancellationToken).ConfigureAwait(false);
            }
            catch
            {
            }
        }

        return totalAffected;
    }

    /// <summary>
    /// 对分表实体执行查询操作，自动跨所有分表查询并合并结果（时间分表可指定范围）
    /// </summary>
    public async Task<List<T>> SplitQueryableAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(Action<IOrmQueryable<T>>? configure = null, string asName = null, DateTime? startTime = null, DateTime? endTime = null, CancellationToken cancellationToken = default) where T : class
    {
        var client = GetClientForEntity<T>();
        var entityInfo = EntityInfo.GetEntityInfo<T>().WithTableName(asName);
        var splitService = client.GetSplitTableService<T>();
        var rowCountService = client.GetRowCountSplitTableService<T>();

        if (splitService == null && rowCountService == null)
        {
            var queryable = client.DbProvider.CreateQueryable<T>(client.Ado);
            configure?.Invoke(queryable);
            return await queryable.As(asName).ToListAsync(cancellationToken).ConfigureAwait(false);
        }

        var tableNames = await GetAllSplitTableNamesAsync<T>(client, entityInfo, startTime, endTime, splitService, rowCountService, cancellationToken).ConfigureAwait(false);
        var result = new List<T>();

        foreach (var tableName in tableNames)
        {
            try
            {
                var queryable = client.DbProvider.CreateQueryable<T>(client.Ado);
                queryable.As(tableName);
                configure?.Invoke(queryable);
                var items = await queryable.ToListAsync(cancellationToken).ConfigureAwait(false);
                result.AddRange(items);
            }
            catch
            {
            }
        }

        return result;
    }

    /// <summary>
    /// 跨分表统计数量（时间分表可指定范围）
    /// </summary>
    public async Task<int> SplitCountAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(Action<IOrmQueryable<T>>? configure = null, string asName = null, DateTime? startTime = null, DateTime? endTime = null, CancellationToken cancellationToken = default) where T : class
    {
        var client = GetClientForEntity<T>();
        var entityInfo = EntityInfo.GetEntityInfo<T>().WithTableName(asName);
        var splitService = client.GetSplitTableService<T>();
        var rowCountService = client.GetRowCountSplitTableService<T>();

        if (splitService == null && rowCountService == null)
        {
            var queryable = client.DbProvider.CreateQueryable<T>(client.Ado);
            configure?.Invoke(queryable);
            return await queryable.As(asName).CountAsync(cancellationToken).ConfigureAwait(false);
        }

        var tableNames = await GetAllSplitTableNamesAsync<T>(client, entityInfo, startTime, endTime, splitService, rowCountService, cancellationToken).ConfigureAwait(false);
        int totalCount = 0;

        foreach (var tableName in tableNames)
        {
            try
            {
                var queryable = client.DbProvider.CreateQueryable<T>(client.Ado);
                queryable.As(tableName);
                configure?.Invoke(queryable);
                totalCount += await queryable.CountAsync(cancellationToken).ConfigureAwait(false);
            }
            catch
            {
            }
        }

        return totalCount;
    }

    /// <summary>
    /// 对分表实体执行BulkInsertAsync插入操作，自动按分表策略路由到正确的表
    /// </summary>
    public async Task<int> SplitBulkInsertAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(IEnumerable<T> entities, string asName = null, CancellationToken cancellationToken = default) where T : class
    {
        var client = GetClientForEntity<T>();
        var entityInfo = EntityInfo.GetEntityInfo<T>().WithTableName(asName);
        var splitService = client.GetSplitTableService<T>();
        var rowCountService = client.GetRowCountSplitTableService<T>();

        if (splitService == null && rowCountService == null)
        {
            return await client.BulkCopy<T>().As(asName).BulkInsertAsync(entities, cancellationToken).ConfigureAwait(false);
        }

        int totalAffected = 0;

        if (rowCountService != null && splitService != null)
        {
            var timeGroups = SplitTableHelper.GroupByTimeTable(entityInfo, entities, splitService);
            foreach (var (_, (timeTableName, groupEntities)) in timeGroups)
            {
                var finalTableName = await rowCountService.GetTableNameAsync(timeTableName, client.Ado, cancellationToken).ConfigureAwait(false);
                await EnsureSplitTableExistsAsync<T>(client, entityInfo, finalTableName, cancellationToken).ConfigureAwait(false);

                var bulkCopy = client.DbProvider.CreateBulkCopy<T>(client.Ado);
                bulkCopy.As(finalTableName);
                var affected = await bulkCopy.BulkInsertAsync(groupEntities, cancellationToken).ConfigureAwait(false);
                totalAffected += affected;
                rowCountService.NotifyInserted(finalTableName, affected);
            }
        }
        else if (rowCountService != null)
        {
            var finalTableName = await rowCountService.GetTableNameAsync(entityInfo.TableName, client.Ado, cancellationToken).ConfigureAwait(false);
            await EnsureSplitTableExistsAsync<T>(client, entityInfo, finalTableName, cancellationToken).ConfigureAwait(false);

            var bulkCopy = client.DbProvider.CreateBulkCopy<T>(client.Ado);
            bulkCopy.As(finalTableName);
            var affected = await bulkCopy.BulkInsertAsync(entities, cancellationToken).ConfigureAwait(false);
            totalAffected += affected;
            rowCountService.NotifyInserted(finalTableName, affected);
        }
        else
        {
            var groups = SplitTableHelper.GroupByTable(entityInfo, entities, splitService!);
            foreach (var (tableName, groupEntities) in groups)
            {
                await EnsureSplitTableExistsAsync<T>(client, entityInfo, tableName, cancellationToken).ConfigureAwait(false);

                var bulkCopy = client.DbProvider.CreateBulkCopy<T>(client.Ado);
                bulkCopy.As(tableName);
                totalAffected += await bulkCopy.BulkInsertAsync(groupEntities, cancellationToken).ConfigureAwait(false);
            }
        }

        return totalAffected;
    }

    /// <summary>
    /// 对分表实体执行BulkUpdateAsync更新操作，自动按分表策略路由到正确的表
    /// </summary>
    public async Task<int> SplitBulkUpdateAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(IEnumerable<T> entities, string asName = null, CancellationToken cancellationToken = default) where T : class
    {
        var client = GetClientForEntity<T>();
        var entityInfo = EntityInfo.GetEntityInfo<T>().WithTableName(asName);
        var splitService = client.GetSplitTableService<T>();
        var rowCountService = client.GetRowCountSplitTableService<T>();

        if (splitService == null && rowCountService == null)
        {
            return await client.BulkCopy<T>().As(asName).BulkUpdateAsync(entities, cancellationToken).ConfigureAwait(false);
        }

        int totalAffected = 0;

        if (rowCountService != null && splitService != null)
        {
            var timeGroups = SplitTableHelper.GroupByTimeTable(entityInfo, entities, splitService);
            foreach (var (_, (timeTableName, groupEntities)) in timeGroups)
            {
                var tableNames = await rowCountService.GetTableNamesAsync(timeTableName, client.Ado, cancellationToken).ConfigureAwait(false);
                foreach (var tableName in tableNames)
                {
                    var bulkCopy = client.DbProvider.CreateBulkCopy<T>(client.Ado);
                    bulkCopy.As(tableName);
                    totalAffected += await bulkCopy.BulkUpdateAsync(groupEntities, cancellationToken).ConfigureAwait(false);
                }
            }
        }
        else if (rowCountService != null)
        {
            var tableNames = await rowCountService.GetTableNamesAsync(entityInfo.TableName, client.Ado, cancellationToken).ConfigureAwait(false);
            foreach (var tableName in tableNames)
            {
                var bulkCopy = client.DbProvider.CreateBulkCopy<T>(client.Ado);
                bulkCopy.As(tableName);
                totalAffected += await bulkCopy.BulkUpdateAsync(entities, cancellationToken).ConfigureAwait(false);
            }
        }
        else
        {
            var groups = SplitTableHelper.GroupByTable(entityInfo, entities, splitService!);
            foreach (var (tableName, groupEntities) in groups)
            {
                var bulkCopy = client.DbProvider.CreateBulkCopy<T>(client.Ado);
                bulkCopy.As(tableName);
                totalAffected += await bulkCopy.BulkUpdateAsync(groupEntities, cancellationToken).ConfigureAwait(false);
            }
        }

        return totalAffected;
    }

    /// <summary>
    /// 对分表实体执行BulkMergeAsync插入更新操作，自动按分表策略路由到正确的表
    /// 注意：对于记录数分表，由于无法确定数据在哪个分表，此方法等同于 SplitBulkInsertAsync
    /// </summary>
    public async Task<int> SplitBulkMergeAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(IEnumerable<T> entities, string asName = null, CancellationToken cancellationToken = default) where T : class
    {
        var client = GetClientForEntity<T>();
        var entityInfo = EntityInfo.GetEntityInfo<T>().WithTableName(asName);
        var splitService = client.GetSplitTableService<T>();
        var rowCountService = client.GetRowCountSplitTableService<T>();

        if (splitService == null && rowCountService == null)
        {
            return await client.BulkCopy<T>().As(asName).BulkMergeAsync(entities, cancellationToken).ConfigureAwait(false);
        }

        if (rowCountService != null)
        {
            return await SplitBulkInsertAsync(entities, asName, cancellationToken).ConfigureAwait(false);
        }

        var groups = SplitTableHelper.GroupByTable(entityInfo, entities, splitService!);
        int totalAffected = 0;

        foreach (var (tableName, groupEntities) in groups)
        {
            await EnsureSplitTableExistsAsync<T>(client, entityInfo, tableName, cancellationToken).ConfigureAwait(false);

            var bulkCopy = client.DbProvider.CreateBulkCopy<T>(client.Ado);
            bulkCopy.As(tableName);
            totalAffected += await bulkCopy.BulkMergeAsync(groupEntities, cancellationToken).ConfigureAwait(false);
        }

        return totalAffected;
    }
}
