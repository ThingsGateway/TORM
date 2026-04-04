using System.Text.Json.Serialization;

namespace TDengine.Driver.Impl.WebSocketMethods.Protocol
{
    /// <summary>
    /// WebSocket元数据响应接口
    /// </summary>
    public interface IWSMetaResp
    {
        /// <summary>
        /// 字段数量
        /// </summary>
        [JsonPropertyName("fields_count")] int FieldsCount { get; set; }

        /// <summary>
        /// 字段名称数组
        /// </summary>
        [JsonPropertyName("fields_names")] string[] FieldsNames { get; set; }

        /// <summary>
        /// 字段类型数组
        /// </summary>
        [JsonPropertyName("fields_types")] byte[] FieldsTypes { get; set; }

        /// <summary>
        /// 字段长度数组
        /// </summary>
        [JsonPropertyName("fields_lengths")] long[] FieldsLengths { get; set; }

        /// <summary>
        /// 精度
        /// </summary>
        [JsonPropertyName("precision")] int Precision { get; set; }

        /// <summary>
        /// 字段精度数组
        /// </summary>
        [JsonPropertyName("fields_precisions")] byte[] FieldsPrecisions { get; set; }

        /// <summary>
        /// 字段小数位数数组
        /// </summary>
        [JsonPropertyName("fields_scales")] byte[] FieldsScales { get; set; }
    }
}