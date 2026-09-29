

namespace TORM;

/// <summary>
/// 分表类型（时间维度）
/// 可与 MaxRowCount 组合使用实现混合分表策略
/// </summary>
public enum SplitTableType
{
    /// <summary>
    /// 不分表
    /// </summary>
    None = 0,

    /// <summary>
    /// 按天分表，后缀格式：_yyyyMMdd
    /// </summary>
    Day,

    /// <summary>
    /// 按周分表，后缀格式：_yyyyMMdd（周一日期）
    /// </summary>
    Week,

    /// <summary>
    /// 按月分表，后缀格式：_yyyyMM
    /// </summary>
    Month,

    /// <summary>
    /// 按季度分表，后缀格式：_yyyyQn
    /// </summary>
    Quarter,

    /// <summary>
    /// 按年分表，后缀格式：_yyyy
    /// </summary>
    Year,

    /// <summary>
    /// 自定义服务分表，需实现 ISplitTableService 接口并注册
    /// </summary>
    Custom,
}
