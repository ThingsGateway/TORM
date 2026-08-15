//------------------------------------------------------------------------------
//  此代码版权声明为全文件覆盖，如有原作者特别声明，会在下方手动补充
//  此代码版权（除特别声明外的代码）归作者本人Diego所有
//  源代码使用协议遵循本仓库的开源协议及附加协议
//  Gitee源代码仓库：https://gitee.com/diego2098/ThingsGateway
//  Github源代码仓库：https://github.com/kimdiego2098/ThingsGateway
//  使用文档：https://runtime.thingsgateway.cn/
//  QQ群：605534569
//------------------------------------------------------------------------------

using System.Text.Json.Serialization;

using TDengine.Driver.Impl.WebSocketMethods.Protocol;

namespace TDengine.Driver;

/// <summary>
/// TaosData/TDengine WebSocket 协议 JSON 序列化上下文，提供 AOT 兼容的序列化支持
/// </summary>
[JsonSerializable(typeof(WSBaseResp))]
[JsonSerializable(typeof(WSConnReq))]
[JsonSerializable(typeof(WSConnResp))]
[JsonSerializable(typeof(WSFetchBlockReq))]
[JsonSerializable(typeof(WSFetchReq))]
[JsonSerializable(typeof(WSFetchResp))]
[JsonSerializable(typeof(WSFreeResultReq))]
[JsonSerializable(typeof(WSQueryReq))]
[JsonSerializable(typeof(WSQueryResp))]
[JsonSerializable(typeof(WSSchemalessReq))]
[JsonSerializable(typeof(WSSchemalessResp))]
[JsonSerializable(typeof(WSVersionReq))]
[JsonSerializable(typeof(WSVersionResp))]
[JsonSerializable(typeof(WSTMQCommitOffsetReq))]
[JsonSerializable(typeof(WSTMQCommitOffsetResp))]
[JsonSerializable(typeof(WSTMQCommitReq))]
[JsonSerializable(typeof(WSTMQCommitResp))]
[JsonSerializable(typeof(WSTMQCommittedReq))]
[JsonSerializable(typeof(WSTMQCommittedResp))]
[JsonSerializable(typeof(WSTMQFetchBlockReq))]
[JsonSerializable(typeof(WSTMQFetchReq))]
[JsonSerializable(typeof(WSTMQFetchResp))]
[JsonSerializable(typeof(WSTMQGetTopicAssignmentReq))]
[JsonSerializable(typeof(WSTMQGetTopicAssignmentResp))]
[JsonSerializable(typeof(WSTMQAssignment))]
[JsonSerializable(typeof(WSTMQListTopicsReq))]
[JsonSerializable(typeof(WSTMQListTopicsResp))]
[JsonSerializable(typeof(WSTMQOffsetSeekReq))]
[JsonSerializable(typeof(WSTMQOffsetSeekResp))]
[JsonSerializable(typeof(WSTMQPollReq))]
[JsonSerializable(typeof(WSTMQPollResp))]
[JsonSerializable(typeof(WSTMQPositionReq))]
[JsonSerializable(typeof(WSTMQPositionResp))]
[JsonSerializable(typeof(WSTMQSubscribeReq))]
[JsonSerializable(typeof(WSTMQSubscribeResp))]
[JsonSerializable(typeof(WSTMQUnsubscribeReq))]
[JsonSerializable(typeof(WSTMQUnsubscribeResp))]
[JsonSerializable(typeof(WSTopicVgroupId))]
public partial class TaosDataJsonSerializerContext : JsonSerializerContext
{
}
