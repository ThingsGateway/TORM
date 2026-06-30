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
        else if (splitTableService != null)
        {
            // 当 StartTime 未指定时，默认查询数据库中所有已存在的分表
            var startTime = splitTableContext.StartTime ?? DateTime.MinValue;
            var endTime = splitTableContext.EndTime ?? DateTime.MaxValue;

            if (startTime == DateTime.MinValue)
            {
                var tables = await GetExistingTablesByEndTimeAsync(baseTableName, splitTableService, endTime, ado, cancellationToken).ConfigureAwait(false);
                result.AddRange(tables);
            }
            else
            {
                var tables = splitTableService.GetTableNames(baseTableName, startTime, endTime);
                result.AddRange(tables);
            }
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
            return [];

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
            return [];
        }

        var pattern = $"{baseTableName}_%";
        var allTables = await dbMaintenance.GetTableNamesByPatternAsync(pattern, cancellationToken).ConfigureAwait(false);

        if (allTables.Count == 0)
        {
            return [];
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

        // 按表名倒序排列（表名包含时间后缀，倒序即最新在前），
        // 使分页查询优先从最新的分表取数据，避免 UNION ALL 所有历史分表
        result.Sort((a, b) => string.CompareOrdinal(b, a));

        return result;
    }
}
