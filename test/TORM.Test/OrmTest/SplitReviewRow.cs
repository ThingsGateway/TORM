namespace TGateway.Test.OrmTest;

/// <summary>复审可空整数条件键的分表修改，观察普通更新、保存及原生批量入口的实际值。</summary>
[OrmTable(TableName = "review_nullable", MaxRowCount = 2)]
public sealed class SplitReviewRow
{
    /// <summary>完整主键的一部分用于限制自定义条件只命中一条记录。</summary>
    [OrmColumn(IsPrimaryKey = true)]
    public int Id { get; set; }

    /// <summary>派生输入关系中的空整数必须保持原始数据库类型。</summary>
    [OrmColumn(IsNullable = NullableState.Nullable)]
    public int? Key { get; set; }

    /// <summary>实际修改结果用于避免仅验证分类或 SQL 文本。</summary>
    [OrmColumn(IsNullable = NullableState.Nullable, Length = 64)]
    public string? Value { get; set; }
}
