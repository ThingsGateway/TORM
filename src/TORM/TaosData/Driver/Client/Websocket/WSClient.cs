using System.Diagnostics;
using TDengine.Driver.Impl.WebSocketMethods;

namespace TDengine.Driver.Client.Websocket
{
    /// <summary>
    /// WebSocket客户端实现
    /// </summary>
    public class WSClient : ITDengineClient
    {
        private Connection _connection;
        private readonly TimeZoneInfo _tz;
        private readonly ConnectionStringBuilder _builder;
        private readonly object _reconnectLock = new object();

        /// <summary>
        /// 是否自动重连
        /// </summary>
        internal bool AutoReconnect => _builder.AutoReconnect;


        /// <summary>
        /// 构造函数
        /// </summary>
        /// <param name="builder">连接字符串构建器</param>
        public WSClient(ConnectionStringBuilder builder)
        {
            Debug.Assert(builder.Protocol == TDengineConstant.ProtocolWebSocket);
            _tz = builder.GetTimeZone();
            _connection = new Connection(GetUrl(builder), builder.Username, builder.Password,
                builder.Database, builder.BearerToken, builder.ConnTimeout, builder.ReadTimeout, builder.WriteTimeout,
                builder.EnableCompression, builder.ConnectionTimezone);

            _connection.Connect();
            _builder = builder;
        }

        /// <summary>
        /// 获取WebSocket URL
        /// </summary>
        /// <param name="builder">连接字符串构建器</param>
        /// <returns>URL字符串</returns>
        public static string GetUrl(ConnectionStringBuilder builder)
        {
            var schema = "ws";
            var port = builder.Port;
            if (builder.UseSSL)
            {
                schema = "wss";
                if (builder.Port == 0)
                {
                    port = 443;
                }
            }
            else
            {
                if (builder.Port == 0)
                {
                    port = 6041;
                }
            }

            var token = builder.Token;
            var uriBuilder = new UriBuilder
            {
                Scheme = schema,
                Host = builder.Host,
                Port = port,
                Path = "/ws"
            };

            if (!string.IsNullOrEmpty(token))
            {
                uriBuilder.Query = $"token={token}";
            }

            return uriBuilder.ToString();
        }

        /// <summary>
        /// 释放资源
        /// </summary>
        public void Dispose()
        {
            if (_connection != null)
            {
                _connection.Close();
                _connection = null;
            }
        }

        /// <summary>
        /// 重连
        /// </summary>
        /// <param name="force">是否强制重连</param>
        /// <param name="old">旧连接</param>
        private void Reconnect(bool force = false, Connection old = null)
        {
            if (!AutoReconnect)
                return;
            lock (_reconnectLock)
            {
                if (_connection != null && _connection.IsAvailable()) // connection is available, no need to reconnect
                {
                    if (!force) return;
                    if (old != null && _connection != old) return; // another thread has reconnected
                }

                Connection connection = null;
                for (int i = 0; i < _builder.ReconnectRetryCount; i++)
                {
                    try
                    {
                        // sleep
                        System.Threading.Thread.Sleep(_builder.ReconnectIntervalMs);
                        connection = new Connection(GetUrl(_builder), _builder.Username, _builder.Password,
                            _builder.Database, _builder.BearerToken, _builder.ConnTimeout, _builder.ReadTimeout,
                            _builder.WriteTimeout,
                            _builder.EnableCompression, _builder.ConnectionTimezone);
                        connection.Connect();
                        break;
                    }
                    catch
                    {
                        if (connection != null)
                        {
                            connection.Close();
                            connection = null;
                        }
                    }
                }

                if (connection == null)
                {
                    throw new TDengineError((int)TDengineError.InternalErrorCode.WS_RECONNECT_FAILED,
                        "websocket connection reconnect failed");
                }

                if (_connection != null)
                {
                    _connection.Close();
                }

                _connection = connection;
            }
        }


        /// <summary>
        /// 执行查询
        /// </summary>
        /// <param name="query">查询语句</param>
        /// <returns>数据行接口</returns>
        public IRows Query(string query)
        {
            return Query(query, ReqId.GetReqId());
        }

        /// <summary>
        /// 执行查询
        /// </summary>
        /// <param name="query">查询语句</param>
        /// <param name="reqId">请求ID</param>
        /// <returns>数据行接口</returns>
        public IRows Query(string query, long reqId)
        {
            try
            {
                return DoQuery(query, reqId);
            }
            catch (Exception e)
            {
                if (_connection.IsAvailable(e))
                {
                    throw;
                }

                Reconnect();
                return DoQuery(query, reqId);
            }
        }

        private WSRows DoQuery(string query, long reqId)
        {
            var connection = _connection;
            var resp = connection.BinaryQuery(query, (ulong)reqId);
            if (resp.IsUpdate)
            {
                return new WSRows(resp.AffectedRows);
            }

            return new WSRows(resp.ResultId, resp, connection, _tz);
        }

        /// <summary>
        /// 执行SQL语句
        /// </summary>
        /// <param name="query">SQL语句</param>
        /// <returns>影响行数</returns>
        public long Exec(string query)
        {
            return Exec(query, ReqId.GetReqId());
        }

        /// <summary>
        /// 执行SQL语句
        /// </summary>
        /// <param name="query">SQL语句</param>
        /// <param name="reqId">请求ID</param>
        /// <returns>影响行数</returns>
        public long Exec(string query, long reqId)
        {
            try
            {
                return DoExec(query, reqId);
            }
            catch (Exception e)
            {
                if (_connection.IsAvailable(e))
                {
                    throw;
                }

                Reconnect();
                return DoExec(query, reqId);
            }
        }

        private long DoExec(string query, long reqId)
        {
            var resp = _connection.BinaryQuery(query, (ulong)reqId);
            if (!resp.IsUpdate)
            {
                _connection.FreeResult(resp.ResultId);
            }

            return resp.AffectedRows;
        }

        /// <summary>
        /// 无模式插入
        /// </summary>
        /// <param name="lines">数据行</param>
        /// <param name="protocol">协议类型</param>
        /// <param name="precision">精度</param>
        /// <param name="ttl">TTL</param>
        /// <param name="reqId">请求ID</param>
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
                if (_connection.IsAvailable(e))
                {
                    throw;
                }

                Reconnect();
                DoSchemalessInsert(lines, protocol, precision, ttl, reqId);
            }
        }

        private void DoSchemalessInsert(string[] lines, TDengineSchemalessProtocol protocol,
            TDengineSchemalessPrecision precision,
            int ttl, long reqId)
        {
            var line = string.Join("\n", lines);
            _connection.SchemalessInsert(line, protocol, precision, ttl, reqId);
        }

        /// <summary>
        /// 检查连接是否可用
        /// </summary>
        /// <returns>是否可用</returns>
        public bool ConnectionAvailable()
        {
            var connection = _connection;
            return connection != null && connection.IsAvailable();
        }

        /// <summary>
        /// 尝试重连或获取连接
        /// </summary>
        /// <param name="old">旧连接</param>
        /// <returns>当前连接</returns>
        public Connection TryReconnectOrGetConnection(Connection old)
        {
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