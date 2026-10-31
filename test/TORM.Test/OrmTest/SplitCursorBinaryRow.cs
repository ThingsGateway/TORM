namespace TGateway.Test.OrmTest;

/// <summary>验证空字节数组及不同二进制键在 SQLite 游标中的类型保真和续页顺序。</summary>
[OrmTable(TableName = "cursor_binary", SplitType = SplitTableType.Month, SplitColumn = nameof(Time))]
public sealed class SplitCursorBinaryRow
{
    /// <summary>空数组也是有效主键，不能变成空字符串或数据库空值。</summary>
    [OrmColumn(IsPrimaryKey = true)]
    public byte[] Id { get; set; } = [];
    /// <summary>跨月后相同二进制键也必须保留。</summary>
    [OrmColumn(IsNullable = NullableState.Nullable)]
    public DateTime Time { get; set; }
}
