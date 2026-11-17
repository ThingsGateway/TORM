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
        AdoProvider ado,
        CancellationToken cancellationToken,
        bool ascendingRowTables = false)
    {
        if (splitTableContext.StartTime > splitTableContext.EndTime)
            return [];
        var result = new List<string>();

        if (rowCountSplitTableService != null && splitTableService != null)
        {
            var endTime = splitTableContext.EndTime ?? DateTime.MaxValue;
            if (rowCountSplitTableService.UsesNumericTableSuffix)
            {
                return await GetExistingHybridRowTablesAsync(
                    baseTableName,
                    splitTableService,
                    splitTableContext.StartTime,
                    endTime,
                    ado,
                    cancellationToken, ascendingRowTables).ConfigureAwait(false);
            }

            var timeTables = !splitTableContext.StartTime.HasValue || splitTableContext.StartTime.Value == DateTime.MinValue
                ? await GetTimeTablesAsync(baseTableName, splitTableContext, splitTableService, ado, cancellationToken).ConfigureAwait(false)
                : splitTableService.GetTableNames(baseTableName, splitTableContext.StartTime.Value, endTime);
            foreach (var timeTable in timeTables)
            {
                var rowTables = await GetRowCountTablesForReadAsync(timeTable, rowCountSplitTableService, ado, cancellationToken, ascendingRowTables).ConfigureAwait(false);
                result.AddRange(rowTables);
            }
        }
        else if (rowCountSplitTableService != null)
        {
            return await GetRowCountTablesForReadAsync(baseTableName, rowCountSplitTableService, ado, cancellationToken, ascendingRowTables).ConfigureAwait(false);
        }
        else if (splitTableService != null)
        {
            return await GetTimeTablesAsync(baseTableName, splitTableContext, splitTableService, ado, cancellationToken).ConfigureAwait(false);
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
        AdoProvider ado,
        CancellationToken cancellationToken,
        bool ascendingRowTables)
    {
        if (rowCountSplitTableService.UsesNumericTableSuffix)
        {
            return await GetExistingRowTablesAsync(baseTableName, ado, cancellationToken, ascendingRowTables).ConfigureAwait(false);
        }

        return await rowCountSplitTableService.GetTableNamesAsync(baseTableName, ado, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>严格校验逻辑表前缀和数字后缀；候选已完整且有序时借用只读结果，不重复复制和排序目录。</summary>
    internal static async Task<IReadOnlyList<string>> GetExistingRowTablesAsync(
        string baseTableName,
        AdoProvider ado,
        CancellationToken cancellationToken,
        bool ascending = false)
    {
        var tables = await GetExistingTablesByPatternAsync(baseTableName, ado, cancellationToken).ConfigureAwait(false);
        if (tables.Count == 0)
        {
            return [];
        }

        var completeAndOrdered = true;
        for (var index = 0; index < tables.Count; index++)
        {
            var table = tables[index];
            if (table.LastIndexOf('_') != baseTableName.Length ||
                !int.TryParse(table.AsSpan(baseTableName.Length + 1), System.Globalization.NumberStyles.None,
                    System.Globalization.CultureInfo.InvariantCulture, out var number) || number < 0 ||
                index > 0 && (ascending
                    ? string.CompareOrdinal(tables[index - 1], table) > 0
                    : string.CompareOrdinal(tables[index - 1], table) < 0))
            {
                completeAndOrdered = false;
                break;
            }
        }
        if (completeAndOrdered)
            return tables;
        var result = new List<string>(tables.Count);
        for (var index = 0; index < tables.Count; index++)
        {
            var table = tables[index];
            if (table.LastIndexOf('_') == baseTableName.Length &&
                int.TryParse(table.AsSpan(baseTableName.Length + 1), System.Globalization.NumberStyles.None,
                    System.Globalization.CultureInfo.InvariantCulture, out var number) && number >= 0)
                result.Add(table);
        }

        if (ascending)
            result.Sort(StringComparer.Ordinal);
        else
            result.Sort((a, b) => string.CompareOrdinal(b, a));
        return result;
    }

    private static async Task<IReadOnlyList<string>> GetExistingHybridRowTablesAsync(
        string baseTableName,
        ISplitTableService splitTableService,
        DateTime? startTime,
        DateTime endTime,
        AdoProvider ado,
        CancellationToken cancellationToken,
        bool ascending)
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

        if (ascending)
            result.Sort(StringComparer.Ordinal);
        else
            result.Sort((a, b) => string.CompareOrdinal(b, a));
        return result;
    }

    /// <summary>以时间桶起点比较范围，包含开始时间所在的整个分表。</summary>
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

    /// <summary>只查询物理目录；数据库错误和取消必须由调用方观察。</summary>
    private static async Task<IReadOnlyList<string>> GetExistingTablesByPatternAsync(
        string baseTableName,
        AdoProvider ado,
        CancellationToken cancellationToken)
    {
        using var dbProvider = DbProviderFactory.Create(ado.ConnectionConfig.DatabaseType);
        var dbMaintenance = dbProvider.CreateDbMaintenance(ado);

        if (dbMaintenance == null)
        {
            return [];
        }

        var tables = await SplitTableRuntime.Get(ado).GetTablesAsync(ado, dbMaintenance, baseTableName + "_%", cancellationToken).ConfigureAwait(false);
        var prefix = baseTableName + "_";
        var allMatch = true;
        for (var index = 0; index < tables.Count; index++)
            if (!tables[index].StartsWith(prefix, dbProvider.SplitTableNameComparison))
            {
                allMatch = false;
                break;
            }
        if (allMatch)
            return tables;
        return tables.Where(table => table.StartsWith(prefix, dbProvider.SplitTableNameComparison)).ToArray();
    }

    /// <summary>仅接受非负十进制桶编号，不把任意数字形式作为分表。</summary>
    private static bool TryExtractRowCountBaseTableName(string tableName, out string baseTableName)
    {
        baseTableName = string.Empty;
        var lastUnderscoreIndex = tableName.LastIndexOf('_');
        if (lastUnderscoreIndex <= 0)
        {
            return false;
        }

        var indexPart = tableName.AsSpan(lastUnderscoreIndex + 1);
        if (!int.TryParse(indexPart, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var index) || index < 0)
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
        AdoProvider ado,
        CancellationToken cancellationToken)
    {
        var endTime = splitTableContext.EndTime ?? DateTime.MaxValue;
        if (splitTableContext.StartTime > endTime)
            return [];
        var tables = await GetExistingTablesByPatternAsync(baseTableName, ado, cancellationToken).ConfigureAwait(false);
        var result = new List<string>();
        foreach (var table in tables)
        {
            if (splitTableService.TryParseTableTime(table, baseTableName, out var time) && time.HasValue &&
                IsTableTimeInRange(baseTableName, splitTableService, time.Value, splitTableContext.StartTime, endTime))
                result.Add(table);
        }
        result.Sort((a, b) => string.CompareOrdinal(b, a));
        return result;
    }

    /// <summary>
    /// 查询数据库中已存在的、时间早于指定时间的分表名称列表
    /// </summary>
    public static async Task<IReadOnlyList<string>> GetExistingTablesByEndTimeAsync(
        string baseTableName,
        ISplitTableService splitTableService,
        DateTime endTime,
        AdoProvider ado,
        CancellationToken cancellationToken)
    {
        var allTables = await GetExistingTablesByPatternAsync(baseTableName, ado, cancellationToken).ConfigureAwait(false);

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
