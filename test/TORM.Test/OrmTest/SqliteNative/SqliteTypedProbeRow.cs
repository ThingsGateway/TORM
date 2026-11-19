using System.Text.Json.Serialization;

using TORM;

namespace TGateway.Test.OrmTest.SqliteNative;

/// <summary>以实际强类型实体覆盖列解析、可空处理、ORM 转换、JSON 列及驱动绑定的完整组合。</summary>
[OrmTable("native_typed_values")]
public sealed class SqliteTypedProbeRow
{
    /// <summary>用于更新、合并及读回排序的主键。</summary>
    [OrmColumn(IsPrimaryKey = true)]
    public int Id { get; set; }
    /// <summary>布尔列必须先经过 ORM 的整型转换。</summary>
    [OrmColumn(IsNullable = NullableState.Nullable)]
    public bool Boolean { get; set; }
    /// <summary>有符号单字节的最小值。</summary>
    [OrmColumn(IsNullable = NullableState.Nullable)]
    public sbyte Int8 { get; set; }
    /// <summary>无符号单字节的最大值。</summary>
    [OrmColumn(IsNullable = NullableState.Nullable)]
    public byte UInt8 { get; set; }
    /// <summary>有符号短整型。</summary>
    [OrmColumn(IsNullable = NullableState.Nullable)]
    public short Int16 { get; set; }
    /// <summary>无符号短整型。</summary>
    [OrmColumn(IsNullable = NullableState.Nullable)]
    public ushort UInt16 { get; set; }
    /// <summary>有符号普通整型。</summary>
    [OrmColumn(IsNullable = NullableState.Nullable)]
    public int Int32 { get; set; }
    /// <summary>可由 SQLite 有符号整数完整表达的无符号普通整型。</summary>
    [OrmColumn(IsNullable = NullableState.Nullable)]
    public uint UInt32 { get; set; }
    /// <summary>有符号长整型边界。</summary>
    [OrmColumn(IsNullable = NullableState.Nullable)]
    public long Int64 { get; set; }
    /// <summary>使用 SQLite 有符号存储范围内的无符号长整型读回。</summary>
    [OrmColumn(IsNullable = NullableState.Nullable)]
    public ulong UInt64 { get; set; }
    /// <summary>单精度数值列。</summary>
    [OrmColumn(IsNullable = NullableState.Nullable)]
    public float Single { get; set; }
    /// <summary>双精度数值列。</summary>
    [OrmColumn(IsNullable = NullableState.Nullable)]
    public double Double { get; set; }
    /// <summary>十进制仍保留驱动文本绑定和目标 REAL 亲和性。</summary>
    [OrmColumn(IsNullable = NullableState.Nullable)]
    public decimal Decimal { get; set; }
    /// <summary>日期文本须保留七位小数。</summary>
    [OrmColumn(IsNullable = NullableState.Nullable)]
    public DateTime Timestamp { get; set; }
    /// <summary>时区日期仍采用 ORM 已有的往返字符串转换。</summary>
    [OrmColumn(IsNullable = NullableState.Nullable)]
    public DateTimeOffset Offset { get; set; }
    /// <summary>标识符保持 ORM 的字符串形式。</summary>
    [OrmColumn(IsNullable = NullableState.Nullable)]
    public Guid Identifier { get; set; }
    /// <summary>时长保持 ORM 的常量格式。</summary>
    [OrmColumn(IsNullable = NullableState.Nullable)]
    public TimeSpan Duration { get; set; }
    /// <summary>字符串同时覆盖空文本与非 ASCII 内容。</summary>
    [OrmColumn(IsNullable = NullableState.Nullable)]
    public string? Text { get; set; }
    /// <summary>二进制数组不能作为 JSON 列误处理。</summary>
    [OrmColumn(IsNullable = NullableState.Nullable)]
    public byte[]? Binary { get; set; }
    /// <summary>同一实体分别验证枚举存为整数及名称两种当前配置。</summary>
    [OrmColumn(IsNullable = NullableState.Nullable)]
    public SqliteTypedProbeState State { get; set; }
    /// <summary>可空布尔的空值不转换为零。</summary>
    [OrmColumn(IsNullable = NullableState.Nullable)]
    public bool? OptionalBoolean { get; set; }
    /// <summary>可空整数需保持 DBNull 与实际整数的区别。</summary>
    [OrmColumn(IsNullable = NullableState.Nullable)]
    public int? OptionalInteger { get; set; }
    /// <summary>可空十进制的转换与绑定不能按可空外壳误判。</summary>
    [OrmColumn(IsNullable = NullableState.Nullable)]
    public decimal? OptionalDecimal { get; set; }
    /// <summary>可空日期在 CLR 装箱后仍需得到正确文本。</summary>
    [OrmColumn(IsNullable = NullableState.Nullable)]
    public DateTime? OptionalTimestamp { get; set; }
    /// <summary>可空时区日期沿用 ORM 字符串转换。</summary>
    [OrmColumn(IsNullable = NullableState.Nullable)]
    public DateTimeOffset? OptionalOffset { get; set; }
    /// <summary>可空标识符覆盖空值与非空值。</summary>
    [OrmColumn(IsNullable = NullableState.Nullable)]
    public Guid? OptionalIdentifier { get; set; }
    /// <summary>可空时长覆盖空值与非空值。</summary>
    [OrmColumn(IsNullable = NullableState.Nullable)]
    public TimeSpan? OptionalDuration { get; set; }
    /// <summary>可空枚举同时服从实体配置。</summary>
    [OrmColumn(IsNullable = NullableState.Nullable)]
    public SqliteTypedProbeState? OptionalState { get; set; }
    /// <summary>数组经 JSON 列转换后必须保留内容、顺序和空值。</summary>
    [OrmColumn(IsJson = true, IsNullable = NullableState.Nullable)]
    public List<int>? Samples { get; set; }
    /// <summary>复杂对象的 JSON 列必须继续由公共序列化配置处理。</summary>
    [OrmColumn(IsJson = true, IsNullable = NullableState.Nullable)]
    public SqliteTypedPayload? Payload { get; set; }
}

/// <summary>用于比较 JSON 列的嵌套对象、标量与字符串。</summary>
public sealed record SqliteTypedPayload(decimal Value, string Label, SqliteTypedPayload? Child);

/// <summary>可在当前枚举存储配置间切换的实体状态。</summary>
[JsonConverter(typeof(JsonStringEnumConverter<SqliteTypedProbeState>))]
public enum SqliteTypedProbeState
{
    /// <summary>用于两次写入之间的状态变化。</summary>
    Ready = 1,
    /// <summary>用于更新和合并后的状态。</summary>
    Alarm = 2
}
