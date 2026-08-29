using System.Collections;
using System.Collections.ObjectModel;
using System.Data.Common;

namespace TDengine.Driver
{
    /// <summary>
    /// TDengine连接字符串构建器
    /// </summary>
    public class ConnectionStringBuilder : DbConnectionStringBuilder
    {
        private const string HostKey = "host";
        private const string PortKey = "port";
        private const string DatabaseKey = "db";
        private const string UsernameKey = "username";
        private const string PasswordKey = "password";
        private const string ProtocolKey = "protocol";
        private const string TimezoneKey = "timezone";
        private const string ConnTimeoutKey = "connTimeout";
        private const string ReadTimeoutKey = "readTimeout";
        private const string WriteTimeoutKey = "writeTimeout";
        private const string TokenKey = "token";
        private const string UseSSLKey = "useSSL";
        private const string EnableCompressionKey = "enableCompression";
        private const string AutoReconnectKey = "autoReconnect";
        private const string ReconnectRetryCountKey = "reconnectRetryCount";
        private const string ReconnectIntervalMsKey = "reconnectIntervalMs";
        private const string ConnectionTimezoneKey = "connectionTimezone";
        private const string BearerTokenKey = "bearerToken";
        private const string AdapterHAKey = "adapterHA";


        /// <summary>
        /// 连接字符串键枚举
        /// </summary>
        private enum KeysEnum
        {
            /// <summary>
            /// 主机
            /// </summary>
            Host,
            /// <summary>
            /// 端口
            /// </summary>
            Port,
            /// <summary>
            /// 数据库
            /// </summary>
            Database,
            /// <summary>
            /// 用户名
            /// </summary>
            Username,
            /// <summary>
            /// 密码
            /// </summary>
            Password,
            /// <summary>
            /// 协议
            /// </summary>
            Protocol,
            /// <summary>
            /// 时区
            /// </summary>
            Timezone,
            /// <summary>
            /// 连接超时
            /// </summary>
            ConnTimeout,
            /// <summary>
            /// 读取超时
            /// </summary>
            ReadTimeout,
            /// <summary>
            /// 写入超时
            /// </summary>
            WriteTimeout,
            /// <summary>
            /// 令牌
            /// </summary>
            Token,
            /// <summary>
            /// 使用SSL
            /// </summary>
            UseSSL,
            /// <summary>
            /// 启用压缩
            /// </summary>
            EnableCompression,
            /// <summary>
            /// 自动重连
            /// </summary>
            AutoReconnect,
            /// <summary>
            /// 重连重试次数
            /// </summary>
            ReconnectRetryCount,
            /// <summary>
            /// 重连间隔毫秒数
            /// </summary>
            ReconnectIntervalMs,
            /// <summary>
            /// 连接时区
            /// </summary>
            ConnectionTimezone,
            /// <summary>
            /// Bearer令牌
            /// </summary>
            BearerToken,
            /// <summary>
            /// 是否启用taosAdapter高可用实例发现
            /// </summary>
            AdapterHA,
            /// <summary>
            /// 总数
            /// </summary>
            Total
        }

        private string _host = string.Empty;
        private int _port = 0;
        private string _db = string.Empty;
        private string _user = string.Empty;
        private string _password = string.Empty;
        private string _protocol = TDengineConstant.ProtocolNative;
        private TimeZoneInfo _timezone = TimeZoneInfo.Local;
        private TimeSpan _connTimeout = TimeSpan.Zero;
        private TimeSpan _readTimeout = TimeSpan.Zero;
        private TimeSpan _writeTimeout = TimeSpan.Zero;
        private string _token = string.Empty;
        private bool _useSSL = false;
        private bool _enableCompression = false;
        private bool _autoReconnect = false;
        private int _reconnectRetryCount = 3;
        private int _reconnectIntervalMs = 2000;
        private TimeZoneInfo _connectionTimezone = null;
        private string _bearerToken = string.Empty;
        private bool _adapterHA;

#pragma warning disable CA1859 // 尽可能使用具体类型以提高性能
        private static readonly IReadOnlyList<string> KeysList;
        private static readonly IReadOnlyDictionary<string, KeysEnum> KeysDict;
#pragma warning restore CA1859 // 尽可能使用具体类型以提高性能

        static ConnectionStringBuilder()
        {
            var list = new string[(int)KeysEnum.Total];
            list[(int)KeysEnum.Host] = HostKey;
            list[(int)KeysEnum.Port] = PortKey;
            list[(int)KeysEnum.Database] = DatabaseKey;
            list[(int)KeysEnum.Username] = UsernameKey;
            list[(int)KeysEnum.Password] = PasswordKey;
            list[(int)KeysEnum.Protocol] = ProtocolKey;
            list[(int)KeysEnum.Timezone] = TimezoneKey;
            list[(int)KeysEnum.ConnTimeout] = ConnTimeoutKey;
            list[(int)KeysEnum.ReadTimeout] = ReadTimeoutKey;
            list[(int)KeysEnum.WriteTimeout] = WriteTimeoutKey;
            list[(int)KeysEnum.Token] = TokenKey;
            list[(int)KeysEnum.UseSSL] = UseSSLKey;
            list[(int)KeysEnum.EnableCompression] = EnableCompressionKey;
            list[(int)KeysEnum.AutoReconnect] = AutoReconnectKey;
            list[(int)KeysEnum.ReconnectRetryCount] = ReconnectRetryCountKey;
            list[(int)KeysEnum.ReconnectIntervalMs] = ReconnectIntervalMsKey;
            list[(int)KeysEnum.ConnectionTimezone] = ConnectionTimezoneKey;
            list[(int)KeysEnum.BearerToken] = BearerTokenKey;
            list[(int)KeysEnum.AdapterHA] = AdapterHAKey;
            KeysList = list;

            KeysDict = new Dictionary<string, KeysEnum>((int)KeysEnum.Total, StringComparer.OrdinalIgnoreCase)
            {
                [HostKey] = KeysEnum.Host,
                [PortKey] = KeysEnum.Port,
                [DatabaseKey] = KeysEnum.Database,
                [UsernameKey] = KeysEnum.Username,
                [PasswordKey] = KeysEnum.Password,
                [ProtocolKey] = KeysEnum.Protocol,
                [TimezoneKey] = KeysEnum.Timezone,
                [ConnTimeoutKey] = KeysEnum.ConnTimeout,
                [ReadTimeoutKey] = KeysEnum.ReadTimeout,
                [WriteTimeoutKey] = KeysEnum.WriteTimeout,
                [TokenKey] = KeysEnum.Token,
                [UseSSLKey] = KeysEnum.UseSSL,
                [EnableCompressionKey] = KeysEnum.EnableCompression,
                [AutoReconnectKey] = KeysEnum.AutoReconnect,
                [ReconnectRetryCountKey] = KeysEnum.ReconnectRetryCount,
                [ReconnectIntervalMsKey] = KeysEnum.ReconnectIntervalMs,
                [ConnectionTimezoneKey] = KeysEnum.ConnectionTimezone,
                [BearerTokenKey] = KeysEnum.BearerToken,
                [AdapterHAKey] = KeysEnum.AdapterHA,
            };
        }

        /// <summary>
        /// 构造函数
        /// </summary>
        /// <param name="connectionString">连接字符串</param>
        public ConnectionStringBuilder(string connectionString)
        {
            ConnectionString = connectionString;
            if (!string.IsNullOrWhiteSpace(connectionString))
            {
#pragma warning disable CA1861 // 不要将常量数组作为参数
                string[] queries = connectionString.Split(new char[] { ';' }, StringSplitOptions.RemoveEmptyEntries);
                // timezone and connectionTimezone can not be set in connection string
                bool hasTimezone = false;
                bool hasConnectionTimezone = false;
                foreach (string query in queries)
                {
                    string[] keyValue = query.Split(new char[] { '=' }, 2);
                    if (keyValue.Length != 2)
                    {
                        throw new ArgumentException($"invalid connection param {query}");
                    }

                    var keyword = keyValue[0].Trim();
                    var value = keyValue[1].Trim();
                    KeysEnum index;
                    var exist = KeysDict.TryGetValue(keyword, out index);
                    if (exist)
                    {
                        switch (index)
                        {
                            case KeysEnum.Host:
                                Host = value;
                                break;
                            case KeysEnum.Port:
                                Port = Convert.ToInt32(value);
                                break;
                            case KeysEnum.Database:
                                Database = value;
                                break;
                            case KeysEnum.Username:
                                Username = value;
                                break;
                            case KeysEnum.Password:
                                Password = value;
                                break;
                            case KeysEnum.Protocol:
                                Protocol = value;
                                break;
                            case KeysEnum.Timezone:
                                Timezone = TimeZoneInfo.FindSystemTimeZoneById(value);
                                hasTimezone = true;
                                break;
                            case KeysEnum.ConnTimeout:
                                ConnTimeout = TimeSpan.Parse(value);
                                break;
                            case KeysEnum.ReadTimeout:
                                ReadTimeout = TimeSpan.Parse(value);
                                break;
                            case KeysEnum.WriteTimeout:
                                WriteTimeout = TimeSpan.Parse(value);
                                break;
                            case KeysEnum.Token:
                                Token = value;
                                break;
                            case KeysEnum.UseSSL:
                                UseSSL = Convert.ToBoolean(value);
                                break;
                            case KeysEnum.EnableCompression:
                                EnableCompression = Convert.ToBoolean(value);
                                break;
                            case KeysEnum.AutoReconnect:
                                AutoReconnect = Convert.ToBoolean(value);
                                break;
                            case KeysEnum.ReconnectRetryCount:
                                ReconnectRetryCount = Convert.ToInt32(value);
                                break;
                            case KeysEnum.ReconnectIntervalMs:
                                ReconnectIntervalMs = Convert.ToInt32(value);
                                break;
                            case KeysEnum.ConnectionTimezone:
                                ConnectionTimezone = TimeZoneInfo.FindSystemTimeZoneById(value);
                                hasConnectionTimezone = true;
                                break;
                            case KeysEnum.BearerToken:
                                BearerToken = value;
                                break;
                            case KeysEnum.AdapterHA:
                                AdapterHA = Convert.ToBoolean(value);
                                break;
                            default:
                                throw new ArgumentOutOfRangeException(nameof(index), index, "get value error");
                        }
                    }
                }
                if (hasConnectionTimezone && hasTimezone)
                {
                    throw new ArgumentException("connectionTimezone and timezone can not be set at the same time");
                }
            }
        }

        /// <summary>
        /// 主机地址
        /// </summary>
        public string Host
        {
            get => _host;
            set => base[HostKey] = _host = value;
        }

        /// <summary>
        /// 端口号
        /// </summary>
        public int Port
        {
            get => _port;
            set
            {
                if (value < 0 || value > ushort.MaxValue)
                {
                    throw new ArgumentException("invalid port value", PortKey);
                }

                base[PortKey] = _port = value;
            }
        }

        /// <summary>
        /// 数据库名称
        /// </summary>
        public string Database
        {
            get => _db;
            set => base[DatabaseKey] = _db = value;
        }

        /// <summary>
        /// 用户名
        /// </summary>
        public string Username
        {
            get => _user;
            set => base[UsernameKey] = _user = value;
        }

        /// <summary>
        /// 密码
        /// </summary>
        public string Password
        {
            get => _password;
            set => base[PasswordKey] = _password = value;
        }

        /// <summary>
        /// 协议类型（Native或WebSocket）
        /// </summary>
        public string Protocol
        {
            get => _protocol;
            set
            {
                if (value != TDengineConstant.ProtocolNative && value != TDengineConstant.ProtocolWebSocket)
                    throw new ArgumentException("invalid protocol value", ProtocolKey);
                base[ProtocolKey] = _protocol = value;
            }
        }


        /// <summary>
        /// 时区
        /// </summary>
        public TimeZoneInfo Timezone
        {
            get => _timezone;
            set
            {
                base[TimezoneKey] = value.Id;
                _timezone = value;
            }
        }

        /// <summary>
        /// 连接超时时间
        /// </summary>
        public TimeSpan ConnTimeout
        {
            get => _connTimeout;
            set
            {
                base[ConnTimeoutKey] = value.ToString();
                _connTimeout = value;
            }
        }

        /// <summary>
        /// 读取超时时间
        /// </summary>
        public TimeSpan ReadTimeout
        {
            get => _readTimeout;
            set
            {
                base[ReadTimeoutKey] = value.ToString();
                _readTimeout = value;
            }
        }

        /// <summary>
        /// 写入超时时间
        /// </summary>
        public TimeSpan WriteTimeout
        {
            get => _writeTimeout;
            set
            {
                base[WriteTimeoutKey] = value.ToString();
                _writeTimeout = value;
            }
        }

        /// <summary>
        /// 认证令牌
        /// </summary>
        public string Token
        {
            get => _token;
            set => base[TokenKey] = _token = value;
        }

        /// <summary>
        /// 是否使用SSL
        /// </summary>
        public bool UseSSL
        {
            get => _useSSL;
            set => base[UseSSLKey] = _useSSL = value;
        }

        /// <summary>
        /// 是否启用压缩
        /// </summary>
        public bool EnableCompression
        {
            get => _enableCompression;
            set => base[EnableCompressionKey] = _enableCompression = value;
        }

        /// <summary>
        /// 是否自动重连
        /// </summary>
        public bool AutoReconnect
        {
            get => _autoReconnect;
            set => base[AutoReconnectKey] = _autoReconnect = value;
        }

        /// <summary>
        /// 重连重试次数
        /// </summary>
        public int ReconnectRetryCount
        {
            get => _reconnectRetryCount;
            set
            {
                if (value < 0)
                    throw new ArgumentException("invalid reconnect retry count value", ReconnectRetryCountKey);
                base[ReconnectRetryCountKey] = _reconnectRetryCount = value;
            }
        }

        /// <summary>
        /// 重连间隔毫秒数
        /// </summary>
        public int ReconnectIntervalMs
        {
            get => _reconnectIntervalMs;
            set
            {
                if (value < 0)
                    throw new ArgumentException("invalid reconnect interval value", ReconnectIntervalMsKey);
                base[ReconnectIntervalMsKey] = _reconnectIntervalMs = value;
            }
        }

        /// <summary>
        /// 连接时区
        /// </summary>
        public TimeZoneInfo ConnectionTimezone
        {
            get => _connectionTimezone;
            set
            {
#if NET6_0_OR_GREATER
                if (!value.HasIanaId)
                    throw new ArgumentException("invalid connection timezone value, only support IANA ID", ConnectionTimezoneKey);
                base[ConnectionTimezoneKey] = value.Id;
                _connectionTimezone = value;
#else
                throw new ArgumentException("ConnectionTimezone is only supported in .NET 6.0 or later and requires IANA ID",
                    ConnectionTimezoneKey);
#endif
            }
        }

        /// <summary>
        /// Bearer令牌
        /// </summary>
        public string BearerToken
        {
            get => _bearerToken;
            set => base[BearerTokenKey] = _bearerToken = value;
        }

        /// <summary>
        /// 是否在WebSocket连接中请求taosAdapter实例列表并启用动态故障转移。
        /// </summary>
        public bool AdapterHA
        {
            get => _adapterHA;
            set => base[AdapterHAKey] = _adapterHA = value;
        }


        /// <summary>
        /// 获取键集合
        /// </summary>
        public override ICollection Keys => new ReadOnlyCollection<string>((string[])KeysList);

        /// <summary>
        /// 获取值集合
        /// </summary>
        public override ICollection Values
        {
            get
            {
                var values = new object[KeysList.Count];
                for (int i = 0; i < KeysList.Count; i++)
                {
                    values[i] = GetAt((KeysEnum)i);
                }

                return new ReadOnlyCollection<object>(values);
            }
        }

        /// <summary>
        /// 根据索引获取值
        /// </summary>
        /// <param name="index">键枚举索引</param>
        /// <returns>值对象</returns>
        private object GetAt(KeysEnum index)
        {
            switch (index)
            {
                case KeysEnum.Host:
                    return Host;
                case KeysEnum.Port:
                    return Port;
                case KeysEnum.Database:
                    return Database;
                case KeysEnum.Username:
                    return Username;
                case KeysEnum.Password:
                    return Password;
                case KeysEnum.Protocol:
                    return Protocol;
                case KeysEnum.Timezone:
                    return Timezone;
                case KeysEnum.ConnTimeout:
                    return ConnTimeout;
                case KeysEnum.ReadTimeout:
                    return ReadTimeout;
                case KeysEnum.WriteTimeout:
                    return WriteTimeout;
                case KeysEnum.Token:
                    return Token;
                case KeysEnum.UseSSL:
                    return UseSSL;
                case KeysEnum.EnableCompression:
                    return EnableCompression;
                case KeysEnum.AutoReconnect:
                    return AutoReconnect;
                case KeysEnum.ReconnectRetryCount:
                    return ReconnectRetryCount;
                case KeysEnum.ReconnectIntervalMs:
                    return ReconnectIntervalMs;
                case KeysEnum.ConnectionTimezone:
                    return ConnectionTimezone;
                case KeysEnum.BearerToken:
                    return BearerToken;
                case KeysEnum.AdapterHA:
                    return AdapterHA;
                default:
                    throw new ArgumentOutOfRangeException(nameof(index), index, "get value error");
            }
        }

        /// <summary>
        /// 尝试获取值
        /// </summary>
        /// <param name="keyword">键名</param>
        /// <param name="value">值对象</param>
        /// <returns>是否成功获取</returns>
        public override bool TryGetValue(string keyword, out object value)
        {
            if (!KeysDict.TryGetValue(keyword, out var index))
            {
                value = null;

                return false;
            }

            value = GetAt(index);

            return true;
        }

        /// <summary>
        /// 重置指定键的值
        /// </summary>
        /// <param name="index">键枚举索引</param>
        private void Reset(KeysEnum index)
        {
            switch (index)
            {
                case KeysEnum.Host:
                    _host = string.Empty;
                    return;
                case KeysEnum.Port:
                    _port = 0;
                    return;
                case KeysEnum.Database:
                    _db = string.Empty;
                    return;
                case KeysEnum.Username:
                    _user = string.Empty;
                    return;
                case KeysEnum.Password:
                    _password = string.Empty;
                    return;
                case KeysEnum.Protocol:
                    _protocol = TDengineConstant.ProtocolNative;
                    return;
                case KeysEnum.Timezone:
                    _timezone = TimeZoneInfo.Local;
                    return;
                case KeysEnum.ConnTimeout:
                    _connTimeout = TimeSpan.Zero;
                    return;
                case KeysEnum.ReadTimeout:
                    _readTimeout = TimeSpan.Zero;
                    return;
                case KeysEnum.WriteTimeout:
                    _writeTimeout = TimeSpan.Zero;
                    return;
                case KeysEnum.Token:
                    _token = string.Empty;
                    return;
                case KeysEnum.UseSSL:
                    _useSSL = false;
                    return;
                case KeysEnum.EnableCompression:
                    _enableCompression = false;
                    return;
                case KeysEnum.AutoReconnect:
                    _autoReconnect = false;
                    return;
                case KeysEnum.ReconnectRetryCount:
                    _reconnectRetryCount = 3;
                    return;
                case KeysEnum.ReconnectIntervalMs:
                    _reconnectIntervalMs = 2000;
                    return;
                case KeysEnum.ConnectionTimezone:
                    _connectionTimezone = null;
                    return;
                case KeysEnum.BearerToken:
                    _bearerToken = string.Empty;
                    return;
                case KeysEnum.AdapterHA:
                    _adapterHA = false;
                    return;
                default:
                    throw new ArgumentOutOfRangeException(nameof(index), index, null);
            }
        }

        /// <summary>
        /// 移除指定键
        /// </summary>
        /// <param name="keyword">键名</param>
        /// <returns>是否成功移除</returns>
        public override bool Remove(string keyword)
        {
            if (!KeysDict.TryGetValue(keyword, out var index)
                || !base.Remove(KeysList[(int)index]))
            {
                return false;
            }

            Reset(index);

            return true;
        }

        /// <summary>
        /// 清除所有键值
        /// </summary>
        public override void Clear()
        {
            base.Clear();

            for (var i = 0; i < KeysList.Count; i++)
            {
                Reset((KeysEnum)i);
            }
        }

        /// <summary>
        /// 设置默认Native连接参数
        /// </summary>
        public void DefaultNative()
        {
            Port = 6030;
            Host = "localhost";
            Protocol = TDengineConstant.ProtocolNative;
        }


        /// <summary>
        /// 设置默认WebSocket连接参数
        /// </summary>
        public void DefaultWebSocket()
        {
            Port = 6041;
            Host = "localhost";
            Protocol = TDengineConstant.ProtocolWebSocket;
        }
        internal IReadOnlyList<FailoverAddress> GetFailoverAddresses()
        {
            var endpoints = new List<FailoverAddress>();
            var deduplicatedCacheKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var hostValue = Host ?? string.Empty;
            var hostSegments = hostValue.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);

            if (hostSegments.Length == 0)
            {
                throw new ArgumentException("host value cannot be empty", HostKey);
            }

            var isMultiHost = hostSegments.Length > 1;
            for (var i = 0; i < hostSegments.Length; i++)
            {
                HostEndpointParser.ParseHostEndpoint(hostSegments[i], HostKey, out var endpointHost,
                    out var endpointPort, allowBareIpv6: !isMultiHost);
                var resolvedPort = ResolvePort(endpointPort);
                var cacheKey = HostEndpointParser.BuildFailoverCacheKey(Protocol, UseSSL, endpointHost, resolvedPort);
                if (!deduplicatedCacheKeys.Add(cacheKey))
                {
                    continue;
                }

                endpoints.Add(new FailoverAddress(endpointHost, resolvedPort, cacheKey));
            }

            if (endpoints.Count == 0)
            {
                throw new ArgumentException("invalid host value", HostKey);
            }

            return endpoints;
        }

        private int ResolvePort(int endpointPort)
        {
            if (endpointPort > 0)
            {
                return endpointPort;
            }

            if (Port > 0)
            {
                return Port;
            }

            if (Protocol != TDengineConstant.ProtocolWebSocket)
            {
                return 0;
            }

            return UseSSL ? 443 : 6041;
        }
        /// <summary>
        /// 获取时区信息
        /// </summary>
        /// <returns>时区信息</returns>
        public TimeZoneInfo GetTimeZone()
        {
            if (ConnectionTimezone != null)
            {
                return ConnectionTimezone;
            }

            return Timezone;
        }

        /// <inheritdoc/>
        public override string ToString()
        {
#pragma warning disable CA2000 // 丢失范围之前释放对象
            var sb = new System.Text.ValueStringBuilder(stackalloc char[256]);
#pragma warning restore CA2000 // 丢失范围之前释放对象

            AppendIfNotEmpty(ref sb, HostKey, _host);
            AppendIf(ref sb, PortKey, _port, _port > 0);
            AppendIfNotEmpty(ref sb, DatabaseKey, _db);
            AppendIfNotEmpty(ref sb, UsernameKey, _user);
            AppendIfNotEmpty(ref sb, PasswordKey, _password);
            AppendIfNotEmpty(ref sb, ProtocolKey, _protocol);

            if (_timezone != null)
                AppendIfNotEmpty(ref sb, TimezoneKey, _timezone.Id);

            AppendIf(ref sb, ConnTimeoutKey, _connTimeout, _connTimeout != TimeSpan.Zero);
            AppendIf(ref sb, ReadTimeoutKey, _readTimeout, _readTimeout != TimeSpan.Zero);
            AppendIf(ref sb, WriteTimeoutKey, _writeTimeout, _writeTimeout != TimeSpan.Zero);

            AppendIfNotEmpty(ref sb, TokenKey, _token);

            AppendIf(ref sb, UseSSLKey, _useSSL, _useSSL);
            AppendIf(ref sb, EnableCompressionKey, _enableCompression, _enableCompression);
            AppendIf(ref sb, AutoReconnectKey, _autoReconnect, _autoReconnect);

            AppendIf(ref sb, ReconnectRetryCountKey, _reconnectRetryCount, _reconnectRetryCount != 3);
            AppendIf(ref sb, ReconnectIntervalMsKey, _reconnectIntervalMs, _reconnectIntervalMs != 2000);

            if (_connectionTimezone != null)
                AppendIfNotEmpty(ref sb, ConnectionTimezoneKey, _connectionTimezone.Id);

            AppendIfNotEmpty(ref sb, BearerTokenKey, _bearerToken);
            AppendIf(ref sb, AdapterHAKey, _adapterHA, _adapterHA);

            if (sb.Length > 0 && sb[sb.Length - 1] == ';')
            {
                sb.Length--;
            }

            return sb.ToString();
        }

        private static void AppendIfNotEmpty(
            ref System.Text.ValueStringBuilder sb,
            string key,
            string value)
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                sb.Append(key);
                sb.Append('=');
                sb.Append(value);
                sb.Append(';');
            }
        }

        private static void AppendIf<T>(
            ref System.Text.ValueStringBuilder sb,
            string key,
            T value,
            bool condition)
        {
            if (condition)
            {
                sb.Append(key);
                sb.Append('=');
                sb.Append(value?.ToString());
                sb.Append(';');
            }
        }
    }
}
