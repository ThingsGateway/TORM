namespace TGateway.Test.OrmTest;

/// <summary>未选中的大字段可拒绝读取，验证临时表更新不会访问它，自增主键仍可匹配。</summary>
[OrmTable(TableName = "bulk_update_column_probe")]
public sealed class BulkUpdateColumnProbe
{
    /// <summary>更新时必须传输真实自增键，临时表中的键不带自增声明。</summary>
    [OrmColumn(IsPrimaryKey = true, IsIdentity = true)]
    public int Id { get; set; }

    /// <summary>允许使用空值和相同文本作为自定义匹配列。</summary>
    [OrmColumn(IsNullable = NullableState.Nullable, Length = 100)]
    public string? Match { get; set; }

    /// <summary>本轮唯一写入的普通值。</summary>
    [OrmColumn(IsNullable = NullableState.Nullable)]
    public int? Value { get; set; }

    /// <summary>在构造夹具时保存二进制正文。</summary>
    private byte[]? _payload;

    /// <summary>未更新正文时不能调用该 getter，否则批量列裁剪未生效。</summary>
    [OrmColumn(IsNullable = NullableState.Nullable)]
    public byte[]? Payload
    {
        get => RejectPayloadRead ? throw new InvalidOperationException("An unselected payload was read.") : _payload;
        set => _payload = value;
    }

    /// <summary>只观察输入实体，不映射到数据库。</summary>
    [OrmIgnore]
    public bool RejectPayloadRead { get; set; }
}
