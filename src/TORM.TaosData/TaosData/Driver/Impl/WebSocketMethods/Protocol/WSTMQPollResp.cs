using System.Text.Json.Serialization;

namespace TDengine.Driver.Impl.WebSocketMethods.Protocol
{
    /// <summary>
    /// TMQ轮询响应类
    /// </summary>
    public class WSTMQPollResp : IWSBaseResp
    {
        /// <summary>
        /// 响应码
        /// </summary>
        [JsonPropertyName("code")] public int Code { get; set; }

        /// <summary>
        /// 响应消息
        /// </summary>
        [JsonPropertyName("message")] public string Message { get; set; }

        /// <summary>
        /// 操作名称
        /// </summary>
        [JsonPropertyName("action")] public string Action { get; set; }

        /// <summary>
        /// 请求ID
        /// </summary>
        [JsonPropertyName("req_id")] public ulong ReqId { get; set; }

        /// <summary>
        /// 耗时
        /// </summary>
        [JsonPropertyName("timing")] public long Timing { get; set; }

        /// <summary>
        /// 是否有消息
        /// </summary>
        [JsonPropertyName("have_message")] public bool HaveMessage { get; set; }

        /// <summary>
        /// 主题名称
        /// </summary>
        [JsonPropertyName("topic")] public string Topic { get; set; }

        /// <summary>
        /// 数据库名称
        /// </summary>
        [JsonPropertyName("database")] public string Database { get; set; }

        /// <summary>
        /// VGroup ID
        /// </summary>
        [JsonPropertyName("vgroup_id")] public int VgroupId { get; set; }

        /// <summary>
        /// 消息类型
        /// </summary>
        [JsonPropertyName("message_type")] public int MessageType { get; set; }

        /// <summary>
        /// 消息ID
        /// </summary>
        [JsonPropertyName("message_id")] public ulong MessageId { get; set; }

        /// <summary>
        /// 偏移量
        /// </summary>
        [JsonPropertyName("offset")] public long Offset { get; set; }
    }
}
