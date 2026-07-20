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
/// 实体索引元数据信息
/// </summary>
public sealed class EntityIndexInfo
{
    /// <summary>
    /// 索引名称
    /// </summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>
    /// 索引包含的列名列表
    /// </summary>
    public IReadOnlyList<string> Columns { get; init; } = [];

    /// <summary>
    /// 是否为唯一索引
    /// </summary>
    public bool IsUnique { get; init; }

    /// <summary>
    /// 索引排序方式列表，与Columns一一对应
    /// </summary>
    public IReadOnlyList<OrderByType> OrderByTypes { get; init; } = [];
}
