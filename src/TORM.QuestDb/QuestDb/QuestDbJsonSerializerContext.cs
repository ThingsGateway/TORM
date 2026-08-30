//------------------------------------------------------------------------------
//  此代码版权声明为全文件覆盖，如有原作者特别声明，会在下方手动补充
//  此代码版权（除特别声明外的代码）归作者本人Diego所有
//  源代码使用协议遵循本仓库的开源协议及附加协议
//  Gitee源代码仓库：https://gitee.com/diego2098/ThingsGateway
//  Github源代码仓库：https://github.com/kimdiego2098/ThingsGateway
//  使用文档：https://runtime.thingsgateway.cn/
//  QQ群：605534569
//------------------------------------------------------------------------------

using QuestDbDriver;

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
