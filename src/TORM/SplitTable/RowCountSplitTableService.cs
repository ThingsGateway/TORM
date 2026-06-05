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
using TouchSocket.Core;

namespace TORM;

/// <summary>
/// 记录数分表服务实现，支持按记录数自动分表
/// 表名格式：{BaseTableName}_{Index}，如 MyTable_1, MyTable_2
/// 混合策略时：{TimeTableName}_{Index}，如 MyTable_202401_1, MyTable_202401_2
/// </summary>
public sealed class RowCountSplitTableService : IRowCountSplitTableService
{
    private readonly int _maxRowCount;
    private readonly ConcurrentDictionary<string, TableCacheInfo> _tableCache = new();
    private readonly object _lock = new();

    /// <summary>
    /// 构造函数
    /// </summary>
    /// <param name="maxRowCount">每个分表的最大记录数</param>
    public RowCountSplitTableService(int maxRowCount)
    {
        if (maxRowCount <= 0)
            throw new ArgumentOutOfRangeException(nameof(maxRowCount), "MaxRowCount must be greater than 0");
        _maxRowCount = maxRowCount;
    }

    /// <summary>
    /// 每个分表的最大记录数
    /// </summary>
    public int MaxRowCount => _maxRowCount;

    /// <inheritdoc/>
    public async Task<string> GetTableNameAsync(string baseTableName, IAdo ado, CancellationToken cancellationToken = default)
    {
        var cacheKey = baseTableName;

        if (_tableCache.TryGetValue(cacheKey, out var cacheInfo))
        {
            if (cacheInfo.CurrentCount < _maxRowCount)
            {
                return cacheInfo.CurrentTableName;
            }
        }

        return await GetOrCreateTableAsync(baseTableName, ado, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<string>> GetTableNamesAsync(string baseTableName, IAdo ado, CancellationToken cancellationToken = default)
    {
        using var dbProvider = DbProviderFactory.Create(ado.ConnectionConfig.DatabaseType);
        var dbMaintenance = dbProvider.CreateDbMaintenance(ado);

        if (dbMaintenance != null)
        {
            var pattern = $"{baseTableName}_%";
            var tables = await dbMaintenance.GetTableNamesByPatternAsync(pattern, cancellationToken).ConfigureAwait(false);
            return tables.Count > 0 ? tables : [$"{baseTableName}_1"];
        }

        return [$"{baseTableName}_1"];
    }

    /// <summary>
    /// 通知已插入记录
    /// </summary>
    /// <param name="tableName">表名</param>
    /// <param name="count">插入记录数</param>
    public void NotifyInserted(string tableName, int count)
    {
        var baseTableName = ExtractBaseTableName(tableName);
        if (baseTableName == null) return;

        var cacheKey = baseTableName;
        if (_tableCache.TryGetValue(cacheKey, out var cacheInfo))
        {
            if (cacheInfo.CurrentTableName == tableName)
            {
                Interlocked.Add(ref cacheInfo.CurrentCountField, count);
            }
        }
    }

    private async Task<string> GetOrCreateTableAsync(string baseTableName, IAdo ado, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            if (_tableCache.TryGetValue(baseTableName, out var existingCache))
            {
                if (existingCache.CurrentCount < _maxRowCount)
                {
                    return existingCache.CurrentTableName;
                }
            }
        }

        var (maxIndex, maxCount) = await GetTableStatsAsync(baseTableName, ado, cancellationToken).ConfigureAwait(false);

        string targetTableName;
        int targetCount;

        if (maxIndex == 0)
        {
            targetTableName = $"{baseTableName}_1";
            targetCount = 0;
        }
        else if (maxCount >= _maxRowCount)
        {
            var newIndex = maxIndex + 1;
            targetTableName = $"{baseTableName}_{newIndex}";
            targetCount = 0;
        }
        else
        {
            targetTableName = $"{baseTableName}_{maxIndex}";
            targetCount = maxCount;
        }

        var cacheInfo = new TableCacheInfo
        {
            CurrentTableName = targetTableName,
            CurrentCountField = targetCount
        };

        _tableCache[baseTableName] = cacheInfo;

        return targetTableName;
    }

    private static async Task<(int MaxIndex, int MaxCount)> GetTableStatsAsync(string baseTableName, IAdo ado, CancellationToken cancellationToken)
    {
        int maxIndex = 0;
        int maxCount = 0;

        using var dbProvider = DbProviderFactory.Create(ado.ConnectionConfig.DatabaseType);
        var dbMaintenance = dbProvider.CreateDbMaintenance(ado);

        if (dbMaintenance == null)
        {
            return (0, 0);
        }

        try
        {
            var pattern = $"{baseTableName}_%";
            var tables = await dbMaintenance.GetTableNamesByPatternAsync(pattern, cancellationToken).ConfigureAwait(false);

            foreach (var tableName in tables)
            {
                var index = ExtractTableIndex(tableName, baseTableName);
                if (index > maxIndex)
                {
                    maxIndex = index;
                }
            }
        }
        catch
        {
        }

        if (maxIndex > 0)
        {
            var countSql = BuildCountSql($"{baseTableName}_{maxIndex}", dbProvider);
            try
            {
                var result = await ado.ExecuteScalarAsync(countSql, null, cancellationToken).ConfigureAwait(false);
                maxCount = result == null ? 0 : Convert.ToInt32(result);
            }
            catch
            {
                maxCount = 0;
            }
        }

        return (maxIndex, maxCount);
    }

    private static int ExtractTableIndex(string fullTableName, string baseTableName)
    {
        var prefix = $"{baseTableName}_";
        if (!fullTableName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            return 0;

        var indexPart = fullTableName.AsSpan(prefix.Length);
        if (int.TryParse(indexPart, out var index))
            return index;

        return 0;
    }

    private static string? ExtractBaseTableName(string fullTableName)
    {
        var lastUnderscoreIndex = fullTableName.LastIndexOf('_');
        if (lastUnderscoreIndex <= 0)
            return null;

        var indexPart = fullTableName.AsSpan(lastUnderscoreIndex + 1);
        if (int.TryParse(indexPart, out _))
            return fullTableName.Substring(0, lastUnderscoreIndex);

        return null;
    }

    private static string BuildCountSql(string tableName, IDbProvider dbProvider)
    {
        var quotedTableName = dbProvider.QuoteName(tableName);
        return $"SELECT COUNT(*) FROM {quotedTableName}";
    }

    private sealed class TableCacheInfo
    {
        public string CurrentTableName = string.Empty;
        public int CurrentCountField;
        public int CurrentCount => CurrentCountField;
    }
}
