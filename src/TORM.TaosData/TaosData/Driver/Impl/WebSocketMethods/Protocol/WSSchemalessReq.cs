using System.Text.Json.Serialization;

namespace TDengine.Driver.Impl.WebSocketMethods.Protocol
{
    /// <summary>
    /// WebSocket无模式插入请求类
    /// </summary>
    public class WSSchemalessReq
    {
        /// <summary>
        /// 请求ID
        /// </summary>
        [JsonPropertyName("req_id")] public ulong ReqId { get; set; }

        /// <summary>
        /// 协议类型
        /// </summary>
        [JsonPropertyName("protocol")] public int Protocol { get; set; }

        /// <summary>
        /// 精度
        /// </summary>
        [JsonPropertyName("precision")] public string Precision { get; set; }

        /// <summary>
        /// TTL
        /// </summary>
        [JsonPropertyName("ttl")] public int TTL { get; set; }

        /// <summary>
        /// 数据
        /// </summary>
        [JsonPropertyName("data")] public string Data { get; set; }
    }
}