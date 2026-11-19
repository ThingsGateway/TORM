using System.Text.Json.Serialization;

using TORM;

namespace TGateway.Test.OrmTest.SqliteNative;

/// <summary>无亲和性的测试值列用于比较 SQLite 实际类型和存储字节，避免列转换掩盖绑定差异。</summary>
[OrmTable("native_values")]
public sealed class SqliteNativeProbeRow
{
    /// <summary>固定主键使相同输入可覆盖插入、更新及冲突合并。</summary>
    [OrmColumn(IsPrimaryKey = true)]
    public int Id { get; set; }

    /// <summary>运行时类型直接进入驱动，覆盖普通实体转换之后仍可能出现的所有值。</summary>
    [OrmColumn(IsNullable = NullableState.Nullable)]
    public object? Value { get; set; }
}

/// <summary>验证无符号枚举超出 Int64 时仍保持驱动的位模式。</summary>
[JsonConverter(typeof(JsonStringEnumConverter<SqliteNativeProbeEnum>))]
public enum SqliteNativeProbeEnum : ulong
{
    /// <summary>对应驱动以有符号整数保存的全一位模式。</summary>
    Maximum = ulong.MaxValue
}
