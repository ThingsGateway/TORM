using System.Text.Json.Serialization;

namespace TDengine.Driver.Impl.WebSocketMethods.Protocol
{
    /// <summary>
    /// TMQ轮询请求类
    /// </summary>
    public class WSTMQPollReq
    {
        /// <summary>
        /// 请求ID
        /// </summary>
        [JsonPropertyName("req_id")] public ulong ReqId { get; set; }

        /// <summary>
        /// 阻塞时间
        /// </summary>
        [JsonPropertyName("blocking_time")] public long BlockingTime { get; set; }

        /// <summary>
        /// 消息ID
        /// </summary>
        [JsonPropertyName("message_id")] public ulong MessageId { get; set; }
    }
}