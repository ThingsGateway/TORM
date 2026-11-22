namespace TGateway.Test.OrmTest;

/// <summary>通过可观察的 setter 核对写入取值与 AOP 回写边界。</summary>
[OrmTable(TableName = "write_value_probe")]
public sealed class WriteValueProbe
{
    /// <summary>由调用方指定的主键也用于检查删除回调不会修改源实体。</summary>
    [OrmColumn(IsPrimaryKey = true)]
    public int Id { get; set; }

    /// <summary>保存属性值，避免读取操作本身包含额外转换。</summary>
    private string? _name;

    /// <summary>setter 的次数用于区分普通取值和回调后的实体回写。</summary>
    [OrmColumn(IsNullable = NullableState.Nullable)]
    public string? Name
    {
        get => _name;
        set { _name = value; SetterCalls++; }
    }

    /// <summary>空值回调必须清空可空属性，非同型数值仍由回写转换处理。</summary>
    [OrmColumn(IsNullable = NullableState.Nullable)]
    public int? Age { get; set; }

    /// <summary>仅观察源对象行为，不参与 SQL 或结果物化。</summary>
    [OrmIgnore]
    public int SetterCalls { get; private set; }
}
