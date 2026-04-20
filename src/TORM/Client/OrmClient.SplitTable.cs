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
public partial class OrmClient
{
    private readonly ConcurrentDictionary<Type, object> _rowCountSplitServices = new();

    /// <summary>
    /// 获取实体对应的时间分表服务
    /// </summary>
    internal ISplitTableService? GetSplitTableService<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>() where T : class
    {
        var entityInfo = EntityInfo.GetEntityInfo<T>();
        if (SplitTableService != null)
            return SplitTableService;

        if (entityInfo.SplitType == SplitTableType.None)
            return null;

        return new DefaultSplitTableService(entityInfo.SplitType);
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
    /// 获取指定时间对应的分表名
    /// </summary>
    public string GetSplitTableName<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(DateTime dateTime, string? asName = null) where T : class
    {
        var entityInfo = EntityInfo.GetEntityInfo<T>().WithTableName(asName);
        var service = GetSplitTableService<T>()
            ?? throw new InvalidOperationException($"实体 {typeof(T).Name} 未配置时间分表");
        return SplitTableHelper.GetTableName(entityInfo, dateTime, service);
    }

    /// <summary>
    /// 获取时间范围内所有分表名
    /// </summary>
    public IReadOnlyList<string> GetSplitTableNames<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(DateTime startTime, DateTime endTime, string? asName = null) where T : class
    {
        var entityInfo = EntityInfo.GetEntityInfo<T>().WithTableName(asName);
        var service = GetSplitTableService<T>()
            ?? throw new InvalidOperationException($"实体 {typeof(T).Name} 未配置时间分表");
        return SplitTableHelper.GetTableNames(entityInfo, startTime, endTime, service);
    }
}
