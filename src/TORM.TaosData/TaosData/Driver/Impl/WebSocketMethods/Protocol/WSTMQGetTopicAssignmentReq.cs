using System.Text.Json.Serialization;

namespace TDengine.Driver.Impl.WebSocketMethods.Protocol
{
    /// <summary>
    /// TMQ获取主题分配请求类
    /// </summary>
    public class WSTMQGetTopicAssignmentReq
    {
        /// <summary>
        /// 请求ID
        /// </summary>
        [JsonPropertyName("req_id")] public ulong ReqId { get; set; }

        /// <summary>
        /// 主题名称
        /// </summary>
        [JsonPropertyName("topic")] public string Topic { get; set; }
    }
}