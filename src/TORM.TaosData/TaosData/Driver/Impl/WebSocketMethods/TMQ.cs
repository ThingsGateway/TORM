using System.Globalization;

using TDengine.Driver.Impl.WebSocketMethods.Protocol;

namespace TDengine.Driver.Impl.WebSocketMethods
{
    /// <summary>
    /// TMQ WebSocket连接类
    /// </summary>
    public class TMQConnection : BaseConnection
    {
        /// <summary>
        /// 构造函数
        /// </summary>
        /// <param name="options">TMQ选项</param>
        /// <param name="connectTimeout">连接超时时间</param>
        /// <param name="readTimeout">读取超时时间</param>
        /// <param name="writeTimeout">写入超时时间</param>
        public TMQConnection(TMQOptions options, TimeSpan connectTimeout = default,
            TimeSpan readTimeout = default, TimeSpan writeTimeout = default) : this(options, null, connectTimeout,
            readTimeout, writeTimeout)
        {
        }

        internal TMQConnection(TMQOptions options, FailoverAddress address, TimeSpan connectTimeout = default,
            TimeSpan readTimeout = default, TimeSpan writeTimeout = default) : base(
            GetUrl(options, address), connectTimeout, readTimeout,
            writeTimeout, options.TDEnableCompression == "true")
        {
        }

        /// <summary>
        /// 获取WebSocket URL
        /// </summary>
        /// <param name="options">TMQ选项</param>
        /// <returns>URL字符串</returns>

        public static string GetUrl(TMQOptions options)
        {
            ArgumentNullException.ThrowIfNull(options);
            var addresses = options.GetFailoverAddresses();
            if (addresses.Count == 0)
            {
                throw new ArgumentException("failover addresses is empty", nameof(options));
            }

            return GetUrl(options, addresses[0]);
        }

        internal static string GetUrl(TMQOptions options, FailoverAddress address)
        {
            if (address == null)
            {
                return GetUrl(options);
            }

            return GetUrl(options, address.Host, address.Port);
        }

        internal static string GetUrl(TMQOptions options, string host, int endpointPort)
        {
            var schema = "ws";
            var port = endpointPort;
            if (options.TDUseSSL == "true")
            {
                schema = "wss";
                if (port <= 0)
                {
                    if (!int.TryParse(options.TDConnectPort, NumberStyles.Integer, CultureInfo.InvariantCulture,
                            out port) || port <= 0)
                    {
                        port = 443;
                    }
                }
            }
            else
            {
                if (port <= 0)
                {
                    if (!int.TryParse(options.TDConnectPort, NumberStyles.Integer, CultureInfo.InvariantCulture,
                            out port) || port <= 0)
                    {
                        port = 6041;
                    }
                }
            }

            var token = options.TDToken;
            var uriBuilder = new UriBuilder
            {
                Scheme = schema,
                Host = host,
                Port = port,
                Path = "/rest/tmq"
            };

            if (!string.IsNullOrEmpty(token))
            {
                uriBuilder.Query = $"token={token}";
            }

            return uriBuilder.ToString();
        }

        /// <summary>
        /// 订阅主题
        /// </summary>
        /// <param name="topics">主题列表</param>
        /// <param name="options">TMQ选项</param>
        /// <returns>订阅响应</returns>
        public WSTMQSubscribeResp Subscribe(List<string> topics, TMQOptions options)
        {
            return Subscribe(_GetReqId(), topics, options, false);
        }

        /// <summary>
        /// 订阅主题并按需请求taosAdapter实例列表。
        /// </summary>
        /// <param name="topics">主题列表</param>
        /// <param name="options">TMQ选项</param>
        /// <param name="listInstances">是否请求实例列表</param>
        /// <returns>订阅响应</returns>
        public WSTMQSubscribeResp Subscribe(List<string> topics, TMQOptions options, bool listInstances)
        {
            return Subscribe(_GetReqId(), topics, options, listInstances);
        }

        /// <summary>
        /// 订阅主题
        /// </summary>
        /// <param name="reqId">请求ID</param>
        /// <param name="topics">主题列表</param>
        /// <param name="options">TMQ选项</param>
        /// <returns>订阅响应</returns>
        public WSTMQSubscribeResp Subscribe(ulong reqId, List<string> topics, TMQOptions options)
        {
            return Subscribe(reqId, topics, options, false);
        }

        /// <summary>
        /// 使用指定请求ID订阅主题并按需请求taosAdapter实例列表。
        /// </summary>
        /// <param name="reqId">请求ID</param>
        /// <param name="topics">主题列表</param>
        /// <param name="options">TMQ选项</param>
        /// <param name="listInstances">是否请求实例列表</param>
        /// <returns>订阅响应</returns>
        public WSTMQSubscribeResp Subscribe(ulong reqId, List<string> topics, TMQOptions options,
            bool listInstances)
        {
            return SendJsonBackJson<WSTMQSubscribeReq, WSTMQSubscribeResp>(WSTMQAction.TMQSubscribe,
                new WSTMQSubscribeReq
                {
                    ReqId = reqId,
                    User = options.TDConnectUser,
                    Password = options.TDConnectPasswd,
                    Db = options.TDDatabase,
                    GroupId = options.GroupId,
                    ClientId = options.ClientId,
                    OffsetRest = options.AutoOffsetReset,
                    Topics = topics,
                    AutoCommit = "false",
                    AutoCommitIntervalMs = options.AutoCommitIntervalMs,
                    WithTableName = options.MsgWithTableName,
                    SessionTimeoutMs = options.SessionTimeoutMs,
                    MaxPollIntervalMs = options.MaxPollIntervalMs,
                    Config = options.GetOtherProperties(),
                    ListInstances = listInstances ? true : null
                }, reqId);
        }

        /// <summary>
        /// 轮询消息
        /// </summary>
        /// <param name="blockingTime">阻塞时间</param>
        /// <param name="lastMessageId">最后消息ID</param>
        /// <returns>轮询响应</returns>
        public WSTMQPollResp Poll(long blockingTime, ulong lastMessageId)
        {
            return Poll(_GetReqId(), blockingTime, lastMessageId);
        }

        /// <summary>
        /// 轮询消息
        /// </summary>
        /// <param name="reqId">请求ID</param>
        /// <param name="blockingTime">阻塞时间</param>
        /// <param name="lastMessageId">最后消息ID</param>
        /// <returns>轮询响应</returns>
        public WSTMQPollResp Poll(ulong reqId, long blockingTime, ulong lastMessageId)
        {
            return SendJsonBackJson<WSTMQPollReq, WSTMQPollResp>(WSTMQAction.TMQPoll, new WSTMQPollReq
            {
                ReqId = reqId,
                BlockingTime = blockingTime,
                MessageId = lastMessageId
            }, reqId);
        }

        /// <summary>
        /// 获取数据块
        /// </summary>
        /// <param name="reqId">请求ID</param>
        /// <param name="messageId">消息ID</param>
        /// <returns>数据块</returns>
        public byte[] FetchBlock(ulong reqId, ulong messageId)
        {
            return SendJsonBackBytes(WSTMQAction.TMQFetchBlock, new WSTMQFetchBlockReq
            {
                ReqId = reqId,
                MessageId = messageId
            }, reqId);
        }

        /// <summary>
        /// 获取原始数据块
        /// </summary>
        /// <param name="messageId">消息ID</param>
        /// <returns>数据块</returns>
        public byte[] FetchRawBlock(ulong messageId)
        {
            return FetchRawBlock(_GetReqId(), messageId);
        }

        /// <summary>
        /// 获取原始数据块
        /// </summary>
        /// <param name="reqId">请求ID</param>
        /// <param name="messageId">消息ID</param>
        /// <returns>数据块</returns>
        public byte[] FetchRawBlock(ulong reqId, ulong messageId)
        {
            return SendJsonBackBytes(WSTMQAction.TMQFetchRaw, new WSTMQFetchBlockReq
            {
                ReqId = reqId,
                MessageId = messageId
            }, reqId);
        }

        /// <summary>
        /// 提交偏移量
        /// </summary>
        /// <returns>提交响应</returns>
        public WSTMQCommitResp Commit()
        {
            return Commit(_GetReqId());
        }

        /// <summary>
        /// 提交偏移量
        /// </summary>
        /// <param name="reqId">请求ID</param>
        /// <returns>提交响应</returns>
        public WSTMQCommitResp Commit(ulong reqId)
        {
            return SendJsonBackJson<WSTMQCommitReq, WSTMQCommitResp>(WSTMQAction.TMQCommit, new WSTMQCommitReq
            {
                ReqId = reqId,
            }, reqId);
        }

        /// <summary>
        /// 取消订阅
        /// </summary>
        /// <returns>取消订阅响应</returns>
        public WSTMQUnsubscribeResp Unsubscribe()
        {
            return Unsubscribe(_GetReqId());
        }

        /// <summary>
        /// 取消订阅
        /// </summary>
        /// <param name="reqId">请求ID</param>
        /// <returns>取消订阅响应</returns>
        public WSTMQUnsubscribeResp Unsubscribe(ulong reqId)
        {
            return SendJsonBackJson<WSTMQUnsubscribeReq, WSTMQUnsubscribeResp>(WSTMQAction.TMQUnsubscribe,
                new WSTMQUnsubscribeReq
                {
                    ReqId = reqId
                }, reqId);
        }

        /// <summary>
        /// 获取主题分配信息
        /// </summary>
        /// <param name="topic">主题名称</param>
        /// <returns>分配响应</returns>
        public WSTMQGetTopicAssignmentResp Assignment(string topic)
        {
            return Assignment(_GetReqId(), topic);
        }

        /// <summary>
        /// 获取主题分配信息
        /// </summary>
        /// <param name="reqId">请求ID</param>
        /// <param name="topic">主题名称</param>
        /// <returns>分配响应</returns>
        public WSTMQGetTopicAssignmentResp Assignment(ulong reqId, string topic)
        {
            return SendJsonBackJson<WSTMQGetTopicAssignmentReq, WSTMQGetTopicAssignmentResp>(
                WSTMQAction.TMQGetTopicAssignment, new WSTMQGetTopicAssignmentReq
                {
                    ReqId = reqId,
                    Topic = topic
                }, reqId);
        }

        /// <summary>
        /// 定位偏移量
        /// </summary>
        /// <param name="topic">主题名称</param>
        /// <param name="vgroupId">VGroup ID</param>
        /// <param name="offset">偏移量</param>
        /// <returns>定位响应</returns>
        public WSTMQOffsetSeekResp Seek(string topic, int vgroupId, long offset)
        {
            return Seek(_GetReqId(), topic, vgroupId, offset);
        }

        /// <summary>
        /// 定位偏移量
        /// </summary>
        /// <param name="reqId">请求ID</param>
        /// <param name="topic">主题名称</param>
        /// <param name="vgroupId">VGroup ID</param>
        /// <param name="offset">偏移量</param>
        /// <returns>定位响应</returns>
        public WSTMQOffsetSeekResp Seek(ulong reqId, string topic, int vgroupId, long offset)
        {
            return SendJsonBackJson<WSTMQOffsetSeekReq, WSTMQOffsetSeekResp>(WSTMQAction.TMQSeek,
                new WSTMQOffsetSeekReq
                {
                    ReqId = reqId,
                    Topic = topic,
                    VGroupId = vgroupId,
                    Offset = offset
                }, reqId);
        }

        /// <summary>
        /// 提交指定偏移量
        /// </summary>
        /// <param name="topic">主题名称</param>
        /// <param name="vgroupId">VGroup ID</param>
        /// <param name="offset">偏移量</param>
        /// <returns>提交响应</returns>
        public WSTMQCommitOffsetResp CommitOffset(string topic, int vgroupId, long offset)
        {
            return CommitOffset(_GetReqId(), topic, vgroupId, offset);
        }

        /// <summary>
        /// 提交指定偏移量
        /// </summary>
        /// <param name="reqId">请求ID</param>
        /// <param name="topic">主题名称</param>
        /// <param name="vgroupId">VGroup ID</param>
        /// <param name="offset">偏移量</param>
        /// <returns>提交响应</returns>
        public WSTMQCommitOffsetResp CommitOffset(ulong reqId, string topic, int vgroupId, long offset)
        {
            return SendJsonBackJson<WSTMQCommitOffsetReq, WSTMQCommitOffsetResp>(WSTMQAction.TMQCommitOffset,
                new WSTMQCommitOffsetReq
                {
                    ReqId = reqId,
                    Topic = topic,
                    VGroupId = vgroupId,
                    Offset = offset
                }, reqId);
        }

        /// <summary>
        /// 获取已提交的偏移量
        /// </summary>
        /// <param name="tvIds">主题和VGroup ID列表</param>
        /// <returns>已提交响应</returns>
        public WSTMQCommittedResp Committed(List<WSTopicVgroupId> tvIds)
        {
            return Committed(_GetReqId(), tvIds);
        }

        /// <summary>
        /// 获取已提交的偏移量
        /// </summary>
        /// <param name="reqId">请求ID</param>
        /// <param name="tvIds">主题和VGroup ID列表</param>
        /// <returns>已提交响应</returns>
        public WSTMQCommittedResp Committed(ulong reqId, List<WSTopicVgroupId> tvIds)
        {
            return SendJsonBackJson<WSTMQCommittedReq, WSTMQCommittedResp>(WSTMQAction.TMQCommitted,
                new WSTMQCommittedReq
                {
                    ReqId = reqId,
                    TopicVgroupIds = tvIds,
                }, reqId);
        }

        /// <summary>
        /// 获取当前位置
        /// </summary>
        /// <param name="tvIds">主题和VGroup ID列表</param>
        /// <returns>位置响应</returns>
        public WSTMQPositionResp Position(List<WSTopicVgroupId> tvIds)
        {
            return Position(_GetReqId(), tvIds);
        }

        /// <summary>
        /// 获取当前位置
        /// </summary>
        /// <param name="reqId">请求ID</param>
        /// <param name="tvIds">主题和VGroup ID列表</param>
        /// <returns>位置响应</returns>
        public WSTMQPositionResp Position(ulong reqId, List<WSTopicVgroupId> tvIds)
        {
            return SendJsonBackJson<WSTMQPositionReq, WSTMQPositionResp>(WSTMQAction.TMQPosition,
                new WSTMQPositionReq
                {
                    ReqId = reqId,
                    TopicVgroupIds = tvIds,
                }, reqId);
        }

        /// <summary>
        /// 获取订阅列表
        /// </summary>
        /// <returns>订阅列表响应</returns>
        public WSTMQListTopicsResp Subscription()
        {
            return Subscription(_GetReqId());
        }

        /// <summary>
        /// 获取订阅列表
        /// </summary>
        /// <param name="reqId">请求ID</param>
        /// <returns>订阅列表响应</returns>
        public WSTMQListTopicsResp Subscription(ulong reqId)
        {
            return SendJsonBackJson<WSTMQListTopicsReq, WSTMQListTopicsResp>(WSTMQAction.TMQListTopics,
                new WSTMQListTopicsReq
                {
                    ReqId = reqId
                }, reqId);
        }
    }

    /// <summary>
    /// TMQ选项配置类
    /// </summary>
    public class TMQOptions
    {
        private const string TdConnectIpKey = "td.connect.ip";
        private const string TdConnectPortKey = "td.connect.port";
        private static readonly char[] s_commaSeparator = [','];

        /// <summary>
        /// 配置属性字典
        /// </summary>
        protected IDictionary<string, string> properties;

        /// <summary>
        /// 消费者组ID
        /// </summary>
        public string GroupId => Get("group.id");

        /// <summary>
        /// 客户端ID
        /// </summary>
        public string ClientId => Get("client.id");

        /// <summary>
        /// 是否启用自动提交
        /// </summary>
        public string EnableAutoCommit => Get("enable.auto.commit");

        /// <summary>
        /// 自动提交间隔（毫秒）
        /// </summary>
        public string AutoCommitIntervalMs => Get("auto.commit.interval.ms");

        /// <summary>
        /// 自动偏移重置策略
        /// </summary>
        public string AutoOffsetReset => Get("auto.offset.reset");

        /// <summary>
        /// 消息是否包含表名
        /// </summary>
        public string MsgWithTableName => Get("msg.with.table.name");

        /// <summary>
        /// TDengine连接IP
        /// </summary>
        public string TDConnectIp => Get("td.connect.ip");

        /// <summary>
        /// 是否使用SSL
        /// </summary>
        public string TDUseSSL => Get("useSSL");

        /// <summary>
        /// TDengine令牌
        /// </summary>
        public string TDToken => Get("token");

        /// <summary>
        /// 是否启用压缩
        /// </summary>
        public string TDEnableCompression => Get("ws.message.enableCompression");

        /// <summary>
        /// TDengine连接用户名
        /// </summary>
        public string TDConnectUser => Get("td.connect.user");

        /// <summary>
        /// TDengine连接密码
        /// </summary>
        public string TDConnectPasswd => Get("td.connect.pass");

        /// <summary>
        /// TDengine连接端口
        /// </summary>
        public string TDConnectPort => Get("td.connect.port");

        /// <summary>
        /// TDengine数据库名
        /// </summary>
        public string TDDatabase => Get("td.connect.db");

        /// <summary>
        /// TDengine连接类型
        /// </summary>
        public string TDConnectType => Get("td.connect.type");

        /// <summary>
        /// 是否自动重连
        /// </summary>
        public string TDReconnect => Get("ws.autoReconnect");

        /// <summary>
        /// 重连重试次数
        /// </summary>
        public string TDReconnectRetryCount => Get("ws.reconnect.retry.count");

        /// <summary>
        /// 重连间隔（毫秒）
        /// </summary>
        public string TDReconnectIntervalMs => Get("ws.reconnect.interval.ms");

        /// <summary>
        /// 会话超时时间（毫秒）
        /// </summary>
        public string SessionTimeoutMs => Get("session.timeout.ms");

        /// <summary>
        /// 最大轮询间隔（毫秒）
        /// </summary>
        public string MaxPollIntervalMs => Get("max.poll.interval.ms");

        /// <summary>
        /// 连接时区
        /// </summary>
        public string ConnectionTimezone => Get("connectionTimezone");

        /// <summary>
        /// 是否启用taosAdapter高可用实例发现。
        /// </summary>
        public string TDAdapterHA => Get("ws.adapterHA");


        internal IReadOnlyList<FailoverAddress> GetFailoverAddresses()
        {
            var endpoints = new List<FailoverAddress>();
            var deduplicatedCacheKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var hostValue = TDConnectIp ?? string.Empty;
            var hostSegments = hostValue.Split(s_commaSeparator, StringSplitOptions.RemoveEmptyEntries);

            if (hostSegments.Length == 0)
            {
                throw new ArgumentException("invalid td.connect.ip value", TdConnectIpKey);
            }

            var isMultiHost = hostSegments.Length > 1;
            for (var i = 0; i < hostSegments.Length; i++)
            {
                HostEndpointParser.ParseHostEndpoint(hostSegments[i], TdConnectIpKey, out var endpointHost,
                    out var endpointPort, "td.connect.ip", allowBareIpv6: !isMultiHost);
                var resolvedPort = ResolvePort(endpointPort);
                var cacheKey = HostEndpointParser.BuildFailoverCacheKey(TDengineConstant.ProtocolWebSocket,
                    TDUseSSL == "true", endpointHost, resolvedPort);
                if (!deduplicatedCacheKeys.Add(cacheKey))
                {
                    continue;
                }

                endpoints.Add(new FailoverAddress(endpointHost, resolvedPort, cacheKey));
            }

            if (endpoints.Count == 0)
            {
                throw new ArgumentException("invalid td.connect.ip value", TdConnectIpKey);
            }

            return endpoints;
        }

        private int ResolvePort(int endpointPort)
        {
            if (endpointPort > 0)
            {
                return endpointPort;
            }

            if (!string.IsNullOrWhiteSpace(TDConnectPort))
            {
                if (!int.TryParse(TDConnectPort, NumberStyles.Integer, CultureInfo.InvariantCulture, out var port))
                {
                    throw new ArgumentException("invalid td.connect.port value", TdConnectPortKey);
                }

                if (port <= 0 || port > ushort.MaxValue)
                {
                    throw new ArgumentException("invalid td.connect.port value", TdConnectPortKey);
                }

                return port;
            }

            return TDUseSSL == "true" ? 443 : 6041;
        }

        /// <summary>
        /// 构造函数
        /// </summary>
        /// <param name="config">配置键值对</param>
        public TMQOptions(IEnumerable<KeyValuePair<string, string>> config)
        {
            this.properties = new Dictionary<string, string>();

            foreach (var kv in config)
            {
                this.properties[kv.Key] = kv.Value;
            }
        }

        /// <summary>
        /// 获取配置值
        /// </summary>
        /// <param name="key">配置键</param>
        /// <returns>配置值</returns>
        public string Get(string key)
        {
            if (this.properties.TryGetValue(key, out var value))
            {
                return value;
            }

            return string.Empty;
        }

        /// <summary>
        /// 已知属性列表
        /// </summary>
        private Dictionary<string, bool> knownProperties = new Dictionary<string, bool>()
        {
            { "group.id", true },
            { "client.id", true },
            { "enable.auto.commit", true },
            { "auto.commit.interval.ms", true },
            { "auto.offset.reset", true },
            { "msg.with.table.name", true },
            { "td.connect.ip", true },
            { "useSSL", true },
            { "token", true },
            { "ws.message.enableCompression", true },
            { "td.connect.user", true },
            { "td.connect.pass", true },
            { "td.connect.port", true },
            { "td.connect.db", true },
            { "td.connect.type", true },
            { "ws.autoReconnect", true },
            { "ws.reconnect.retry.count", true },
            { "ws.reconnect.interval.ms", true },
            { "ws.adapterHA", true },
            { "session.timeout.ms", true },
            { "max.poll.interval.ms", true },
            { "connectionTimezone", true },
        };

        /// <summary>
        /// 获取其他属性
        /// </summary>
        /// <returns>其他属性字典</returns>
        public Dictionary<string, string> GetOtherProperties()
        {
            var otherProperties = new Dictionary<string, string>();
            foreach (var property in properties)
            {
                if (!knownProperties.ContainsKey(property.Key))
                {
                    otherProperties[property.Key] = property.Value;
                }
            }

            return otherProperties;
        }
    }
}
