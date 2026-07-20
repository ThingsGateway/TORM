//------------------------------------------------------------------------------
//  此代码版权声明为全文件覆盖，如有原作者特别声明，会在下方手动补充
//  此代码版权（除特别声明外的代码）归作者本人Diego所有
//  源代码使用协议遵循本仓库的开源协议及附加协议
//  Gitee源代码仓库：https://gitee.com/diego2098/ThingsGateway
//  Github源代码仓库：https://github.com/kimdiego2098/ThingsGateway
//  使用文档：https://runtime.thingsgateway.cn/
//  QQ群：605534569
//------------------------------------------------------------------------------

using System.Collections.Concurrent;

namespace TORM;

/// <summary>
/// OrmClient - 分表操作入口
/// </summary>
public partial class OrmClient
{
    private readonly ConcurrentDictionary<Type, object> _rowCountSplitServices = new();
    private readonly ConcurrentDictionary<Type, object> _splitTableServices = new();

    /// <summary>
    /// 获取实体对应的时间分表服务
    /// </summary>
    public ISplitTableService? GetSplitTableService<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>() where T : class
    {
        var entityInfo = EntityInfo.GetEntityInfo<T>();
        if (SplitTableService != null)
            return SplitTableService;

        if (entityInfo.SplitType == SplitTableType.None)
            return null;

        return (ISplitTableService)_splitTableServices.GetOrAdd(
            typeof(T),
            _ => new DefaultSplitTableService(entityInfo.SplitType));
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

        return (IRowCountSplitTableService)_rowCountSplitServices.GetOrAdd(
            typeof(T),
            _ => new RowCountSplitTableService(entityInfo.MaxRowCount));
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
