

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
