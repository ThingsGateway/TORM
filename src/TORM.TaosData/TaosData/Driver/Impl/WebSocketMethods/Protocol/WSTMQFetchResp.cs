using System.Text.Json.Serialization;

namespace TDengine.Driver.Impl.WebSocketMethods.Protocol
{
    /// <summary>
    /// TMQ获取数据响应类
    /// </summary>
    public class WSTMQFetchResp : IWSBaseResp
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
        /// 消息ID
        /// </summary>
        [JsonPropertyName("message_id")] public ulong MessageId { get; set; }

        /// <summary>
        /// 是否完成
        /// </summary>
        [JsonPropertyName("completed")] public bool Completed { get; set; }

        /// <summary>
        /// 表名
        /// </summary>
        [JsonPropertyName("table_name")] public string TableName { get; set; }

        /// <summary>
        /// 行数
        /// </summary>
        [JsonPropertyName("rows")] public int Rows { get; set; }

        /// <summary>
        /// 字段数量
        /// </summary>
        [JsonPropertyName("fields_count")] public int FieldsCount { get; set; }

        /// <summary>
        /// 字段名称列表
        /// </summary>
        [JsonPropertyName("fields_names")] public List<string> FieldsNames { get; set; }

        /// <summary>
        /// 字段类型列表
        /// </summary>
        [JsonPropertyName("fields_types")] public List<byte> FieldsTypes { get; set; }

        /// <summary>
        /// 字段长度列表
        /// </summary>
        [JsonPropertyName("fields_lengths")] public List<long> FieldsLengths { get; set; }

        /// <summary>
        /// 精度
        /// </summary>
        [JsonPropertyName("precision")] public int Precision { get; set; }
    }
}