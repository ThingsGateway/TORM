using System.Text.Json.Serialization;

namespace TORM.QuestDb;

/// <summary>
/// QuestDB 原生列类别。
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<QuestDbColumnKind>))]
public enum QuestDbColumnKind
{
    /// <summary>普通字段。</summary>
    Field,
    /// <summary>低基数字符串 Symbol。</summary>
    Symbol,
    /// <summary>designated timestamp。</summary>
    Timestamp
}

/// <summary>
/// QuestDB 原生列名和类别映射。
/// </summary>
[AttributeUsage(AttributeTargets.Property, AllowMultiple = false, Inherited = true)]
public sealed class QuestDbColumnAttribute : Attribute
{
    /// <summary>
    /// 创建 QuestDB 列映射。
    /// </summary>
    public QuestDbColumnAttribute(string? name = null)
    {
        Name = name;
    }

    /// <summary>物理列名；为空时使用属性名。</summary>
    public string? Name { get; }
    /// <summary>忽略该属性，不参与建表、导入列定义和 CSV 写入。</summary>
    public bool Ignore { get; set; }
    /// <summary>原生列类别。</summary>
    public QuestDbColumnKind Kind { get; set; }
    /// <summary>Symbol 是否建立索引。</summary>
    public bool Indexed { get; set; } = true;
    /// <summary>Symbol 是否缓存。</summary>
    public bool Cached { get; set; } = true;
}
