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
/// 可空状态
/// </summary>
public enum NullableState
{
    /// <summary>
    /// 未指定，由实体属性的可空性决定
    /// </summary>
    NotSpecified = 0,
    /// <summary>
    /// 可空
    /// </summary>
    Nullable = 1,
    /// <summary>
    /// 不可空
    /// </summary>
    NotNullable = 2
}

/// <summary>
/// 映射数据库列名
/// </summary>
[AttributeUsage(AttributeTargets.Property, AllowMultiple = false, Inherited = true)]
public sealed class OrmColumnAttribute : Attribute
{
    /// <summary>
    /// 列名
    /// </summary>
    public string? ColumnName { get; set; }

    /// <summary>
    /// 是否为主键
    /// </summary>
    public bool IsPrimaryKey { get; set; }

    /// <summary>
    /// 是否自增
    /// </summary>
    public bool IsIdentity { get; set; }

    /// <summary>
    /// 列数据库类型描述，支持逗号分隔的多数据库类型配置，实现无感切换数据库
    /// <para>格式示例：nvarchar(50),varchar(50),TEXT</para>
    /// <para>系统会自动匹配当前数据库支持的类型，如SqlServer匹配nvarchar，MySql匹配varchar，Sqlite匹配TEXT</para>
    /// </summary>
    public string? ColumnDataType { get; set; }

    /// <summary>
    /// 是否可空。未显式设置时返回 NotSpecified，由实体属性的可空性决定
    /// </summary>
    public NullableState IsNullable { get; set; } = NullableState.NotSpecified;

    /// <summary>
    /// 列描述，CodeFirst时会创建数据库表时添加列描述
    /// </summary>
    public string? ColumnDescription { get; set; }

    /// <summary>
    /// 是否为JSON列，为true时自动序列化/反序列化
    /// </summary>
    public bool IsJson { get; set; }

    /// <summary>
    /// 列长度，用于字符串类型
    /// </summary>
    public int Length { get; set; }

    /// <summary>
    /// 是否仅忽略更新操作，为true时Update操作不包含此列
    /// </summary>
    public bool IsOnlyIgnoreUpdate { get; set; }

    /// <summary>
    /// 是否仅忽略插入操作，为true时Insert操作不包含此列
    /// </summary>
    public bool IsOnlyIgnoreInsert { get; set; }

    /// <summary>
    /// 是否忽略此列，为true时任何数据库操作都跳过此列
    /// </summary>
    public bool Ignore { get; set; }
}
