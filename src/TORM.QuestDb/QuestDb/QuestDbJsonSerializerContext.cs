

using System.Text.Json.Serialization;

namespace QuestDbDriver;

/// <summary>
/// QuestDB JSON序列化上下文，提供 QuestDB REST API 相关类型的 AOT 兼容序列化支持
/// </summary>
[JsonSerializable(typeof(QueryResponse))]
[JsonSerializable(typeof(QueryResponse[]))]
[JsonSerializable(typeof(ColumnInfo))]
[JsonSerializable(typeof(ColumnInfo[]))]
[JsonSerializable(typeof(ImpResponse))]
[JsonSerializable(typeof(ImpResponse[]))]
[JsonSerializable(typeof(List<ImpResponse>))]
[JsonSerializable(typeof(SchemaItem))]
[JsonSerializable(typeof(SchemaItem[]))]
[JsonSerializable(typeof(List<SchemaItem>))]
public partial class QuestDbJsonSerializerContext : JsonSerializerContext
{
}
