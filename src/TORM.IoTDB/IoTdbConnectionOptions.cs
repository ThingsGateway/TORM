using System.Globalization;

namespace TORM.IoTDB;

/// <summary>
/// IoTDB Native API 连接池和模型配置。
/// </summary>
public sealed class IoTdbConnectionOptions
{
    /// <summary>校验 IoTDB Native 模型、节点地址和端口。</summary>
    public static void ValidateConnectionString(string connectionString)
    {
        var options = TORM.IoTDB.IoTdbConnectionOptions.Parse(connectionString);
        TORM.ConnectionStringValidation.ValidateHostList(options.DataSource, "127.0.0.1");
        foreach (var node in options.NodeUrls)
            TORM.ConnectionStringValidation.ValidateHostEndpoint(node, "127.0.0.1", allowEndpointPort: true);
        TORM.ConnectionStringValidation.ValidatePort(options.Port, 6667);
    }

    /// <summary>当前版本允许的唯一连接键集合。</summary>
    private static readonly HashSet<string> s_allowedKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "DataSource", "Port", "Username", "Password", "Model", "RootPath", "Database", "PoolSize", "FetchSize",
        "Compression", "ZoneId", "ConnectionTimeoutInMs", "PoolWaitTimeoutInMs", "UseSSL", "CertificatePath", "NodeUrls"
    };

    /// <summary>IoTDB 节点地址。</summary>
    public string DataSource { get; init; } = "127.0.0.1";

    /// <summary>IoTDB RPC 端口。</summary>
    public int Port { get; init; } = 6667;

    /// <summary>认证用户名。</summary>
    public string Username { get; init; } = "root";

    /// <summary>认证密码。</summary>
    public string Password { get; init; } = "root";

    /// <summary>Native API 使用的树模型或表模型。</summary>
    public IoTdbModel Model { get; init; }

    /// <summary>树模型默认根路径。</summary>
    public string? RootPath { get; init; }

    /// <summary>表模型默认数据库名。</summary>
    public string? Database { get; init; }

    /// <summary>连接池大小。</summary>
    public int PoolSize { get; init; } = 8;

    /// <summary>查询抓取行数。</summary>
    public int FetchSize { get; init; } = 1024;

    /// <summary>是否启用 RPC 压缩。</summary>
    public bool Compression { get; init; }

    /// <summary>服务端时区标识。</summary>
    public string ZoneId { get; init; } = "UTC";

    /// <summary>连接建立超时时间，单位毫秒。</summary>
    public int ConnectionTimeoutInMs { get; init; } = 5000;

    /// <summary>连接池等待超时时间，单位毫秒。</summary>
    public int PoolWaitTimeoutInMs { get; init; } = 10000;

    /// <summary>是否启用 TLS。</summary>
    public bool UseSsl { get; init; }

    /// <summary>官方 Native 客户端传给 Thrift 的客户端证书文件路径，不代替服务端 CA 的系统信任。</summary>
    public string? CertificatePath { get; init; }

    /// <summary>可选节点地址列表。</summary>
    public IReadOnlyList<string> NodeUrls { get; init; } = [];

    /// <summary>
    /// 从当前版本唯一连接串格式解析连接选项。
    /// </summary>
    /// <param name="connectionString">以分号分隔的键值连接串。</param>
    /// <returns>经过模型和边界校验的连接选项。</returns>
    public static IoTdbConnectionOptions Parse(string connectionString)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var segment in connectionString.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var separator = segment.IndexOf('=');
            if (separator <= 0)
                throw new FormatException($"IoTDB connection option '{segment}' must use key=value format.");
            var key = segment[..separator].Trim();
            if (!s_allowedKeys.Contains(key))
                throw new ArgumentException($"IoTDB connection option '{key}' is not supported.", nameof(connectionString));
            if (!values.TryAdd(key, segment[(separator + 1)..].Trim()))
                throw new ArgumentException($"IoTDB connection option '{key}' is duplicated.", nameof(connectionString));
        }

        if (!values.TryGetValue("Model", out var modelText) || !Enum.TryParse<IoTdbModel>(modelText, true, out var model))
            throw new ArgumentException("IoTDB connection option Model must be tree or table.", nameof(connectionString));

        var options = new IoTdbConnectionOptions
        {
            DataSource = Get(values, "DataSource", "127.0.0.1"),
            Port = GetInt(values, "Port", 6667),
            Username = Get(values, "Username", "root"),
            Password = Get(values, "Password", "root"),
            Model = model,
            RootPath = GetNullable(values, "RootPath"),
            Database = GetNullable(values, "Database"),
            PoolSize = GetInt(values, "PoolSize", 8),
            FetchSize = GetInt(values, "FetchSize", 1024),
            Compression = GetBool(values, "Compression", false),
            ZoneId = Get(values, "ZoneId", "UTC"),
            ConnectionTimeoutInMs = GetInt(values, "ConnectionTimeoutInMs", 5000),
            PoolWaitTimeoutInMs = GetInt(values, "PoolWaitTimeoutInMs", 10000),
            UseSsl = GetBool(values, "UseSSL", false),
            CertificatePath = GetNullable(values, "CertificatePath"),
            NodeUrls = ParseNodeUrls(values)
        };
        options.Validate();
        return options;
    }

    /// <summary>
    /// 校验连接池、模型必填项和 TLS 配置。
    /// </summary>
    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(DataSource))
            throw new ArgumentException("IoTDB DataSource is required.", nameof(DataSource));
        if (Port is < 1 or > 65535)
            throw new ArgumentOutOfRangeException(nameof(Port), Port, "IoTDB port must be between 1 and 65535.");
        if (string.IsNullOrWhiteSpace(Username))
            throw new ArgumentException("IoTDB Username is required.", nameof(Username));
        if (PoolSize < 1)
            throw new ArgumentOutOfRangeException(nameof(PoolSize), PoolSize, "IoTDB PoolSize must be positive.");
        if (FetchSize < 1)
            throw new ArgumentOutOfRangeException(nameof(FetchSize), FetchSize, "IoTDB FetchSize must be positive.");
        if (ConnectionTimeoutInMs < 1 || PoolWaitTimeoutInMs < 1)
            throw new ArgumentOutOfRangeException(nameof(ConnectionTimeoutInMs), "IoTDB timeout values must be positive.");
        if (UseSsl && string.IsNullOrWhiteSpace(CertificatePath))
            throw new ArgumentException("CertificatePath is required when UseSSL is enabled.", nameof(CertificatePath));

        if (Model == IoTdbModel.Tree)
        {
            IoTdbIdentifier.ValidatePath(RootPath, nameof(RootPath), requireRoot: true);
            if (!string.IsNullOrWhiteSpace(Database))
                throw new ArgumentException("Database is not valid for tree model.", nameof(Database));
        }
        else if (Model == IoTdbModel.Table)
        {
            IoTdbIdentifier.Validate(Database, nameof(Database));
            if (!string.IsNullOrWhiteSpace(RootPath))
                throw new ArgumentException("RootPath is not valid for table model.", nameof(RootPath));
        }
        else
        {
            throw new ArgumentOutOfRangeException(nameof(Model), Model, "IoTDB model must be tree or table.");
        }
    }

    /// <summary>
    /// 生成不包含密码的诊断文本，避免认证信息进入日志。
    /// </summary>
    public override string ToString() => $"{Model}://{DataSource}:{Port}/{RootPath ?? Database};PoolSize={PoolSize};FetchSize={FetchSize};UseSSL={UseSsl}";

    /// <summary>
    /// 获取非空文本选项或使用默认值。
    /// </summary>
    private static string Get(IReadOnlyDictionary<string, string> values, string key, string fallback) => values.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value) ? value : fallback;

    /// <summary>
    /// 获取可空文本选项。
    /// </summary>
    private static string? GetNullable(IReadOnlyDictionary<string, string> values, string key) => values.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value) ? value : null;

    /// <summary>
    /// 解析整数连接选项并拒绝无效文本。
    /// </summary>
    private static int GetInt(IReadOnlyDictionary<string, string> values, string key, int fallback)
    {
        if (!values.TryGetValue(key, out var value))
            return fallback;
        return int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var result)
            ? result
            : throw new FormatException($"IoTDB option {key} must be an integer.");
    }

    /// <summary>
    /// 解析布尔连接选项并拒绝无效文本。
    /// </summary>
    private static bool GetBool(IReadOnlyDictionary<string, string> values, string key, bool fallback)
    {
        if (!values.TryGetValue(key, out var value))
            return fallback;
        return bool.TryParse(value, out var result)
            ? result
            : throw new FormatException($"IoTDB option {key} must be true or false.");
    }

    /// <summary>
    /// 解析可选节点列表并校验每个节点地址。
    /// </summary>
    private static IReadOnlyList<string> ParseNodeUrls(IReadOnlyDictionary<string, string> values)
    {
        if (!values.TryGetValue("NodeUrls", out var value) || string.IsNullOrWhiteSpace(value))
            return [];
        var nodes = value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (nodes.Length == 0)
            throw new ArgumentException("NodeUrls cannot be empty.", nameof(values));
        foreach (var node in nodes)
            IoTdbIdentifier.ValidateHost(node);
        return nodes;
    }
}
