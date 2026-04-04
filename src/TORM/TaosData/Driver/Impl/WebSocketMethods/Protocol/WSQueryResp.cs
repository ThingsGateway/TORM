using System.Text.Json.Serialization;

namespace TDengine.Driver.Impl.WebSocketMethods.Protocol
{
    /// <summary>
    /// WebSocket查询响应类
    /// </summary>
    public class WSQueryResp : IWSBaseResp, IWSMetaResp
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
        /// 是否为更新操作
        /// </summary>
        [JsonPropertyName("is_update")] public bool IsUpdate { get; set; }

        /// <summary>
        /// 影响行数
        /// </summary>
        [JsonPropertyName("affected_rows")] public int AffectedRows { get; set; }

        /// <summary>
        /// 字段数量
        /// </summary>
        [JsonPropertyName("fields_count")] public int FieldsCount { get; set; }

        /// <summary>
        /// 字段名称数组
        /// </summary>
        [JsonPropertyName("fields_names")] public string[] FieldsNames { get; set; }

        /// <summary>
        /// 字段类型数组
        /// </summary>
        [JsonPropertyName("fields_types")] public byte[] FieldsTypes { get; set; }

        /// <summary>
        /// 字段长度数组
        /// </summary>
        [JsonPropertyName("fields_lengths")] public long[] FieldsLengths { get; set; }

        /// <summary>
        /// 精度
        /// </summary>
        [JsonPropertyName("precision")] public int Precision { get; set; }

        /// <summary>
        /// 字段精度数组
        /// </summary>
        [JsonPropertyName("fields_precisions")] public byte[] FieldsPrecisions { get; set; }

        /// <summary>
        /// 字段小数位数数组
        /// </summary>
        [JsonPropertyName("fields_scales")] public byte[] FieldsScales { get; set; }
    }
}