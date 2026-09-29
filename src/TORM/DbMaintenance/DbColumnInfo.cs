

namespace TORM;

/// <summary>
/// 数据库列信息
/// </summary>
public sealed class DbColumnInfo
{
    /// <summary>
    /// 列名
    /// </summary>
    public string ColumnName { get; set; } = string.Empty;

    /// <summary>
    /// 数据库类型名称
    /// </summary>
    public string DbTypeName { get; set; } = string.Empty;

    /// <summary>
    /// 实体属性的 CLR 类型；同一数据库类型名（如 SQLite 的 TEXT）可能对应多种 CLR 语义，生成列默认值时用于区分。
    /// </summary>
    public Type? ClrType { get; set; }

    /// <summary>
    /// 是否可空
    /// </summary>
    public bool IsNullable { get; set; }

    /// <summary>
    /// 是否主键
    /// </summary>
    public bool IsPrimaryKey { get; set; }

    /// <summary>
    /// 是否自增
    /// </summary>
    public bool IsIdentity { get; set; }

    /// <summary>
    /// 长度
    /// </summary>
    public int? Length { get; set; }

    /// <summary>
    /// 小数位数
    /// </summary>
    public int? DecimalDigits { get; set; }
}
