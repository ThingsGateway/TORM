using TDengine.Driver;
using TDengine.Driver.Impl.WebSocketMethods;
using TDengine.Driver.Impl.WebSocketMethods.Protocol;

using TDengineHelper;

namespace TDengine.TMQ.WebSocket
{
    /// <summary>
    /// 线程安全的消费者类，允许在多个线程中共享同一个消费者实例。消费者会自动处理连接中断和重试逻辑，以确保消息消费的连续性和可靠性。消费者提供了订阅主题、取消订阅、提交偏移量、获取已提交偏移量等功能，满足常见的消息消费需求。
    /// </summary>
    /// <typeparam name="TValue"></typeparam>
    public class Consumer<TValue> : IConsumer<TValue>
    {
        private readonly TMQOptions _options;
        private volatile TMQConnection _connection;
        private volatile FailoverAddressLease _addressLease;
        private int _closed;
        /// <summary>
        /// 当前消费者可尝试的种子及动态发现地址。
        /// </summary>
        private List<FailoverAddress> _failoverAddresses;
        /// <summary>
        /// 保护动态故障转移地址列表的同步锁。
        /// </summary>
        private readonly object _addressLock = new object();
        /// <summary>
        /// 是否启用taosAdapter高可用实例发现。
        /// </summary>
        private readonly bool _adapterHA;
        private readonly bool _autoCommit;
        private readonly int _autoCommitInterval;
        private DateTime _nextCommitTime;
        private readonly bool _reconnect;
        private readonly int _reconnectRetryCount;
        private readonly int _reconnectRetryIntervalMs;
        private List<string> _topics;
        private ulong _lastMessageId = 0;
        private TimeZoneInfo _tz = TimeZoneInfo.Local;
        private bool _autoCommitInProgress;

        private IDeserializer<TValue> valueDeserializer;

        private Dictionary<Type, object> defaultDeserializers = new Dictionary<Type, object>
        {
            { typeof(Dictionary<string, object>), DictionaryDeserializer.Dictionary },
        };

        private readonly object _reconnectLock = new object();
        private readonly object _batchCommitLock = new object();
        private int _batchCommitInProgress;
        private TMQConnection _batchCommitConnection;
        private readonly List<Tuple<TMQConnection, FailoverAddressLease>> _deferredCloseResources =
            new List<Tuple<TMQConnection, FailoverAddressLease>>();

        /// <summary>
        /// 构造
        /// </summary>
        /// <param name="builder"></param>
        /// <exception cref="InvalidOperationException"></exception>
        /// <exception cref="ArgumentException"></exception>
        /// <exception cref="TDengineError"></exception>
        public Consumer(ConsumerBuilder<TValue> builder)
        {
            _options = new TMQOptions(builder.Config);
            if (builder.ValueDeserializer == null)
            {
                if (!defaultDeserializers.TryGetValue(typeof(TValue), out object deserializer))
                {
                    throw new InvalidOperationException(
                        $"Value deserializer was not specified and there is no default deserializer defined for type {typeof(TValue).Name}.");
                }

                this.valueDeserializer = (IDeserializer<TValue>)deserializer;
            }
            else
            {
                this.valueDeserializer = builder.ValueDeserializer;
            }

            _adapterHA = _options.TDAdapterHA == "true";
            var seedAddresses = _options.GetFailoverAddresses();
            IReadOnlyList<FailoverAddress> initialAddresses = seedAddresses;
            if (_adapterHA)
            {
                initialAddresses = AdapterClusterRegistry.ExpandIfKnown(seedAddresses);
            }

            _failoverAddresses = new List<FailoverAddress>(initialAddresses);

            if (_options.EnableAutoCommit == "true")
            {
                _autoCommit = true;
                if (!string.IsNullOrEmpty(_options.AutoCommitIntervalMs))
                {
                    if (!int.TryParse(_options.AutoCommitIntervalMs, out _autoCommitInterval))
                        throw new ArgumentException($"Invalid auto commit interval {_options.AutoCommitIntervalMs}");
                }
                else
                    _autoCommitInterval = 5000;
            }

            if (_options.TDReconnect == "true")
            {
                _reconnect = true;
                if (!int.TryParse(_options.TDReconnectRetryCount, out _reconnectRetryCount))
                    throw new ArgumentException($"Invalid reconnect retry count {_options.TDReconnectRetryCount}");
                if (_reconnectRetryCount < 0)
                    throw new ArgumentException($"Invalid reconnect retry count {_options.TDReconnectRetryCount}");
                if (!int.TryParse(_options.TDReconnectIntervalMs, out _reconnectRetryIntervalMs))
                    throw new ArgumentException($"Invalid reconnect retry intervalMs {_options.TDReconnectIntervalMs}");
                if (_reconnectRetryIntervalMs < 0)
                    throw new ArgumentException($"Invalid reconnect retry intervalMs {_options.TDReconnectIntervalMs}");
            }

            if (!string.IsNullOrEmpty(_options.ConnectionTimezone))
            {
                try
                {
                    _tz = TimeZoneInfo.FindSystemTimeZoneById(_options.ConnectionTimezone);
                }
                catch (Exception e)
                {
                    throw new ArgumentException($"Invalid connection timezone {_options.ConnectionTimezone}", e);
                }
            }
            if (!FailoverConnector.TryOpen(GetFailoverAddressesCopy(), 1, 0, false, null,
                    address => OpenTmqConnectionWithDiscovery(address, false), out var connection, out var lease,
                    out var lastException))
            {
                if (lastException != null)
                {
                    throw lastException;
                }

                throw new TDengineError((int)TDengineError.InternalErrorCode.WS_CONNECT_FAILED,
                    "websocket connection failed");
            }

            _connection = connection;
            _addressLease = lease;
        }

        /// <summary>
        /// 打开TMQ连接，并在重订阅时同步taosAdapter发现的实例。
        /// </summary>
        /// <param name="address">连接地址</param>
        /// <param name="resubscribeTopics">是否重订阅已有主题</param>
        /// <returns>TMQ连接</returns>
        private TMQConnection OpenTmqConnectionWithDiscovery(FailoverAddress address, bool resubscribeTopics)
        {
            TMQConnection connection = null;
            try
            {
                connection = new TMQConnection(_options, address);
                if (resubscribeTopics && _topics != null)
                {
                    var response = connection.Subscribe(_topics, _options, _adapterHA);
                    if (_adapterHA && response?.ListInstances is { Length: > 0 })
                    {
                        SyncDiscoveredAddresses(response.ListInstances);
                    }
                }

                return connection;
            }
            catch
            {
                if (connection != null)
                {
                    connection.Close();
                }

                throw;
            }
        }

        /// <summary>
        /// 获取当前故障转移地址快照，避免重连期间枚举被并发修改。
        /// </summary>
        /// <returns>故障转移地址快照</returns>
        private IReadOnlyList<FailoverAddress> GetFailoverAddressesCopy()
        {
            lock (_addressLock)
            {
                return _failoverAddresses.ToArray();
            }
        }

        /// <summary>
        /// 合并订阅响应中的实例列表，并更新进程级集群发现缓存。
        /// </summary>
        /// <param name="instances">taosAdapter返回的实例端点</param>
        private void SyncDiscoveredAddresses(string[] instances)
        {
            var discovered = AdapterHAHelper.ParseInstances(instances, TDengineConstant.ProtocolWebSocket,
                _options.TDUseSSL == "true");
            if (discovered == null)
            {
                return;
            }

            lock (_addressLock)
            {
                var seeds = _options.GetFailoverAddresses();
                var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var merged = new List<FailoverAddress>();
                for (var i = 0; i < seeds.Count; i++)
                {
                    if (keys.Add(seeds[i].CacheKey))
                    {
                        merged.Add(seeds[i]);
                    }
                }

                for (var i = 0; i < discovered.Count; i++)
                {
                    if (keys.Add(discovered[i].CacheKey))
                    {
                        merged.Add(discovered[i]);
                    }
                }

                _failoverAddresses = merged;
            }

            AdapterClusterRegistry.RegisterCluster(_options.GetFailoverAddresses(), GetFailoverAddressesCopy());
        }

        private bool IsClosed()
        {
            return System.Threading.Volatile.Read(ref _closed) == 1;
        }

#pragma warning disable CA1513 // 使用 ObjectDisposedException 引发帮助程序
        private void ThrowIfClosed()
        {
            if (IsClosed())
            {
                throw new ObjectDisposedException(nameof(Consumer<TValue>));
            }
        }

        private TMQConnection GetConnectionOrThrowClosed()
        {
            var connection = _connection;
            if (connection == null || IsClosed())
            {
                throw new ObjectDisposedException(nameof(Consumer<TValue>));
            }

            return connection;
        }
#pragma warning restore CA1513 // 使用 ObjectDisposedException 引发帮助程序

        private static void CloseConnectionAndLease(TMQConnection connection, FailoverAddressLease lease)
        {
            if (connection != null)
            {
                connection.Close();
            }

            if (lease != null)
            {
                lease.Dispose();
            }
        }

        private void CloseOrDeferConnectionAndLease(TMQConnection connection, FailoverAddressLease lease)
        {
            if (connection == null && lease == null)
            {
                return;
            }

            var deferred = false;
            lock (_reconnectLock)
            {
                if (_batchCommitInProgress > 0 && ReferenceEquals(connection, _batchCommitConnection))
                {
                    for (var i = 0; i < _deferredCloseResources.Count; i++)
                    {
                        var pending = _deferredCloseResources[i];
                        if (ReferenceEquals(pending.Item1, connection) && ReferenceEquals(pending.Item2, lease))
                        {
                            deferred = true;
                            break;
                        }
                    }

                    if (!deferred)
                    {
                        _deferredCloseResources.Add(Tuple.Create(connection, lease));
                        deferred = true;
                    }
                }
            }

            if (!deferred)
            {
                CloseConnectionAndLease(connection!, lease);
            }
        }

        private void EndBatchCommit()
        {
            List<Tuple<TMQConnection, FailoverAddressLease>> deferredResources = null;
            lock (_reconnectLock)
            {
                _batchCommitInProgress--;
                if (_batchCommitInProgress == 0)
                {
                    _batchCommitConnection = null;
                    if (_deferredCloseResources.Count > 0)
                    {
                        deferredResources =
                            new List<Tuple<TMQConnection, FailoverAddressLease>>(_deferredCloseResources);
                        _deferredCloseResources.Clear();
                    }
                }
            }

            if (deferredResources == null)
            {
                return;
            }

            for (var i = 0; i < deferredResources.Count; i++)
            {
                var resource = deferredResources[i];
                CloseConnectionAndLease(resource.Item1, resource.Item2);
            }
        }

        private void Reconnect()
        {
            if (!_reconnect)
                return;

            ThrowIfClosed();
            while (true)
            {
                FailoverAddress preferredAddress;
                lock (_reconnectLock)
                {
                    if (_connection != null)
                    {
                        // connection is available, no need to reconnect
                        if (_connection.IsAvailable()) return;
                    }

#pragma warning disable CA1513 // 使用 ObjectDisposedException 引发帮助程序
                    if (IsClosed())
                    {
                        throw new ObjectDisposedException(nameof(Consumer<TValue>));
                    }
#pragma warning restore CA1513 // 使用 ObjectDisposedException 引发帮助程序

                    preferredAddress = _addressLease == null ? null : _addressLease.Address;
                }

#pragma warning disable CA2000 // 丢失范围之前释放对象
                if (!FailoverConnector.TryOpen(GetFailoverAddressesCopy(), _reconnectRetryCount,
                        _reconnectRetryIntervalMs, true, preferredAddress!,
                        address => OpenTmqConnectionWithDiscovery(address, true), out var connection,
                        out var lease, out var lastException))
                {
                    lock (_reconnectLock)
                    {
                        if (_connection != null && _connection.IsAvailable())
                        {
                            return;
                        }

#pragma warning disable CA1513 // 使用 ObjectDisposedException 引发帮助程序
                        if (IsClosed())
                        {
                            throw new ObjectDisposedException(nameof(Consumer<TValue>));
                        }
#pragma warning restore CA1513 // 使用 ObjectDisposedException 引发帮助程序
                    }

                    var reason = lastException == null
                        ? "websocket connection reconnect failed"
                        : $"websocket connection reconnect failed: {lastException.Message}";
                    throw new TDengineError((int)TDengineError.InternalErrorCode.WS_RECONNECT_FAILED,
                        reason);
                }
#pragma warning restore CA2000 // 丢失范围之前释放对象

                TMQConnection oldConnection = null;
                FailoverAddressLease oldLease = null;
                var needDiscard = false;
                var leaseAssigned = false;
                try
                {
                    lock (_reconnectLock)
                    {
                        if (IsClosed())
                        {
                            needDiscard = true;
                        }
                        else if (_connection != null && _connection.IsAvailable())
                        {
                            needDiscard = true;
                        }

                        if (!needDiscard)
                        {
                            oldConnection = _connection;
                            oldLease = _addressLease;
                            _connection = connection;
                            _addressLease = lease;
                            leaseAssigned = true;
                        }
                    }
                }
                finally
                {
                    if (needDiscard || !leaseAssigned)
                    {
                        connection?.Close();
                        lease?.Dispose();
                    }
                }

                if (needDiscard)
                {
                    return;
                }

                if (oldConnection != null)
                {
                    CloseOrDeferConnectionAndLease(oldConnection, oldLease!);
                }

                return;
            }
        }

        /// <summary>
        /// 阻塞调用，直到有消息可用或达到超时为止。如果在调用期间连接不可用，消费者将尝试重新连接并继续等待消息，直到成功或达到重试限制。
        /// </summary>
        /// <param name="millisecondsTimeout"></param>
        /// <returns></returns>
        public ConsumeResult<TValue> Consume(int millisecondsTimeout)
        {
            ThrowIfClosed();
            AutoCommitIfNeeded();

            try
            {
                return DoConsume(millisecondsTimeout);
            }
            catch (Exception e)
            {
                var currentConnection = _connection;
                if (currentConnection != null && currentConnection.IsAvailable(e))
                {
                    throw;
                }

                ThrowIfClosed();
                Reconnect();
                return DoConsume(millisecondsTimeout);
            }
        }

        private void AutoCommitIfNeeded()
        {
            if (!_autoCommit)
            {
                return;
            }

            TMQConnection commitConnection;
            DateTime now;
            lock (_reconnectLock)
            {
                ThrowIfClosed();
                if (_autoCommitInProgress)
                {
                    return;
                }

                now = DateTime.UtcNow;
                if (now < _nextCommitTime)
                {
                    return;
                }

                _autoCommitInProgress = true;
                commitConnection = GetConnectionOrThrowClosed();
            }

            try
            {
                commitConnection.Commit();
            }
            catch
            {
                // Auto commit is best-effort and should not fail consume calls.
            }
            finally
            {
                lock (_reconnectLock)
                {
                    if (!IsClosed())
                    {
                        var completionTime = DateTime.UtcNow;
                        if (completionTime >= _nextCommitTime)
                        {
                            _nextCommitTime = completionTime.AddMilliseconds(_autoCommitInterval);
                        }
                    }

                    _autoCommitInProgress = false;
                }
            }
        }

        private ConsumeResult<TValue> DoConsume(int millisecondsTimeout)
        {
            var connection = GetConnectionOrThrowClosed();
            var resp = connection.Poll(millisecondsTimeout, _lastMessageId);
            if (!resp.HaveMessage)
            {
                return null;
            }

            _lastMessageId = resp.MessageId;
            var consumeResult = new ConsumeResult<TValue>(resp.MessageId, resp.Topic, resp.VgroupId, resp.Offset,
                (TMQ_RES)resp.MessageType);
            if (!NeedGetData((TMQ_RES)resp.MessageType)) return null;
            var result = new TMQWSRows(resp, connection, _tz);
            while (result.Read())
            {
                var value = this.valueDeserializer.Deserialize(result, false, null);
                consumeResult.Message.Add(new TmqMessage<TValue> { Value = value, TableName = result.TableName });
            }

            return consumeResult;
        }

        /// <inheritdoc/>
        public List<TopicPartition> Assignment
        {
            get
            {
                var result = new List<TopicPartition>();
                var topics = Subscription();
                foreach (var topic in topics)
                {
                    var connection = GetConnectionOrThrowClosed();
                    var resp = connection.Assignment(topic);
                    foreach (var assignment in resp.Assignment)
                    {
                        result.Add(new TopicPartition(topic, assignment.VGroupId));
                    }
                }

                return result;
            }
        }

        /// <summary>
        /// 获取当前订阅的主题列表
        /// </summary>
        /// <returns>主题列表</returns>
        public List<string> Subscription()
        {
            var connection = GetConnectionOrThrowClosed();
            var resp = connection.Subscription();
            return resp.Topics;
        }

        /// <summary>
        /// 订阅主题列表
        /// </summary>
        /// <param name="topic">主题列表</param>
        public void Subscribe(IEnumerable<string> topic)
        {
            var topics = (List<string>)topic;
            DoSubscribe(topics);
        }

        /// <summary>
        /// 订阅单个主题
        /// </summary>
        /// <param name="topic">主题名称</param>
        public void Subscribe(string topic)
        {
            var topics = new List<string> { topic };
            DoSubscribe(topics);
        }

        private void DoSubscribe(List<string> topics)
        {
            try
            {
                var connection = GetConnectionOrThrowClosed();
                var response = connection.Subscribe(topics, _options, _adapterHA);
                if (_adapterHA && response?.ListInstances is { Length: > 0 })
                {
                    SyncDiscoveredAddresses(response.ListInstances);
                }
                _topics = topics;
            }
            catch (Exception e)
            {
                var currentConnection = _connection;
                if (currentConnection != null && currentConnection.IsAvailable(e))
                {
                    throw;
                }

                ThrowIfClosed();
                Reconnect();
                var newConnection = GetConnectionOrThrowClosed();
                var retryResponse = newConnection.Subscribe(topics, _options, _adapterHA);
                if (_adapterHA && retryResponse?.ListInstances is { Length: > 0 })
                {
                    SyncDiscoveredAddresses(retryResponse.ListInstances);
                }
                _topics = topics;
            }
        }

        /// <summary>
        /// 取消订阅
        /// </summary>
        public void Unsubscribe()
        {
            var connection = GetConnectionOrThrowClosed();
            connection.Unsubscribe();
        }

        /// <summary>
        /// 提交指定消费结果的偏移量
        /// </summary>
        /// <param name="consumerResult">消费结果</param>
        public void Commit(ConsumeResult<TValue> consumerResult)
        {
            var connection = GetConnectionOrThrowClosed();
            connection.CommitOffset(consumerResult.Topic, consumerResult.Partition, consumerResult.Offset);
        }

        /// <summary>
        /// 提交当前偏移量
        /// </summary>
        /// <returns>已提交的主题分区偏移量列表</returns>
        public List<TopicPartitionOffset> Commit()
        {
            var connection = GetConnectionOrThrowClosed();
            connection.Commit();
            return Committed(TimeSpan.Zero);
        }

        /// <summary>
        /// 提交指定的主题分区偏移量列表
        /// </summary>
        /// <param name="tpos">主题分区偏移量列表</param>
        public void Commit(IEnumerable<TopicPartitionOffset> tpos)
        {
            var offsets = new List<TopicPartitionOffset>();
            foreach (var tpo in tpos)
            {
                offsets.Add(tpo);
            }

            lock (_batchCommitLock)
            {
                TMQConnection connection;
                lock (_reconnectLock)
                {
                    connection = GetConnectionOrThrowClosed();
                    _batchCommitInProgress++;
                    _batchCommitConnection = connection;
                }

                try
                {
                    for (var i = 0; i < offsets.Count; i++)
                    {
                        var tpo = offsets[i];
                        connection.CommitOffset(tpo.Topic, tpo.Partition, tpo.Offset);
                    }
                }
                finally
                {
                    EndBatchCommit();
                }
            }
        }

        /// <summary>
        /// 定位到指定的主题分区偏移量
        /// </summary>
        /// <param name="tpo">主题分区偏移量</param>
        public void Seek(TopicPartitionOffset tpo)
        {
            var connection = GetConnectionOrThrowClosed();
            connection.Seek(tpo.Topic, tpo.Partition, tpo.Offset);
        }

        /// <summary>
        /// 获取已提交的偏移量
        /// </summary>
        /// <param name="timeout">超时时间</param>
        /// <returns>已提交的主题分区偏移量列表</returns>
        public List<TopicPartitionOffset> Committed(TimeSpan timeout)
        {
            var assignment = Assignment;
            var args = new List<WSTopicVgroupId>(assignment.Count);
            var result = new List<TopicPartitionOffset>(assignment.Count);
            foreach (var topicPartition in assignment)
            {
                args.Add(new WSTopicVgroupId
                {
                    Topic = topicPartition.Topic,
                    VGroupId = topicPartition.Partition,
                });
            }

            var connection = GetConnectionOrThrowClosed();
            var resp = connection.Committed(args);
            for (int i = 0; i < args.Count; i++)
            {
                result.Add(new TopicPartitionOffset(args[i].Topic, args[i].VGroupId, resp.Committed[i]));
            }

            return result;
        }

        /// <summary>
        /// 获取指定分区的已提交偏移量
        /// </summary>
        /// <param name="partitions">分区列表</param>
        /// <param name="timeout">超时时间</param>
        /// <returns>已提交的主题分区偏移量列表</returns>
        public List<TopicPartitionOffset> Committed(IEnumerable<TopicPartition> partitions, TimeSpan timeout)
        {
            var args = new List<WSTopicVgroupId>();
            var result = new List<TopicPartitionOffset>();
            foreach (var topicPartition in partitions)
            {
                args.Add(new WSTopicVgroupId
                {
                    Topic = topicPartition.Topic,
                    VGroupId = topicPartition.Partition,
                });
            }

            var connection = GetConnectionOrThrowClosed();
            var resp = connection.Committed(args);
            for (int i = 0; i < args.Count; i++)
            {
                result.Add(new TopicPartitionOffset(args[i].Topic, args[i].VGroupId, resp.Committed[i]));
            }

            return result;
        }

        /// <summary>
        /// 获取指定分区的当前位置
        /// </summary>
        /// <param name="partition">主题分区</param>
        /// <returns>偏移量</returns>
        public Offset Position(TopicPartition partition)
        {
            var vgid = new List<WSTopicVgroupId>(1)
            {
                new WSTopicVgroupId
                {
                    Topic = partition.Topic,
                    VGroupId = partition.Partition
                }
            };
            var connection = GetConnectionOrThrowClosed();
            var resp = connection.Position(vgid);
            return resp.Position[0];
        }

        /// <inheritdoc/>
        public void Close()
        {
            if (System.Threading.Interlocked.Exchange(ref _closed, 1) == 1)
            {
                return;
            }

            TMQConnection oldConnection;
            FailoverAddressLease oldLease;

            lock (_reconnectLock)
            {
                oldConnection = _connection;
                oldLease = _addressLease;
                _connection = null;
                _addressLease = null;
            }

            CloseOrDeferConnectionAndLease(oldConnection, oldLease);
        }

        private static bool NeedGetData(TMQ_RES type)
        {
            return type == TMQ_RES.TMQ_RES_DATA || type == TMQ_RES.TMQ_RES_METADATA;
        }
    }
}
