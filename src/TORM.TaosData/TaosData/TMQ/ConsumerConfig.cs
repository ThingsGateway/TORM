namespace TDengine.TMQ
{
    /// <summary>
    /// TMQ消费者配置类
    /// </summary>
    public class ConsumerConfig : Config
    {
        /// <summary>
        /// 构造函数
        /// </summary>
        public ConsumerConfig() : base()
        {
        }

        /// <summary>
        /// 构造函数
        /// </summary>
        /// <param name="config">配置对象</param>
        public ConsumerConfig(Config config) : base(config)
        {
        }

        /// <summary>
        /// 构造函数
        /// </summary>
        /// <param name="config">配置字典</param>
        public ConsumerConfig(IDictionary<string, string> config) : base(config)
        {
        }

        /// <summary>
        /// 消费者组ID
        /// </summary>
        public string GroupId
        {
            get { return Get("group.id"); }
            set { this.SetObject("group.id", value); }
        }

        /// <summary>
        /// 客户端ID
        /// </summary>
        public string ClientId
        {
            get { return Get("client.id"); }
            set { this.SetObject("client.id", value); }
        }

        /// <summary>
        /// 是否启用自动提交
        /// </summary>
        public string EnableAutoCommit
        {
            get { return Get("enable.auto.commit"); }
            set { this.SetObject("enable.auto.commit", value); }
        }

        /// <summary>
        /// 自动提交间隔（毫秒）
        /// </summary>
        public string AutoCommitIntervalMs
        {
            get => Get("auto.commit.interval.ms");

            set => this.SetObject("auto.commit.interval.ms", value);
        }

        /// <summary>
        /// 自动偏移重置策略
        /// </summary>
        public string AutoOffsetReset
        {
            get => Get("auto.offset.reset");
            set => this.SetObject("auto.offset.reset", value);
        }

        /// <summary>
        /// 消息是否包含表名
        /// </summary>
        public string MsgWithTableName
        {
            get => Get("msg.with.table.name");
            set => this.SetObject("msg.with.table.name", value);
        }

        /// <summary>
        /// TDengine连接IP地址
        /// </summary>
        public string TDConnectIp
        {
            get => Get("td.connect.ip");
            set => this.SetObject("td.connect.ip", value);
        }

        /// <summary>
        /// 是否使用SSL
        /// </summary>
        public string TDUseSSL
        {
            get => Get("useSSL");
            set => this.SetObject("useSSL", value);
        }

        /// <summary>
        /// TDengine令牌
        /// </summary>
        public string TDToken
        {
            get => Get("token");
            set => this.SetObject("token", value);
        }

        /// <summary>
        /// 是否启用压缩
        /// </summary>
        public string TDEnableCompression
        {
            get => Get("ws.message.enableCompression");
            set => this.SetObject("ws.message.enableCompression", value);
        }

        /// <summary>
        /// TDengine连接用户名
        /// </summary>
        public string TDConnectUser
        {
            get => Get("td.connect.user");
            set => this.SetObject("td.connect.user", value);
        }

        /// <summary>
        /// TDengine连接密码
        /// </summary>
        public string TDConnectPasswd
        {
            get => Get("td.connect.pass");
            set => SetObject("td.connect.pass", value);
        }

        /// <summary>
        /// TDengine连接令牌
        /// </summary>
        public string TDConnectToken
        {
            get => Get("td.connect.token");
            set => SetObject("td.connect.token", value);
        }

        /// <summary>
        /// TDengine连接端口
        /// </summary>
        public string TDConnectPort
        {
            get => Get("td.connect.port");
            set => this.SetObject("td.connect.port", value);
        }

        /// <summary>
        /// TDengine数据库名称
        /// </summary>
        public string TDDatabase
        {
            get => Get("td.connect.db");
            set => this.SetObject("td.connect.db", value);
        }

        /// <summary>
        /// TDengine连接类型
        /// </summary>
        public string TDConnectType
        {
            get => Get("td.connect.type");
            set => SetObject("td.connect.type", value);
        }

        /// <summary>
        /// 是否自动重连
        /// </summary>
        public string TDReconnect
        {
            get => Get("ws.autoReconnect");
            set => SetObject("ws.autoReconnect", value);
        }

        /// <summary>
        /// 重连重试次数
        /// </summary>
        public string TDReconnectRetryCount
        {
            get => Get("ws.reconnect.retry.count");
            set => SetObject("ws.reconnect.retry.count", value);
        }

        /// <summary>
        /// 重连间隔（毫秒）
        /// </summary>
        public string TDReconnectIntervalMs
        {
            get => Get("ws.reconnect.interval.ms");
            set => SetObject("ws.reconnect.interval.ms", value);
        }

        /// <summary>
        /// 会话超时时间（毫秒）
        /// </summary>
        public string SessionTimeoutMs
        {
            get => Get("session.timeout.ms");
            set => SetObject("session.timeout.ms", value);
        }

        /// <summary>
        /// 最大轮询间隔（毫秒）
        /// </summary>
        public string MaxPollIntervalMs
        {
            get => Get("max.poll.interval.ms");
            set => SetObject("max.poll.interval.ms", value);
        }

        /// <summary>
        /// 连接时区
        /// </summary>
        public string ConnectionTimezone
        {
            get => Get("connectionTimezone");
            set => SetObject("connectionTimezone", value);
        }
    }
}
