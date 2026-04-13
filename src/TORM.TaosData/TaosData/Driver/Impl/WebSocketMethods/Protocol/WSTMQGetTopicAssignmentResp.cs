using System.Text.Json.Serialization;

namespace TDengine.Driver.Impl.WebSocketMethods.Protocol
{
    /// <summary>
    /// TMQ获取主题分配响应类
    /// </summary>
    public class WSTMQGetTopicAssignmentResp : IWSBaseResp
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
        /// 分配列表
        /// </summary>
        [JsonPropertyName("assignment")] public List<WSTMQAssignment> Assignment { get; set; }
    }

    /// <summary>
    /// TMQ分配信息类
    /// </summary>
    public class WSTMQAssignment
    {
        /// <summary>
        /// VGroup ID
        /// </summary>
        [JsonPropertyName("vgroup_id")] public int VGroupId { get; set; }

        /// <summary>
        /// 当前偏移量
        /// </summary>
        [JsonPropertyName("offset")] public long Offset { get; set; }

        /// <summary>
        /// 起始位置
        /// </summary>
        [JsonPropertyName("begin")] public long Begin { get; set; }

        /// <summary>
        /// 结束位置
        /// </summary>
        [JsonPropertyName("end")] public long End { get; set; }
    }
}