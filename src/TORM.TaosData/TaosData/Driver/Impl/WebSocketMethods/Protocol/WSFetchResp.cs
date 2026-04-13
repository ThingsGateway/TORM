using System.Text.Json.Serialization;

namespace TDengine.Driver.Impl.WebSocketMethods.Protocol
{
    /// <summary>
    /// WebSocket获取数据响应类
    /// </summary>
    public class WSFetchResp : IWSBaseResp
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
        /// 结果ID
        /// </summary>
        [JsonPropertyName("id")] public ulong ResultId { get; set; }

        /// <summary>
        /// 是否完成
        /// </summary>
        [JsonPropertyName("completed")] public bool Completed { get; set; }

        /// <summary>
        /// 长度数组
        /// </summary>
        [JsonPropertyName("lengths")] public int[] Lengths { get; set; }

        /// <summary>
        /// 行数
        /// </summary>
        [JsonPropertyName("rows")] public int Rows { get; set; }
    }
}