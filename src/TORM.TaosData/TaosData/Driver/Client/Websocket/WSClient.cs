using System.Diagnostics;

using TDengine.Driver.Impl.WebSocketMethods;
using TDengine.Driver.Impl.WebSocketMethods.Protocol;

namespace TDengine.Driver.Client.Websocket
{
    /// <summary>
    /// WebSocket客户端实现
    /// </summary>
    public class WSClient : ITDengineClient
    {
        private volatile Connection? _connection;
        private FailoverAddressLease? _addressLease;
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
            : this(builder, builder.GetFailoverAddresses())
        {
            BaseConnection.RunSync(OpenInitialConnectionAsync(CancellationToken.None));
        }

        /// <summary>保存首次建连和后续重连共同使用的配置及初始地址。</summary>
        private WSClient(ConnectionStringBuilder builder, IReadOnlyList<FailoverAddress> seedAddresses)
        {
            Debug.Assert(builder.Protocol == TDengineConstant.ProtocolWebSocket);
            _builder = builder;
            _tz = builder.GetTimeZone();
            IReadOnlyList<FailoverAddress> initialAddresses = seedAddresses;
            if (AdapterHA)
            {
                initialAddresses = AdapterClusterRegistry.ExpandIfKnown(seedAddresses);
            }

            _failoverAddresses = new List<FailoverAddress>(initialAddresses);
        }

        /// <summary>完成首次握手和登录后交付可用的 WebSocket 客户端。</summary>
        internal static async Task<WSClient> OpenAsync(ConnectionStringBuilder builder, CancellationToken cancellationToken)
        {
            var client = new WSClient(builder, builder.GetFailoverAddresses());
            await client.OpenInitialConnectionAsync(cancellationToken).ConfigureAwait(false);
            return client;
        }

        /// <summary>取得首次连接及其地址租约，并保留最终失败原因。</summary>
        private async Task OpenInitialConnectionAsync(CancellationToken cancellationToken)
        {
            var (connection, lease, error) = await FailoverConnector.TryOpenAsync(GetFailoverAddresses(), 1, 0, false, null,
                OpenWsConnectionWithDiscoveryAsync, cancellationToken).ConfigureAwait(false);
            if (connection == null)
            {
                if (error != null)
                    System.Runtime.ExceptionServices.ExceptionDispatchInfo.Throw(error);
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

        /// <inheritdoc/>
        public void Dispose() => BaseConnection.RunSync(CloseAsync());

        /// <summary>停止连接发布，关闭当前套接字并归还其地址租约。</summary>
        internal async Task CloseAsync()
        {
            if (Interlocked.Exchange(ref _disposed, 1) == 1)
            {
                return;
            }

            Connection? oldConnection;
            FailoverAddressLease? oldLease;

            lock (_reconnectLock)
            {
                oldConnection = _connection;
                oldLease = _addressLease;
                _connection = null;
                _addressLease = null;
            }

            await ReleaseConnectionAsync(oldConnection, oldLease).ConfigureAwait(false);
        }

        private bool IsDisposed()
        {
            return Volatile.Read(ref _disposed) == 1;
        }

        private void ThrowIfDisposed()
        {
            ObjectDisposedException.ThrowIf(IsDisposed(), this);
        }

        /// <summary>登录一个候选地址，失败时由当前尝试关闭尚未交付的套接字。</summary>
        private async Task<Connection> OpenWsConnectionWithDiscoveryAsync(FailoverAddress address, CancellationToken cancellationToken)
        {
            var currentConnection = new Connection(_builder.Username, _builder.Password, _builder.Database,
                _builder.BearerToken, _builder.ConnTimeout, _builder.ReadTimeout, _builder.WriteTimeout,
                _builder.EnableCompression, _builder.ConnectionTimezone);
            try
            {
                var url = GetUrl(_builder, address.Host, address.Port);
                var response = await currentConnection.ConnectAsync(url, AdapterHA, cancellationToken).ConfigureAwait(false);
                cancellationToken.ThrowIfCancellationRequested();
                if (AdapterHA && response?.ListInstances is { Length: > 0 })
                {
                    SyncDiscoveredAddresses(response.ListInstances);
                }

                return currentConnection;
            }
            catch
            {
                await currentConnection.CloseAsync().ConfigureAwait(false);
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
            => BaseConnection.RunSync(ReconnectAsync(CancellationToken.None, force, old));

        /// <summary>尝试按原地址和重试预算重连，只有胜出的连接能替换当前地址租约。</summary>
        private async Task ReconnectAsync(CancellationToken cancellationToken, bool force = false, Connection? old = null)
        {
            if (!AutoReconnect)
                return;

            FailoverAddress? preferredAddress;
            lock (_reconnectLock)
            {
                ThrowIfDisposed();
                if (HasReplacementConnection(force, old))
                    return;
                preferredAddress = _addressLease?.Address;
            }

            var (connection, lease, error) = await FailoverConnector.TryOpenAsync(GetFailoverAddresses(), _builder.ReconnectRetryCount,
                _builder.ReconnectIntervalMs, true, preferredAddress, OpenWsConnectionWithDiscoveryAsync, cancellationToken).ConfigureAwait(false);
            if (connection == null)
            {
                lock (_reconnectLock)
                {
                    ThrowIfDisposed();
                    if (HasReplacementConnection(force, old))
                        return;
                }
                var reason = error == null
                    ? "websocket connection reconnect failed"
                    : $"websocket connection reconnect failed: {error.Message}";
                throw new TDengineError((int)TDengineError.InternalErrorCode.WS_RECONNECT_FAILED, reason);
            }

            lock (_reconnectLock)
            {
                if (!cancellationToken.IsCancellationRequested && !IsDisposed() && !HasReplacementConnection(force, old))
                {
                    (connection, _connection) = (_connection, connection);
                    (lease, _addressLease) = (_addressLease, lease);
                }
            }

            await ReleaseConnectionAsync(connection, lease).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
        }

        /// <summary>在重连锁内判断当前连接是否已经满足本次重连条件。</summary>
        private bool HasReplacementConnection(bool force, Connection? old)
        {
            var connection = _connection;
            return connection?.IsAvailable() == true && (!force || (old != null && connection != old));
        }

        /// <summary>释放套接字及其地址租约，确保地址计数在关闭失败时也归还。</summary>
        private static async Task ReleaseConnectionAsync(Connection? connection, FailoverAddressLease? lease)
        {
            try
            {
                if (connection != null)
                    await connection.CloseAsync().ConfigureAwait(false);
            }
            finally
            {
                lease?.Dispose();
            }
        }


        /// <inheritdoc/>
        public IRows Query(string query)
        {
            return Query(query, ReqId.GetReqId());
        }

        /// <inheritdoc/>
        public IRows Query(string query, long reqId)
            => BaseConnection.RunSync(QueryAsync(query, reqId, CancellationToken.None));

        /// <summary>以发出查询的连接拥有结果，后续取块和释放始终使用同一连接。</summary>
        internal async Task<IRows> QueryAsync(string query, long reqId, CancellationToken cancellationToken)
        {
            var (connection, resp) = await ExecuteQueryAsync(query, reqId, cancellationToken).ConfigureAwait(false);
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
            => BaseConnection.RunSync(ExecAsync(query, reqId, CancellationToken.None));

        /// <summary>提交 SQL 并等待影响行数；如服务器返回结果集则先完成释放。</summary>
        internal async Task<long> ExecAsync(string query, long reqId, CancellationToken cancellationToken)
        {
            var (connection, resp) = await ExecuteQueryAsync(query, reqId, cancellationToken).ConfigureAwait(false);
            if (!resp.IsUpdate)
                await connection.FreeResultAsync(resp.ResultId).ConfigureAwait(false);
            return resp.AffectedRows;
        }

        /// <summary>连接失效时按既有规则重试一次；调用取消后丢弃可能仍持有查询结果的会话。</summary>
        private async Task<(Connection Connection, WSQueryResp Response)> ExecuteQueryAsync(
            string query, long reqId, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var connection = _connection;
            ObjectDisposedException.ThrowIf(connection == null, this);

            try
            {
                try
                {
                    var response = await connection.BinaryQueryAsync(query, (ulong)reqId, cancellationToken).ConfigureAwait(false);
                    return (connection, response);
                }
                catch (Exception error) when (!cancellationToken.IsCancellationRequested && !connection.IsAvailable(error))
                {
                    await ReconnectAsync(cancellationToken).ConfigureAwait(false);
                    connection = _connection;
                    ObjectDisposedException.ThrowIf(connection == null, this);
                    var response = await connection.BinaryQueryAsync(query, (ulong)reqId, cancellationToken).ConfigureAwait(false);
                    return (connection, response);
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                if (connection != null)
                    await connection.CloseAsync().ConfigureAwait(false);
                throw;
            }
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
