using System.Text.Json.Serialization;

namespace TDengine.Driver.Impl.WebSocketMethods.Protocol
{
    /// <summary>
    /// TMQ提交偏移量请求类
    /// </summary>
    public class WSTMQCommitOffsetReq
    {
        /// <summary>
        /// 请求ID
        /// </summary>
        [JsonPropertyName("req_id")] public ulong ReqId { get; set; }

        /// <summary>
        /// 主题名称
        /// </summary>
        [JsonPropertyName("topic")] public string Topic { get; set; }

        /// <summary>
        /// VGroup ID
        /// </summary>
        [JsonPropertyName("vgroup_id")] public int VGroupId { get; set; }

        /// <summary>
        /// 偏移量
        /// </summary>
        [JsonPropertyName("offset")] public long Offset { get; set; }
    }
}