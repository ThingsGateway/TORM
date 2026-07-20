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
/// 默认分表服务实现，根据 <see cref="SplitTableType"/> 生成表名后缀
/// </summary>
public sealed class DefaultSplitTableService : ISplitTableService
{
    private readonly SplitTableType _splitType;

    /// <summary>
    /// 构造函数
    /// </summary>
    /// <param name="splitType">分表类型</param>
    public DefaultSplitTableService(SplitTableType splitType)
    {
        _splitType = splitType;
    }
    /// <inheritdoc/>
    public bool Enable => _splitType != SplitTableType.None;
    /// <inheritdoc/>
    public string GetTableName(string baseTableName, DateTime dateTime)
    {
        var suffix = GetSuffix(dateTime);
        return $"{baseTableName}{suffix}";
    }

    /// <inheritdoc/>
    public IReadOnlyList<string> GetTableNames(string baseTableName, DateTime startTime, DateTime endTime)
    {
        var tables = new List<string>();
        var current = GetPeriodStart(startTime);
        var end = endTime;

        const int maxIterations = 10000;
        int iterations = 0;
        while (current <= end)
        {
            tables.Add(GetTableName(baseTableName, current));
            current = GetNextPeriodStart(current);
            if (++iterations >= maxIterations)
                break;
        }

        return tables;
    }

    /// <inheritdoc/>
    public bool TryParseTableTime(string tableName, string baseTableName, out DateTime? time)
    {
        time = null;

        var prefix = $"{baseTableName}_";
        if (!tableName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            return false;

        var suffix = tableName.AsSpan(prefix.Length);
        if (suffix.IsEmpty)
            return false;

        try
        {
            time = _splitType switch
            {
                SplitTableType.Day => ParseDaySuffix(suffix),
                SplitTableType.Week => ParseWeekSuffix(suffix),
                SplitTableType.Month => ParseMonthSuffix(suffix),
                SplitTableType.Quarter => ParseQuarterSuffix(suffix),
                SplitTableType.Year => ParseYearSuffix(suffix),
                _ => null
            };
            return time.HasValue;
        }
        catch
        {
            return false;
        }
    }

    private static DateTime? ParseDaySuffix(ReadOnlySpan<char> suffix)
    {
        if (suffix.Length != 8 || !int.TryParse(suffix, out var dateNum))
            return null;

        var year = dateNum / 10000;
        var month = (dateNum % 10000) / 100;
        var day = dateNum % 100;

        return new DateTime(year, month, day);
    }

    private static DateTime? ParseWeekSuffix(ReadOnlySpan<char> suffix)
    {
        return ParseDaySuffix(suffix);
    }

    private static DateTime? ParseMonthSuffix(ReadOnlySpan<char> suffix)
    {
        if (suffix.Length != 6 || !int.TryParse(suffix, out var dateNum))
            return null;

        var year = dateNum / 100;
        var month = dateNum % 100;

        return new DateTime(year, month, 1);
    }

    private static DateTime? ParseQuarterSuffix(ReadOnlySpan<char> suffix)
    {
        if (suffix.Length != 6)
            return null;

        if (suffix[4] != 'Q')
            return null;

        var yearSpan = suffix.Slice(0, 4);
        if (!int.TryParse(yearSpan, out var year))
            return null;

        var quarter = suffix[5] - '0';
        if (quarter < 1 || quarter > 4)
            return null;

        return new DateTime(year, (quarter - 1) * 3 + 1, 1);
    }

    private static DateTime? ParseYearSuffix(ReadOnlySpan<char> suffix)
    {
        if (!int.TryParse(suffix, out var year))
            return null;

        return new DateTime(year, 1, 1);
    }

    private string GetSuffix(DateTime dateTime)
    {
        return _splitType switch
        {
            SplitTableType.Day => $"_{dateTime:yyyyMMdd}",
            SplitTableType.Week => $"_{GetWeekMonday(dateTime):yyyyMMdd}",
            SplitTableType.Month => $"_{dateTime:yyyyMM}",
            SplitTableType.Quarter => $"_{dateTime.Year}Q{GetQuarter(dateTime)}",
            SplitTableType.Year => $"_{dateTime.Year}",
            _ => string.Empty,
        };
    }

    private DateTime GetPeriodStart(DateTime dateTime)
    {
        return _splitType switch
        {
            SplitTableType.Day => dateTime.Date,
            SplitTableType.Week => GetWeekMonday(dateTime),
            SplitTableType.Month => new DateTime(dateTime.Year, dateTime.Month, 1),
            SplitTableType.Quarter => new DateTime(dateTime.Year, (GetQuarter(dateTime) - 1) * 3 + 1, 1),
            SplitTableType.Year => new DateTime(dateTime.Year, 1, 1),
            _ => dateTime,
        };
    }

    private DateTime GetNextPeriodStart(DateTime periodStart)
    {
        return _splitType switch
        {
            SplitTableType.Day => periodStart.AddDays(1),
            SplitTableType.Week => periodStart.AddDays(7),
            SplitTableType.Month => periodStart.AddMonths(1),
            SplitTableType.Quarter => periodStart.AddMonths(3),
            SplitTableType.Year => periodStart.AddYears(1),
            _ => periodStart.AddDays(1),
        };
    }

    private static DateTime GetWeekMonday(DateTime dateTime)
    {
        var diff = (7 + (dateTime.DayOfWeek - DayOfWeek.Monday)) % 7;
        return dateTime.Date.AddDays(-diff);
    }

    private static int GetQuarter(DateTime dateTime) => (dateTime.Month - 1) / 3 + 1;
}
