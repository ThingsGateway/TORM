using System.Text.Json.Serialization;

namespace TDengine.Driver.Impl.WebSocketMethods.Protocol
{
    /// <summary>
    /// TMQ订阅请求类
    /// </summary>
    public class WSTMQSubscribeReq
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
        /// 消费者组ID
        /// </summary>
        [JsonPropertyName("group_id")] public string GroupId { get; set; }

        /// <summary>
        /// 客户端ID
        /// </summary>
        [JsonPropertyName("client_id")] public string ClientId { get; set; }

        /// <summary>
        /// 偏移重置策略
        /// </summary>
        [JsonPropertyName("offset_rest")] public string OffsetRest { get; set; }

        /// <summary>
        /// 主题列表
        /// </summary>
        [JsonPropertyName("topics")] public List<string> Topics { get; set; }

        /// <summary>
        /// 是否自动提交
        /// </summary>
        [JsonPropertyName("auto_commit")] public string AutoCommit { get; set; }

        /// <summary>
        /// 自动提交间隔（毫秒）
        /// </summary>
        [JsonPropertyName("auto_commit_interval_ms")]
        public string AutoCommitIntervalMs { get; set; }

        /// <summary>
        /// 是否启用快照
        /// </summary>
        [JsonPropertyName("snapshot_enable")] public string SnapshotEnable { get; set; }

        /// <summary>
        /// 是否包含表名
        /// </summary>
        [JsonPropertyName("with_table_name")] public string WithTableName { get; set; }

        /// <summary>
        /// 会话超时时间（毫秒）
        /// </summary>
        [JsonPropertyName("session_timeout_ms")] public string SessionTimeoutMs { get; set; }

        /// <summary>
        /// 最大轮询间隔（毫秒）
        /// </summary>
        [JsonPropertyName("max_poll_interval_ms")] public string MaxPollIntervalMs { get; set; }

        /// <summary>
        /// 其他配置
        /// </summary>
        // other config
        [JsonPropertyName("config")] public Dictionary<string, string> Config { get; set; }

        /// <summary>
        /// 是否请求taosAdapter实例列表。
        /// </summary>
        [JsonPropertyName("list_instances")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? ListInstances { get; set; }
    }
}
