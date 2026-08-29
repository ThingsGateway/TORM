using System.Diagnostics;

using TDengine.Driver.Impl.WebSocketMethods;

namespace TDengine.Driver.Client.Websocket
{
    /// <summary>
    /// WebSocket客户端实现
    /// </summary>
    public class WSClient : ITDengineClient
    {
        private volatile Connection _connection;
        private volatile FailoverAddressLease _addressLease;
        private int _disposed;
        private readonly TimeZoneInfo _tz;
        private readonly ConnectionStringBuilder _builder;
        /// <summary>
        /// 当前连接可尝试的种子及动态发现地址。
        /// </summary>
        private List<FailoverAddress> _failoverAddresses;
        private readonly object _reconnectLock = new object();
        /// <summary>
        /// 保护动态故障转移地址列表的同步锁。
        /// </summary>
        private readonly object _addressLock = new object();

        /// <summary>
        /// 是否自动重连
        /// </summary>
        internal bool AutoReconnect => _builder.AutoReconnect;

        /// <summary>
        /// 是否启用taosAdapter高可用实例发现。
        /// </summary>
        internal bool AdapterHA => _builder.AdapterHA;


        /// <summary>
        /// 构造函数
        /// </summary>
        /// <param name="builder">连接字符串构建器</param>
        public WSClient(ConnectionStringBuilder builder)
        {
            Debug.Assert(builder.Protocol == TDengineConstant.ProtocolWebSocket);
            _builder = builder;
            _tz = builder.GetTimeZone();
            var seedAddresses = builder.GetFailoverAddresses();
            IReadOnlyList<FailoverAddress> initialAddresses = seedAddresses;
            if (AdapterHA)
            {
                initialAddresses = AdapterClusterRegistry.ExpandIfKnown(seedAddresses);
            }

            _failoverAddresses = new List<FailoverAddress>(initialAddresses);

            if (!FailoverConnector.TryOpen(GetFailoverAddresses(), 1, 0, false, null,
                    OpenWsConnectionWithDiscovery,
                    out var connection, out var lease, out var lastException))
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
        /// 用于根据连接字符串构建器获取WebSocket连接URL。它会从连接字符串构建器中获取故障转移地址列表，并使用第一个地址来构建URL。如果故障转移地址列表为空，则抛出ArgumentException异常。
        /// </summary>
        /// <param name="builder"></param>
        /// <returns></returns>
        /// <exception cref="ArgumentException"></exception>
        public static string GetUrl(ConnectionStringBuilder builder)
        {
            ArgumentNullException.ThrowIfNull(builder);
            var addresses = builder.GetFailoverAddresses();
            if (addresses.Count == 0)
            {
                throw new ArgumentException("failover addresses is empty", nameof(builder));
            }

            var address = addresses[0];
            return GetUrl(builder, address.Host, address.Port);
        }

        internal static string GetUrl(ConnectionStringBuilder builder, string host, int port)
        {
            var schema = "ws";
            if (builder.UseSSL)
            {
                schema = "wss";
                if (port == 0)
                {
                    port = 443;
                }
            }
            else if (port == 0)
            {
                port = 6041;
            }

            var token = builder.Token;
            var uriBuilder = new UriBuilder
            {
                Scheme = schema,
                Host = host,
                Port = port,
                Path = "/ws"
            };

            if (!string.IsNullOrEmpty(token))
            {
                uriBuilder.Query = $"token={token}";
            }

            return uriBuilder.ToString();
        }

        private Connection CreateConnection(FailoverAddress address)
        {
            return new Connection(GetUrl(_builder, address.Host, address.Port), _builder.Username, _builder.Password,
                _builder.Database, _builder.BearerToken, _builder.ConnTimeout, _builder.ReadTimeout,
                _builder.WriteTimeout, _builder.EnableCompression, _builder.ConnectionTimezone);
        }

        /// <inheritdoc/>
        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) == 1)
            {
                return;
            }

            Connection oldConnection;
            FailoverAddressLease oldLease;

            lock (_reconnectLock)
            {
                oldConnection = _connection;
                oldLease = _addressLease;
                _connection = null;
                _addressLease = null;
            }

            oldConnection?.Close();

            oldLease?.Dispose();
        }

        private bool IsDisposed()
        {
            return Volatile.Read(ref _disposed) == 1;
        }

        private void ThrowIfDisposed()
        {
            ObjectDisposedException.ThrowIf(IsDisposed(), this);
        }

        private Connection OpenWsConnectionWithDiscovery(FailoverAddress address)
        {
            Connection currentConnection = null;
            try
            {
                currentConnection = CreateConnection(address);
                var response = currentConnection.Connect(AdapterHA);
                if (AdapterHA && response?.ListInstances is { Length: > 0 })
                {
                    SyncDiscoveredAddresses(response.ListInstances);
                }

                return currentConnection;
            }
            catch
            {
                if (currentConnection != null)
                {
                    currentConnection.Close();
                }

                throw;
            }
        }

        /// <summary>
        /// 获取当前故障转移地址快照，避免重连期间枚举被并发修改。
        /// </summary>
        /// <returns>故障转移地址快照</returns>
        private IReadOnlyList<FailoverAddress> GetFailoverAddresses()
        {
            lock (_addressLock)
            {
                return _failoverAddresses.ToArray();
            }
        }

        /// <summary>
        /// 合并连接响应中的实例列表，并更新进程级集群发现缓存。
        /// </summary>
        /// <param name="instances">taosAdapter返回的实例端点</param>
        private void SyncDiscoveredAddresses(string[] instances)
        {
            var discovered = AdapterHAHelper.ParseInstances(instances, TDengineConstant.ProtocolWebSocket,
                _builder.UseSSL);
            if (discovered == null)
            {
                return;
            }

            lock (_addressLock)
            {
                var seeds = _builder.GetFailoverAddresses();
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

            AdapterClusterRegistry.RegisterCluster(_builder.GetFailoverAddresses(), GetFailoverAddresses());
        }

        private void Reconnect(bool force = false, Connection old = null)
        {
            if (!AutoReconnect)
            {
                return;
            }

            ThrowIfDisposed();

            while (true)
            {
                FailoverAddress preferredAddress;
                lock (_reconnectLock)
                {
                    if (_connection != null && _connection.IsAvailable()) // connection is available, no need to reconnect
                    {
                        if (!force)
                        {
                            return;
                        }

                        if (old != null && _connection != old)
                        {
                            return; // another thread has reconnected
                        }
                    }

                    ObjectDisposedException.ThrowIf(IsDisposed(), this);

                    preferredAddress = _addressLease == null ? null : _addressLease.Address;
                }

#pragma warning disable CA2000 // 丢失范围之前释放对象
                if (!FailoverConnector.TryOpen(GetFailoverAddresses(), _builder.ReconnectRetryCount,
                        _builder.ReconnectIntervalMs, true, preferredAddress!, OpenWsConnectionWithDiscovery,
                        out var connection, out var lease, out var lastException))
                {
                    lock (_reconnectLock)
                    {
                        if (_connection != null && _connection.IsAvailable())
                        {
                            if (!force || (old != null && _connection != old))
                            {
                                return;
                            }
                        }

                        ObjectDisposedException.ThrowIf(IsDisposed(), this);
                    }

                    var reason = lastException == null
                        ? "websocket connection reconnect failed"
                        : $"websocket connection reconnect failed: {lastException.Message}";
                    throw new TDengineError((int)TDengineError.InternalErrorCode.WS_RECONNECT_FAILED, reason);
                }
#pragma warning restore CA2000 // 丢失范围之前释放对象

                Connection oldConnection = null;
                FailoverAddressLease oldLease = null;
                var needDiscard = false;
                var leaseAssigned = false;
                try
                {
                    lock (_reconnectLock)
                    {
                        if (IsDisposed())
                        {
                            needDiscard = true;
                        }
                        else if (_connection != null && _connection.IsAvailable())
                        {
                            if (!force || (old != null && _connection != old))
                            {
                                needDiscard = true;
                            }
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
                    oldConnection.Close();
                }

                if (oldLease != null)
                {
                    oldLease.Dispose();
                }

                return;
            }
        }


        /// <inheritdoc/>
        public IRows Query(string query)
        {
            return Query(query, ReqId.GetReqId());
        }

        /// <inheritdoc/>
        public IRows Query(string query, long reqId)
        {
            try
            {
                return DoQuery(query, reqId);
            }
            catch (Exception e)
            {
                var currentConnection = _connection;
                if (currentConnection != null && currentConnection.IsAvailable(e))
                {
                    throw;
                }

                ThrowIfDisposed();
                Reconnect();
                return DoQuery(query, reqId);
            }
        }

        private IRows DoQuery(string query, long reqId)
        {
            var connection = _connection;
            ObjectDisposedException.ThrowIf(connection == null, this);

            var resp = connection.BinaryQuery(query, (ulong)reqId);
            if (resp.IsUpdate)
            {
                return new WSRows(resp.AffectedRows);
            }

            return new WSRows(resp.ResultId, resp, connection, _tz);
        }

        /// <inheritdoc/>
        public long Exec(string query)
        {
            return Exec(query, ReqId.GetReqId());
        }

        /// <inheritdoc/>
        public long Exec(string query, long reqId)
        {
            try
            {
                return DoExec(query, reqId);
            }
            catch (Exception e)
            {
                var currentConnection = _connection;
                if (currentConnection != null && currentConnection.IsAvailable(e))
                {
                    throw;
                }

                ThrowIfDisposed();
                Reconnect();
                return DoExec(query, reqId);
            }
        }

        private long DoExec(string query, long reqId)
        {
            var connection = _connection;
            ObjectDisposedException.ThrowIf(connection == null, this);

            var resp = connection.BinaryQuery(query, (ulong)reqId);
            if (!resp.IsUpdate)
            {
                connection.FreeResult(resp.ResultId);
            }

            return resp.AffectedRows;
        }

        /// <inheritdoc/>
        public void SchemalessInsert(string[] lines, TDengineSchemalessProtocol protocol,
            TDengineSchemalessPrecision precision,
            int ttl, long reqId)
        {
            try
            {
                DoSchemalessInsert(lines, protocol, precision, ttl, reqId);
            }
            catch (Exception e)
            {
                var currentConnection = _connection;
                if (currentConnection != null && currentConnection.IsAvailable(e))
                {
                    throw;
                }

                ThrowIfDisposed();
                Reconnect();
                DoSchemalessInsert(lines, protocol, precision, ttl, reqId);
            }
        }

        private void DoSchemalessInsert(string[] lines, TDengineSchemalessProtocol protocol,
            TDengineSchemalessPrecision precision,
            int ttl, long reqId)
        {
            var line = string.Join("\n", lines);
            var connection = _connection;
            ObjectDisposedException.ThrowIf(connection == null, this);

            connection.SchemalessInsert(line, protocol, precision, ttl, reqId);
        }

        /// <inheritdoc/>
        public bool ConnectionAvailable()
        {
            var connection = _connection;
            return connection != null && connection.IsAvailable();
        }

        /// <inheritdoc/>
        public Connection TryReconnectOrGetConnection(Connection old)
        {
            ThrowIfDisposed();
            var currentConnection = _connection;
            // first check if the current connection is available
            if (currentConnection != old && currentConnection != null && currentConnection.IsAvailable())
            {
                return currentConnection;
            }

            // force reconnect, new connection must not be old one.
            Reconnect(true, old);
            currentConnection = _connection;
            if (currentConnection != null && currentConnection.IsAvailable())
            {
                return currentConnection;
            }

            throw new TDengineError((int)TDengineError.InternalErrorCode.WS_RECONNECT_FAILED,
                "websocket connection reconnect failed");
        }
    }
}
