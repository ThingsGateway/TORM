using System.Text.Json.Serialization;

namespace TDengine.Driver.Impl.WebSocketMethods.Protocol
{
    /// <summary>
    /// WebSocket查询请求类
    /// </summary>
    public class WSQueryReq
    {
        /// <summary>
        /// 请求ID
        /// </summary>
        [JsonPropertyName("req_id")] public ulong ReqId { get; set; }

        /// <summary>
        /// SQL语句
        /// </summary>
        [JsonPropertyName("sql")] public string Sql { get; set; }
    }
}