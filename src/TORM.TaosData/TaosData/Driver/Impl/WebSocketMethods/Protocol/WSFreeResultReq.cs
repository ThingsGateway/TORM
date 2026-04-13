using System.Text.Json.Serialization;

namespace TDengine.Driver.Impl.WebSocketMethods.Protocol
{
    /// <summary>
    /// WebSocket释放结果请求类
    /// </summary>
    public class WSFreeResultReq
    {
        /// <summary>
        /// 请求ID
        /// </summary>
        [JsonPropertyName("req_id")] public ulong ReqId { get; set; }

        /// <summary>
        /// 结果ID
        /// </summary>
        [JsonPropertyName("id")] public ulong ResultId { get; set; }
    }
}