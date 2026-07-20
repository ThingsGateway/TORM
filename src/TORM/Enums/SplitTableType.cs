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
