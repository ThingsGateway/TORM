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
