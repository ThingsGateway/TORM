namespace TORM.TaosData;

/// <summary>
/// TDengine 原生客户端当前版本唯一连接配置。
/// </summary>
public sealed class TdengineConnectionOptions
{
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
