

using System.Reflection;

namespace TORM;

/// <summary>
/// 实体列元数据信息
/// </summary>
public sealed class EntityColumnInfo
{
    /// <summary>
    /// 属性信息
    /// </summary>
    public PropertyInfo PropertyInfo { get; init; } = null!;

    /// <summary>
    /// 属性名称
    /// </summary>
    public string PropertyName { get; init; } = string.Empty;

    /// <summary>
    /// 数据库列名
    /// </summary>
    public string ColumnName { get; init; } = string.Empty;

    /// <summary>
    /// 是否为主键
    /// </summary>
    public bool IsPrimaryKey { get; init; }

    /// <summary>
    /// 是否自增
    /// </summary>
    public bool IsIdentity { get; init; }

    /// <summary>
    /// 是否可空
    /// </summary>
    public bool IsNullable { get; init; }

    /// <summary>
    /// CLR类型
    /// </summary>
    [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)]
    public Type PropertyType { get; init; }

    /// <summary>
    /// 显式指定的数据库列类型，如 "nvarchar(50)"
    /// </summary>
    public string? ColumnDataType { get; init; }

    /// <summary>
    /// 列描述
    /// </summary>
    public string? ColumnDescription { get; init; }

    /// <summary>
    /// 是否为JSON列
    /// </summary>
    public bool IsJson { get; init; }

    /// <summary>
    /// 列长度，用于字符串类型
    /// </summary>
    public int Length { get; init; }

    /// <summary>
    /// 是否仅忽略更新操作，为true时Update操作不包含此列
    /// </summary>
    public bool IsOnlyIgnoreUpdate { get; init; }

    /// <summary>
    /// 是否仅忽略插入操作，为true时Insert操作不包含此列
    /// </summary>
    public bool IsOnlyIgnoreInsert { get; init; }

    /// <summary>
    /// 是否忽略此列，为true时任何数据库操作都跳过此列
    /// </summary>
    public bool Ignore { get; init; }

}
