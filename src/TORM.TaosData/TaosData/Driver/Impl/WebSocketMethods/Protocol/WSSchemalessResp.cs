using System.Text.Json.Serialization;

namespace TDengine.Driver.Impl.WebSocketMethods.Protocol
{
    /// <summary>
    /// WebSocket无模式插入响应类
    /// </summary>
    public class WSSchemalessResp : IWSBaseResp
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
        /// 请求ID
        /// </summary>
        [JsonPropertyName("req_id")] public ulong ReqId { get; set; }

        /// <summary>
        /// 操作名称
        /// </summary>
        [JsonPropertyName("action")] public string Action { get; set; }

        /// <summary>
        /// 耗时
        /// </summary>
        [JsonPropertyName("timing")] public long Timing { get; set; }
    }
}