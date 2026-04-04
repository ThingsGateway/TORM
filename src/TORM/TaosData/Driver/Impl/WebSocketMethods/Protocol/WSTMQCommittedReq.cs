using System.Text.Json.Serialization;

namespace TDengine.Driver.Impl.WebSocketMethods.Protocol
{
    /// <summary>
    /// TMQ已提交请求类
    /// </summary>
    public class WSTMQCommittedReq
    {
        /// <summary>
        /// 请求ID
        /// </summary>
        [JsonPropertyName("req_id")] public ulong ReqId { get; set; }

        /// <summary>
        /// 主题VGroup ID列表
        /// </summary>
        [JsonPropertyName("topic_vgroup_ids")] public List<WSTopicVgroupId> TopicVgroupIds { get; set; }
    }
}