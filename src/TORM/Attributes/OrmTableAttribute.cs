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
/// 映射数据库表名
/// </summary>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = true)]
public sealed class OrmTableAttribute : Attribute
{
    /// <summary>
    /// 默认构造函数
    /// </summary>
    public OrmTableAttribute()
    {
    }

    /// <summary>
    /// 指定表名构造函数
    /// </summary>
    /// <param name="tableName">表名</param>
    public OrmTableAttribute(string tableName)
    {
        TableName = tableName;
    }

    /// <summary>
    /// 表名
    /// </summary>
    public string? TableName { get; set; }

    /// <summary>
    /// 表描述
    /// </summary>
    public string TableDescription { get; set; }

    /// <summary>
    /// 分表类型，默认不分表
    /// </summary>
    public SplitTableType SplitType { get; set; } = SplitTableType.None;

    /// <summary>
    /// 分表依据列的属性名（需为DateTime类型）
    /// </summary>
    public string? SplitColumn { get; set; }

    /// <summary>
    /// 每个分表的最大记录数，配合 SplitType.RowCount 或混合策略使用
    /// </summary>
    public int MaxRowCount { get; set; }

    /// <summary>
    /// 数据库连接配置标识，用于多库场景路由到指定的 <see cref="ConnectionConfig"/>
    /// </summary>
    public string? ConfigId { get; set; }
}
