using System.Text.Json.Serialization;

namespace TDengine.Driver.Impl.WebSocketMethods.Protocol
{
    /// <summary>
    /// WebSocket基础响应接口
    /// </summary>
    public interface IWSBaseResp
    {
        /// <summary>
        /// 响应码
        /// </summary>
        [JsonPropertyName("code")] int Code { get; set; }

        /// <summary>
        /// 响应消息
        /// </summary>
        [JsonPropertyName("message")] string Message { get; set; }

        /// <summary>
        /// 操作名称
        /// </summary>
        [JsonPropertyName("action")] string Action { get; set; }

        /// <summary>
        /// 请求ID
        /// </summary>
        [JsonPropertyName("req_id")] ulong ReqId { get; set; }

        /// <summary>
        /// 耗时
        /// </summary>
        [JsonPropertyName("timing")] long Timing { get; set; }
    }

    /// <summary>
    /// WebSocket基础响应类
    /// </summary>
    public class WSBaseResp : IWSBaseResp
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
    }
}