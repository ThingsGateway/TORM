using System.Text.Json.Serialization;

namespace TDengine.Driver.Impl.WebSocketMethods.Protocol
{
    /// <summary>
    /// 主题VGroup ID类
    /// </summary>
    public class WSTopicVgroupId
    {
        /// <summary>
        /// 主题名称
        /// </summary>
        [JsonPropertyName("topic")] public string Topic { get; set; }

        /// <summary>
        /// VGroup ID
        /// </summary>
        [JsonPropertyName("vgroup_id")] public int VGroupId { get; set; }
    }
}