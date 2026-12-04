

namespace QuestDbDriver;

/// <summary>
/// QuestDB连接字符串构建器
/// </summary>
public class ConnectionStringBuilder
{
    /// <summary>严格解析 QuestDB REST 连接键，避免驱动对错误值静默回退。</summary>
    public static void ValidateConnectionString(string connectionString)
    {
        var values = TORM.ConnectionStringValidation.ParseConnectionOptions(connectionString, new HashSet<string>(["host", "server", "port", "database", "db", "username", "user", "uid", "password", "pwd", "usessl", "ssl", "connecttimeout", "timeout", "readtimeout"], StringComparer.OrdinalIgnoreCase));
        var host = TORM.ConnectionStringValidation.GetSingleConnectionOption(values, "host", "server");
        _ = TORM.ConnectionStringValidation.GetSingleConnectionOption(values, "database", "db");
        _ = TORM.ConnectionStringValidation.GetSingleConnectionOption(values, "username", "user", "uid");
        _ = TORM.ConnectionStringValidation.GetSingleConnectionOption(values, "password", "pwd");
        var ssl = TORM.ConnectionStringValidation.GetSingleConnectionOption(values, "usessl", "ssl");
        var connectTimeout = TORM.ConnectionStringValidation.GetSingleConnectionOption(values, "connecttimeout", "timeout");
        var readTimeout = TORM.ConnectionStringValidation.GetSingleConnectionOption(values, "readtimeout");
        TORM.ConnectionStringValidation.ValidateHost(host, "localhost");
        var port = TORM.ConnectionStringValidation.ParseOptionalPort(values.GetValueOrDefault("port"), 9000);
        TORM.ConnectionStringValidation.ValidatePort(port, 9000);
        _ = TORM.ConnectionStringValidation.ParseOptionalBoolean(ssl, false);
        _ = TORM.ConnectionStringValidation.ParseOptionalPositiveInt(connectTimeout, 30);
        _ = TORM.ConnectionStringValidation.ParseOptionalPositiveInt(readTimeout, 60);
        _ = new QuestDbDriver.ConnectionStringBuilder(connectionString);
    }

    /// <summary>
    /// 主机地址
    /// </summary>
    public string Host { get; set; } = "localhost";

    /// <summary>
    /// 端口号，默认9000
    /// </summary>
    public int Port { get; set; } = 9000;

    /// <summary>
    /// 数据库名称
    /// </summary>
    public string Database { get; set; } = string.Empty;

    /// <summary>
    /// 用户名
    /// </summary>
    public string Username { get; set; } = string.Empty;

    /// <summary>
    /// 密码
    /// </summary>
    public string Password { get; set; } = string.Empty;

    /// <summary>
    /// 是否使用SSL
    /// </summary>
    public bool UseSSL { get; set; }

    /// <summary>
    /// 连接超时时间（秒）
    /// </summary>
    public int ConnectTimeout { get; set; } = 30;

    /// <summary>
    /// 读取超时时间（秒）
    /// </summary>
    public int ReadTimeout { get; set; } = 60;

    /// <summary>
    /// 构造函数
    /// </summary>
    public ConnectionStringBuilder() { }

    /// <summary>
    /// 构造函数，从连接字符串解析
    /// </summary>
    /// <param name="connectionString">连接字符串</param>
    public ConnectionStringBuilder(string connectionString)
    {
        Parse(connectionString);
    }

    /// <summary>
    /// 连接字符串
    /// </summary>
    public string ConnectionString => BuildConnectionString();

    private string BuildConnectionString()
    {
        var parts = new List<string>
        {
            $"Host={Host}",
            $"Port={Port}"
        };

        if (!string.IsNullOrEmpty(Database))
            parts.Add($"Database={Database}");
        if (!string.IsNullOrEmpty(Username))
            parts.Add($"Username={Username}");
        if (!string.IsNullOrEmpty(Password))
            parts.Add($"Password={Password}");
        if (UseSSL)
            parts.Add("UseSSL=true");
        if (ConnectTimeout != 30)
            parts.Add($"ConnectTimeout={ConnectTimeout}");
        if (ReadTimeout != 60)
            parts.Add($"ReadTimeout={ReadTimeout}");

        return string.Join(";", parts);
    }

    private void Parse(string connectionString)
    {
        if (string.IsNullOrEmpty(connectionString))
            return;

        var parts = connectionString.Split(';', StringSplitOptions.RemoveEmptyEntries);
        foreach (var part in parts)
        {
            var keyValue = part.Split('=', 2, StringSplitOptions.TrimEntries);
            if (keyValue.Length != 2)
                continue;

            var key = keyValue[0].ToLowerInvariant();
            var value = keyValue[1];

            switch (key)
            {
                case "host":
                case "server":
                    Host = value;
                    break;
                case "port":
                    Port = int.TryParse(value, out var port) ? port : 9000;
                    break;
                case "database":
                case "db":
                    Database = value;
                    break;
                case "username":
                case "user":
                case "uid":
                    Username = value;
                    break;
                case "password":
                case "pwd":
                    Password = value;
                    break;
                case "usessl":
                case "ssl":
                    UseSSL = bool.TryParse(value, out var ssl) && ssl;
                    break;
                case "connecttimeout":
                case "timeout":
                    ConnectTimeout = int.TryParse(value, out var timeout) ? timeout : 30;
                    break;
                case "readtimeout":
                    ReadTimeout = int.TryParse(value, out var readTimeout) ? readTimeout : 60;
                    break;
            }
        }
    }

    /// <summary>
    /// 获取REST API基础URL
    /// </summary>
    /// <returns>基础URL</returns>
    public string GetBaseUrl()
    {
        var scheme = UseSSL ? "https" : "http";
        return $"{scheme}://{Host}:{Port}";
    }

    /// <summary>
    /// 返回连接字符串
    /// </summary>
    /// <returns>连接字符串</returns>
    public override string ToString()
    {
        return BuildConnectionString();
    }
}
