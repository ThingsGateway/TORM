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
/// 分表辅助工具，根据实体元数据和分表服务解析实际表名
/// </summary>
public static class SplitTableHelper
{
    /// <summary>
    /// 根据实体实例获取分表后的表名（仅时间分表）
    /// </summary>
    public static string GetTableName(EntityInfo entityInfo, object entity, ISplitTableService? splitTableService, string? baseTableName = null)
    {
        if (entityInfo.SplitType == SplitTableType.None || splitTableService == null)
            return baseTableName ?? entityInfo.TableName;

        var dateTime = GetSplitColumnValue(entityInfo, entity);
        return splitTableService.GetTableName(baseTableName ?? entityInfo.TableName, dateTime);
    }

    /// <summary>
    /// 根据指定时间获取分表后的表名（仅时间分表）
    /// </summary>
    public static string GetTableName(EntityInfo entityInfo, DateTime dateTime, ISplitTableService? splitTableService, string? baseTableName = null)
    {
        if (entityInfo.SplitType == SplitTableType.None || splitTableService == null)
            return baseTableName ?? entityInfo.TableName;

        return splitTableService.GetTableName(baseTableName ?? entityInfo.TableName, dateTime);
    }

    /// <summary>
    /// 获取时间范围内的所有分表名（仅时间分表）
    /// </summary>
    public static IReadOnlyList<string> GetTableNames(EntityInfo entityInfo, DateTime startTime, DateTime endTime, ISplitTableService? splitTableService, string? baseTableName = null)
    {
        if (entityInfo.SplitType == SplitTableType.None || splitTableService == null)
            return [baseTableName ?? entityInfo.TableName];

        return splitTableService.GetTableNames(baseTableName ?? entityInfo.TableName, startTime, endTime);
    }

    /// <summary>
    /// 从实体实例中获取分表列的DateTime值
    /// </summary>
    public static DateTime GetSplitColumnValue(EntityInfo entityInfo, object entity)
    {
        if (string.IsNullOrEmpty(entityInfo.SplitColumn))
            throw new InvalidOperationException($"Entity {entityInfo.EntityType.Name} configured for table splitting but SplitColumn not specified");

        var col = entityInfo.Columns.FirstOrDefault(c => c.PropertyName == entityInfo.SplitColumn);
        if (col == null)
            throw new InvalidOperationException($"Entity {entityInfo.EntityType.Name} split column not found in {entityInfo.SplitColumn}");

        var value = col.PropertyInfo.GetValueFast(entity);
        if (value is DateTime dateTimeValue)
            return dateTimeValue;

        throw new InvalidOperationException($"Split column {entityInfo.SplitColumn} must be DateTime type");
    }

    /// <summary>
    /// 按分表列值将实体分组到不同的表（仅时间分表）
    /// </summary>
    public static Dictionary<string, List<T>> GroupByTable<T>(EntityInfo entityInfo, IEnumerable<T> entities, ISplitTableService splitTableService, string? baseTableName = null) where T : class
    {
        var groups = new Dictionary<string, List<T>>();
        foreach (var entity in entities)
        {
            var tableName = GetTableName(entityInfo, entity, splitTableService, baseTableName);
            if (!groups.TryGetValue(tableName, out var list))
            {
                list = new List<T>();
                groups[tableName] = list;
            }
            list.Add(entity);
        }
        return groups;
    }

    /// <summary>
    /// 按时间分表列值将实体分组，并返回每组的时间分表名和实体列表
    /// 用于混合策略（时间+记录数）的第一步分组
    /// </summary>
    public static Dictionary<string, (string TimeTableName, List<T> Entities)> GroupByTimeTable<T>(
        EntityInfo entityInfo,
        IEnumerable<T> entities,
        ISplitTableService? splitTableService,
        string? baseTableName = null) where T : class
    {
        var groups = new Dictionary<string, (string TimeTableName, List<T> Entities)>();
        var effectiveBaseTableName = baseTableName ?? entityInfo.TableName;

        foreach (var entity in entities)
        {
            string timeTableName;
            if (entityInfo.SplitType == SplitTableType.None || splitTableService == null)
            {
                timeTableName = effectiveBaseTableName;
            }
            else
            {
                var dateTime = GetSplitColumnValue(entityInfo, entity);
                timeTableName = splitTableService.GetTableName(effectiveBaseTableName, dateTime);
            }

            if (!groups.TryGetValue(timeTableName, out var group))
            {
                group = (timeTableName, new List<T>());
                groups[timeTableName] = group;
            }
            group.Entities.Add(entity);
        }

        return groups;
    }

    /// <summary>
    /// 判断是否需要记录数分表
    /// </summary>
    public static bool NeedRowCountSplit(EntityInfo entityInfo)
    {
        return entityInfo.MaxRowCount > 0;
    }

    /// <summary>
    /// 判断是否需要时间分表
    /// </summary>
    public static bool NeedTimeSplit(EntityInfo entityInfo)
    {
        return entityInfo.SplitType != SplitTableType.None;
    }

    /// <summary>
    /// 判断是否为混合分表策略（时间+记录数）
    /// </summary>
    public static bool IsHybridSplit(EntityInfo entityInfo)
    {
        return entityInfo.SplitType != SplitTableType.None && entityInfo.MaxRowCount > 0;
    }

    /// <summary>
    /// 判断是否启用了任何分表策略（时间分表或记录数分表）
    /// </summary>
    public static bool NeedTableSplit(EntityInfo entityInfo)
    {
        return entityInfo.SplitType != SplitTableType.None || entityInfo.MaxRowCount > 0;
    }
}
