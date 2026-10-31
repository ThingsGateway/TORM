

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

    /// <summary>保留模型中的索引名称，使重复切换物理表时仍生成同一个确定名称。</summary>
    internal string? LogicalName { get; init; }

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
