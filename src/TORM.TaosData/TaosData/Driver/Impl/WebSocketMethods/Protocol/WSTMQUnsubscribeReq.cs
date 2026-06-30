using System.Text.Json.Serialization;

namespace TDengine.Driver.Impl.WebSocketMethods.Protocol
{
    /// <summary>
    /// TMQ取消订阅请求类
    /// </summary>
    public class WSTMQUnsubscribeReq
    {
        /// <summary>
        /// 请求ID
        /// </summary>
        [JsonPropertyName("req_id")] public ulong ReqId { get; set; }
    }
}