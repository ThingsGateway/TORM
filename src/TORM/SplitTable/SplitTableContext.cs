

namespace TORM;

/// <summary>
/// 分表操作上下文
/// </summary>
public sealed class SplitTableContext
{
    /// <summary>
    /// 是否启用分表自动路由
    /// </summary>
    public bool EnableSplitTable { get; init; }

    /// <summary>
    /// 是否启用跨分表查询（用于查询/删除/更新场景）
    /// </summary>
    public bool EnableCrossTable { get; init; }

    /// <summary>
    /// 时间分表开始时间（用于跨分表查询）
    /// </summary>
    public DateTime? StartTime { get; init; }

    /// <summary>
    /// 时间分表结束时间（用于跨分表查询）
    /// </summary>
    public DateTime? EndTime { get; init; }

    /// <summary>
    /// 创建禁用分表的上下文
    /// </summary>
    public static SplitTableContext Disabled { get; } = new();

    /// <summary>
    /// 创建启用分表自动路由的上下文（用于插入场景）
    /// </summary>
    public static SplitTableContext Enabled { get; } = new() { EnableSplitTable = true };

    /// <summary>
    /// 创建跨分表查询的上下文（用于查询/删除/更新场景）
    /// </summary>
    public static SplitTableContext CrossTable(DateTime? startTime = null, DateTime? endTime = null) => new()
    {
        EnableSplitTable = true,
        EnableCrossTable = true,
        StartTime = startTime,
        EndTime = endTime
    };
}
