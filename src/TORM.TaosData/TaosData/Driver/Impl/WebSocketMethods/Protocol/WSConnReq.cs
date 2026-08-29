using System.Text.Json.Serialization;

namespace TDengine.Driver.Impl.WebSocketMethods.Protocol
{
    /// <summary>
    /// WebSocket连接请求类
    /// </summary>
    public class WSConnReq
    {
        /// <summary>
        /// 请求ID
        /// </summary>
        [JsonPropertyName("req_id")] public ulong ReqId { get; set; }

        /// <summary>
        /// 用户名
        /// </summary>
        [JsonPropertyName("user")] public string User { get; set; }

        /// <summary>
        /// 密码
        /// </summary>
        [JsonPropertyName("password")] public string Password { get; set; }

        /// <summary>
        /// 数据库名
        /// </summary>
        [JsonPropertyName("db")] public string Db { get; set; }

        /// <summary>
        /// 时区
        /// </summary>
        [JsonPropertyName("tz")] public string Timezone { get; set; }

        /// <summary>
        /// 应用名称
        /// </summary>
        [JsonPropertyName("app")] public string App { get; set; }

        /// <summary>
        /// 连接器信息
        /// </summary>
        // connector
        [JsonPropertyName("connector")] public string Connector { get; set; }

        /// <summary>
        /// Bearer令牌
        /// </summary>
        // bearer_token
        [JsonPropertyName("bearer_token")] public string BearerToken { get; set; }

        /// <summary>
        /// 是否请求taosAdapter实例列表。
        /// </summary>
        [JsonPropertyName("list_instances")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? ListInstances { get; set; }
    }
}
