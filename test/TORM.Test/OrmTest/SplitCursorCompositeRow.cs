namespace TGateway.Test.OrmTest;

/// <summary>相同首键下的不同次键必须在游标续页中完整读回。</summary>
[OrmTable(TableName = "cursor_composite", SplitType = SplitTableType.Month, SplitColumn = nameof(Time))]
public sealed class SplitCursorCompositeRow
{
    /// <summary>复合键的第一段，不能单独作为游标。</summary>
    [OrmColumn(IsPrimaryKey = true)]
    public int Part { get; set; }
    /// <summary>同一首键内仍保持唯一的第二段。</summary>
    [OrmColumn(IsPrimaryKey = true, Length = 32)]
    public string Id { get; set; } = string.Empty;
    /// <summary>不同物理表可重复使用完整主键。</summary>
    [OrmColumn(IsNullable = NullableState.Nullable)]
    public DateTime Time { get; set; }
}
