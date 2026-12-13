

namespace TORM;

/// <summary>
/// 数据库索引信息
/// </summary>
public sealed class DbIndexInfo
{
    /// <summary>
    /// 索引名称
    /// </summary>
    public string IndexName { get; set; } = string.Empty;

    /// <summary>
    /// 表名
    /// </summary>
    public string TableName { get; set; } = string.Empty;

    /// <summary>
    /// 是否唯一索引
    /// </summary>
    public bool IsUnique { get; set; }

    /// <summary>索引是否带过滤谓词，部分索引不能替代覆盖全部记录的实体索引。</summary>
    public bool IsPartial { get; set; }

    /// <summary>
    /// 是否主键
    /// </summary>
    public bool IsPrimaryKey { get; set; }

    /// <summary>
    /// 索引包含的列名列表
    /// </summary>
    public List<string> Columns { get; set; } = [];

    /// <summary>
    /// 索引排序方式列表，与Columns一一对应
    /// </summary>
    public List<OrderByType> OrderByTypes { get; set; } = [];
}
