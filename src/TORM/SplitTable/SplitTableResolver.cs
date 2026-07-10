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
            var endTime = splitTableContext.EndTime ?? DateTime.MaxValue;
            if (rowCountSplitTableService is RowCountSplitTableService)
            {
                return await GetExistingHybridRowTablesAsync(
                    baseTableName,
                    splitTableService,
                    splitTableContext.StartTime,
                    endTime,
                    ado,
                    cancellationToken).ConfigureAwait(false);
            }

            var timeTables = !splitTableContext.StartTime.HasValue || splitTableContext.StartTime.Value == DateTime.MinValue
                ? await GetTimeTablesAsync(baseTableName, splitTableContext, splitTableService, ado, cancellationToken).ConfigureAwait(false)
                : splitTableService.GetTableNames(baseTableName, splitTableContext.StartTime.Value, endTime);
            foreach (var timeTable in timeTables)
            {
                var rowTables = await GetRowCountTablesForReadAsync(timeTable, rowCountSplitTableService, ado, cancellationToken).ConfigureAwait(false);
                result.AddRange(rowTables);
            }
        }
        else if (rowCountSplitTableService != null)
        {
            var tables = await GetRowCountTablesForReadAsync(baseTableName, rowCountSplitTableService, ado, cancellationToken).ConfigureAwait(false);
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
                var existingTables = await FilterExistingTablesAsync(baseTableName, tables, ado, cancellationToken).ConfigureAwait(false);
                result.AddRange(existingTables);
            }
        }
        else
        {
            result.Add(baseTableName);
        }

        return result;
    }

    private static async Task<IReadOnlyList<string>> GetRowCountTablesForReadAsync(
        string baseTableName,
        IRowCountSplitTableService rowCountSplitTableService,
        IAdo ado,
        CancellationToken cancellationToken)
    {
        if (rowCountSplitTableService is RowCountSplitTableService)
        {
            return await GetExistingRowTablesAsync(baseTableName, ado, cancellationToken).ConfigureAwait(false);
        }

        return await rowCountSplitTableService.GetTableNamesAsync(baseTableName, ado, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<IReadOnlyList<string>> GetExistingRowTablesAsync(
        string baseTableName,
        IAdo ado,
        CancellationToken cancellationToken)
    {
        var tables = await GetExistingTablesByPatternAsync(baseTableName, ado, cancellationToken).ConfigureAwait(false);
        if (tables.Count == 0)
        {
            return [];
        }

        var result = tables
            .Where(tableName => TryExtractRowCountBaseTableName(tableName, out var rowBaseTableName) &&
                string.Equals(rowBaseTableName, baseTableName, StringComparison.OrdinalIgnoreCase))
            .ToList();

        result.Sort((a, b) => string.CompareOrdinal(b, a));
        return result;
    }

    private static async Task<IReadOnlyList<string>> GetExistingHybridRowTablesAsync(
        string baseTableName,
        ISplitTableService splitTableService,
        DateTime? startTime,
        DateTime endTime,
        IAdo ado,
        CancellationToken cancellationToken)
    {
        var tables = await GetExistingTablesByPatternAsync(baseTableName, ado, cancellationToken).ConfigureAwait(false);
        if (tables.Count == 0)
        {
            return [];
        }

        var result = new List<string>();
        foreach (var tableName in tables)
        {
            if (!TryExtractRowCountBaseTableName(tableName, out var timeTableName))
            {
                continue;
            }

            if (splitTableService.TryParseTableTime(timeTableName, baseTableName, out var tableTime) && tableTime.HasValue)
            {
                if (IsTableTimeInRange(baseTableName, splitTableService, tableTime.Value, startTime, endTime))
                {
                    result.Add(tableName);
                }
            }
        }

        result.Sort((a, b) => string.CompareOrdinal(b, a));
        return result;
    }

    private static bool IsTableTimeInRange(
        string baseTableName,
        ISplitTableService splitTableService,
        DateTime tableTime,
        DateTime? startTime,
        DateTime endTime)
    {
        if (tableTime > endTime)
        {
            return false;
        }

        if (!startTime.HasValue || startTime.Value == DateTime.MinValue)
        {
            return true;
        }

        var startBoundary = startTime.Value;
        var startTableName = splitTableService.GetTableName(baseTableName, startTime.Value);
        if (splitTableService.TryParseTableTime(startTableName, baseTableName, out var startTableTime) && startTableTime.HasValue)
        {
            startBoundary = startTableTime.Value;
        }

        return tableTime >= startBoundary;
    }

    private static async Task<IReadOnlyList<string>> FilterExistingTablesAsync(
        string baseTableName,
        IReadOnlyList<string> tableNames,
        IAdo ado,
        CancellationToken cancellationToken)
    {
        if (tableNames.Count == 0)
        {
            return tableNames;
        }

        var existingTables = await GetExistingTablesByPatternAsync(baseTableName, ado, cancellationToken).ConfigureAwait(false);
        if (existingTables.Count == 0)
        {
            return [];
        }

        var existingTableSet = new HashSet<string>(existingTables, StringComparer.OrdinalIgnoreCase);
        return tableNames.Where(existingTableSet.Contains).ToArray();
    }

    private static async Task<IReadOnlyList<string>> GetExistingTablesByPatternAsync(
        string baseTableName,
        IAdo ado,
        CancellationToken cancellationToken)
    {
        using var dbProvider = DbProviderFactory.Create(ado.ConnectionConfig.DatabaseType);
        var dbMaintenance = dbProvider.CreateDbMaintenance(ado);

        if (dbMaintenance == null)
        {
            return [];
        }

        return await dbMaintenance.GetTableNamesByPatternAsync($"{baseTableName}_%", cancellationToken).ConfigureAwait(false);
    }

    private static bool TryExtractRowCountBaseTableName(string tableName, out string baseTableName)
    {
        baseTableName = string.Empty;
        var lastUnderscoreIndex = tableName.LastIndexOf('_');
        if (lastUnderscoreIndex <= 0)
        {
            return false;
        }

        var indexPart = tableName.AsSpan(lastUnderscoreIndex + 1);
        if (!int.TryParse(indexPart, out _))
        {
            return false;
        }

        baseTableName = tableName.Substring(0, lastUnderscoreIndex);
        return true;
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
        var endTime = splitTableContext.EndTime ?? DateTime.MaxValue;

        if (!splitTableContext.StartTime.HasValue)
        {
            return await GetExistingTablesByEndTimeAsync(baseTableName, splitTableService, endTime, ado, cancellationToken).ConfigureAwait(false);
        }

        var startTime = splitTableContext.StartTime.Value;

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
        }

        // 按表名倒序排列（表名包含时间后缀，倒序即最新在前），
        // 使分页查询优先从最新的分表取数据，避免 UNION ALL 所有历史分表
        result.Sort((a, b) => string.CompareOrdinal(b, a));

        return result;
    }
}
