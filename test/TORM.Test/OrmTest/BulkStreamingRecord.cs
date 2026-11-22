using System.Text.Json.Serialization;

namespace TGateway.Test.OrmTest;

/// <summary>覆盖原生流式传输的长二进制、转义文本、空值、枚举及 JSON 列。</summary>
public sealed class BulkStreamingRecord
{
    /// <summary>由输入提供主键，用于临时表关联和冲突合并。</summary>
    [OrmColumn(IsPrimaryKey = true)]
    public int Id { get; set; }
    /// <summary>验证分段传输、零长度和数据库空值。</summary>
    [OrmColumn(IsNullable = NullableState.Nullable)]
    public byte[]? Payload { get; set; }
    /// <summary>列名与属性名不同，防止源序号与数据库映射错位。</summary>
    [OrmColumn(ColumnName = "display_text", IsNullable = NullableState.Nullable)]
    public string? Text { get; set; }
    /// <summary>两种枚举存储配置均需使用实际传输类型。</summary>
    [OrmColumn(IsNullable = NullableState.Nullable)]
    public BulkStreamingState? State { get; set; }
    /// <summary>复杂值只按显式 JSON 列转换，不把对象直接传给批量驱动。</summary>
    [OrmColumn(IsJson = true, IsNullable = NullableState.Nullable)]
    public List<string>? Labels { get; set; }
}

/// <summary>同时验证整数枚举和字符串枚举的批量往返。</summary>
[JsonConverter(typeof(JsonStringEnumConverter<BulkStreamingState>))]
public enum BulkStreamingState
{
    /// <summary>原始输入状态。</summary>
    Initial,
    /// <summary>更新与合并后的状态。</summary>
    Changed
}
