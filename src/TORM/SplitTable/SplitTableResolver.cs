//------------------------------------------------------------------------------

namespace TORM;

/// <summary>
/// 分表名称解析器，统一分表名称解析逻辑，消除各 Provider 中的重复代码
/// </summary>
internal static class SplitTableResolver
{
    /// <summary>
    /// 根据分表上下文解析分表名称列表
    /// </summary>
    public static async Task<IReadOnlyList<string>> GetSplitTableNamesAsync(
        string baseTableName,
        SplitTableContext splitTableContext,
        ISplitTableService? splitTableService,
        IRowCountSplitTableService? rowCountSplitTableService,
        IAdo ado,
        CancellationToken cancellationToken)
    {
        var result = new List<string>();

        if (rowCountSplitTableService != null && splitTableService != null)
        {
            var timeTables = await GetTimeTablesAsync(baseTableName, splitTableContext, splitTableService, ado, cancellationToken).ConfigureAwait(false);
            foreach (var timeTable in timeTables)
            {
                var rowTables = await rowCountSplitTableService.GetTableNamesAsync(timeTable, ado, cancellationToken).ConfigureAwait(false);
                result.AddRange(rowTables);
            }
        }
        else if (rowCountSplitTableService != null)
        {
            var tables = await rowCountSplitTableService.GetTableNamesAsync(baseTableName, ado, cancellationToken).ConfigureAwait(false);
            result.AddRange(tables);
        }
        else if (splitTableService != null && splitTableContext.StartTime.HasValue && splitTableContext.EndTime.HasValue)
        {
            var tables = await GetTimeTablesAsync(baseTableName, splitTableContext, splitTableService, ado, cancellationToken).ConfigureAwait(false);
            result.AddRange(tables);
        }
        else
        {
            result.Add(baseTableName);
        }

        return result;
    }

    /// <summary>
    /// 根据时间范围解析分表名称列表
    /// </summary>
    public static async Task<IReadOnlyList<string>> GetTimeTablesAsync(
        string baseTableName,
        SplitTableContext splitTableContext,
        ISplitTableService splitTableService,
        IAdo ado,
        CancellationToken cancellationToken)
    {
        if (!splitTableContext.StartTime.HasValue || !splitTableContext.EndTime.HasValue)
            return [baseTableName];

        var startTime = splitTableContext.StartTime.Value;
        var endTime = splitTableContext.EndTime.Value;

        if (startTime == DateTime.MinValue)
        {
            return await GetExistingTablesByEndTimeAsync(baseTableName, splitTableService, endTime, ado, cancellationToken).ConfigureAwait(false);
        }

        return splitTableService.GetTableNames(baseTableName, startTime, endTime);
    }

    /// <summary>
    /// 查询数据库中已存在的、时间早于指定时间的分表名称列表
    /// </summary>
    public static async Task<IReadOnlyList<string>> GetExistingTablesByEndTimeAsync(
        string baseTableName,
        ISplitTableService splitTableService,
        DateTime endTime,
        IAdo ado,
        CancellationToken cancellationToken)
    {
        using var dbProvider = DbProviderFactory.Create(ado.ConnectionConfig.DatabaseType);
        var dbMaintenance = dbProvider.CreateDbMaintenance(ado);

        if (dbMaintenance == null)
        {
            return [baseTableName];
        }

        var pattern = $"{baseTableName}_%";
        var allTables = await dbMaintenance.GetTableNamesByPatternAsync(pattern, cancellationToken).ConfigureAwait(false);

        if (allTables.Count == 0)
        {
            return [baseTableName];
        }

        var result = new List<string>();
        foreach (var tableName in allTables)
        {
            if (splitTableService.TryParseTableTime(tableName, baseTableName, out var tableTime) && tableTime.HasValue)
            {
                if (tableTime.Value <= endTime)
                {
                    result.Add(tableName);
                }
            }
            else
            {
                result.Add(tableName);
            }
        }

        return result.Count > 0 ? result : [baseTableName];
    }
}
