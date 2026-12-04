using System.Globalization;
using System.Text;
namespace TORM.TaosData;

/// <summary>
/// TDengine 原生客户端当前版本唯一连接配置。
/// </summary>
public sealed class TdengineConnectionOptions
{
    /// <summary>校验 TDengine 原生协议配置和节点地址。</summary>
    public static void ValidateConnectionString(string connectionString)
    {
        _ = TORM.ConnectionStringValidation.ParseConnectionOptions(connectionString, new HashSet<string>([
            "host", "port", "db", "username", "password", "protocol", "timezone", "connTimeout",
            "readTimeout", "writeTimeout", "token", "useSSL", "enableCompression", "autoReconnect",
            "reconnectRetryCount", "reconnectIntervalMs", "connectionTimezone", "bearerToken", "adapterHA"
        ], StringComparer.OrdinalIgnoreCase));
        var options = TORM.TaosData.TdengineConnectionOptions.Parse(connectionString);
        TORM.ConnectionStringValidation.ValidateHostList(options.Host, "127.0.0.1", allowEndpointPort: true);
        TORM.ConnectionStringValidation.ValidatePort(options.Port, options.Protocol == TORM.TaosData.TdengineProtocol.Native ? 6030 : 6041);
    }

    /// <summary>保留驱动支持的 HA、超时、时区和压缩配置，创建 transport 时原样复用。</summary>
    internal string? SourceConnectionString { get; init; }

    /// <summary>节点地址。</summary>
    public string Host { get; init; } = "127.0.0.1";
    /// <summary>协议端口。</summary>
    public int Port { get; init; }
    /// <summary>目标数据库。</summary>
    public string? Database { get; init; }
    /// <summary>用户名。</summary>
    public string Username { get; init; } = "root";
    /// <summary>密码。</summary>
    public string Password { get; init; } = "taosdata";
    /// <summary>固定协议。</summary>
    public TdengineProtocol Protocol { get; init; }
    /// <summary>是否启用 TLS。</summary>
    public bool UseSsl { get; init; }

    /// <summary>
    /// 解析显式 TDengine 原生客户端连接串。
    /// </summary>
    public static TdengineConnectionOptions Parse(string connectionString)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);
        var values = connectionString.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(segment => segment.Split('=', 2, StringSplitOptions.TrimEntries))
            .ToDictionary(pair => pair[0], pair => pair.Length == 2 ? pair[1] : throw new FormatException($"Invalid TDengine option {pair[0]}."), StringComparer.OrdinalIgnoreCase);
        if (!values.TryGetValue("Protocol", out var protocolText) || !Enum.TryParse<TdengineProtocol>(protocolText, true, out var protocol))
            throw new ArgumentException("TDengine Protocol must be Native or WebSocket.", nameof(connectionString));
        var builder = new TDengine.Driver.ConnectionStringBuilder(connectionString);
        var defaultPort = protocol == TdengineProtocol.Native ? 6030 : 6041;
        var options = new TdengineConnectionOptions
        {
            SourceConnectionString = connectionString,
            Host = builder.Host ?? "127.0.0.1",
            Port = builder.Port == 0 ? defaultPort : builder.Port,
            Database = string.IsNullOrWhiteSpace(builder.Database) ? null : builder.Database,
            Username = builder.Username ?? "root",
            Password = builder.Password ?? "taosdata",
            Protocol = protocol,
            UseSsl = builder.UseSSL
        };
        options.Validate();
        return options;
    }

    /// <summary>按调用预算收紧 WebSocket 传输超时，保留更短配置、认证、HA、时区及未修改选项。</summary>
    public static TdengineConnectionOptions Parse(string connectionString, TimeSpan timeout)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(timeout, TimeSpan.Zero);
        var options = Parse(connectionString);
        if (options.Protocol != TdengineProtocol.WebSocket) return options;
        var builder = new TDengine.Driver.ConnectionStringBuilder(connectionString);
        var connectTimeout = builder.ConnTimeout == TimeSpan.Zero ? TimeSpan.FromMinutes(1) : builder.ConnTimeout;
        var writeTimeout = builder.WriteTimeout == TimeSpan.Zero ? TimeSpan.FromSeconds(10) : builder.WriteTimeout;
        builder.ConnTimeout = connectTimeout > TimeSpan.Zero && connectTimeout < timeout ? connectTimeout : timeout;
        if (builder.ReadTimeout <= TimeSpan.Zero || builder.ReadTimeout > timeout)
            builder.ReadTimeout = timeout;
        builder.WriteTimeout = writeTimeout > TimeSpan.Zero && writeTimeout < timeout ? writeTimeout : timeout;
        var bounded = new StringBuilder(connectionString.Length + 96);
        foreach (var segment in connectionString.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var key = segment.AsSpan(0, segment.IndexOf('=')).Trim();
            if (key.Equals("connTimeout", StringComparison.OrdinalIgnoreCase)
                || key.Equals("readTimeout", StringComparison.OrdinalIgnoreCase)
                || key.Equals("writeTimeout", StringComparison.OrdinalIgnoreCase))
                continue;
            bounded.Append(segment).Append(';');
        }
        bounded.Append("connTimeout=").Append(builder.ConnTimeout.ToString("c", CultureInfo.InvariantCulture))
            .Append(";readTimeout=").Append(builder.ReadTimeout.ToString("c", CultureInfo.InvariantCulture))
            .Append(";writeTimeout=").Append(builder.WriteTimeout.ToString("c", CultureInfo.InvariantCulture));
        return TdengineConnectionOptions.Parse(bounded.ToString());
    }

    /// <summary>
    /// 校验协议、节点和端口边界。
    /// </summary>
    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Host) || Host.Any(char.IsControl)) throw new ArgumentException("TDengine Host is required.", nameof(Host));
        if (Port is < 1 or > 65535) throw new ArgumentOutOfRangeException(nameof(Port), Port, "TDengine Port must be between 1 and 65535.");
        if (string.IsNullOrWhiteSpace(Username)) throw new ArgumentException("TDengine Username is required.", nameof(Username));
    }

    /// <summary>
    /// 创建保留原连接串高级选项的底层驱动配置。
    /// </summary>
    internal TDengine.Driver.ConnectionStringBuilder CreateDriverBuilder()
    {
        var builder = new TDengine.Driver.ConnectionStringBuilder(SourceConnectionString ?? string.Empty)
        {
            Host = Host,
            Port = Port,
            Database = Database ?? string.Empty,
            Username = Username,
            Password = Password,
            Protocol = Protocol == TdengineProtocol.Native ? TDengine.Driver.TDengineConstant.ProtocolNative : TDengine.Driver.TDengineConstant.ProtocolWebSocket,
            UseSSL = UseSsl
        };
        return builder;
    }

    /// <summary>
    /// 生成不包含认证信息的诊断文本。
    /// </summary>
    public override string ToString() => $"{Protocol}://{Host}:{Port}/{Database};UseSSL={UseSsl}";
}
