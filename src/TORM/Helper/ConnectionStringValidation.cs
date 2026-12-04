using System.Globalization;

namespace TORM;

/// <summary>连接配置的无网络校验原语，由各数据库现有提供程序和配置类选择使用。</summary>
public static class ConnectionStringValidation
{
    /// <summary>解析受控键值连接串并拒绝重复、未知或无值选项。</summary>
    public static Dictionary<string, string> ParseConnectionOptions(string connectionString, HashSet<string> allowedKeys)
    {
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var segment in connectionString.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var separator = segment.IndexOf('=');
            if (separator <= 0)
                throw new FormatException("Connection option must use key=value format.");
            var key = segment[..separator].Trim();
            var value = segment[(separator + 1)..].Trim();
            if (!allowedKeys.Contains(key) || string.IsNullOrWhiteSpace(value) || !values.TryAdd(key, value))
                throw new FormatException("Connection option is invalid.");
        }
        return values;
    }

    /// <summary>校验逗号分隔的主机列表，禁止路径、控制字符和空节点。</summary>
    public static void ValidateHostList(string? hostList, string defaultHost, bool allowEndpointPort = false)
    {
        var value = string.IsNullOrWhiteSpace(hostList) ? defaultHost : hostList;
        var hosts = value.Split(',', StringSplitOptions.TrimEntries);
        if (hosts.Length == 0 || hosts.Any(host => string.IsNullOrWhiteSpace(host)))
            throw new FormatException("Database host is invalid.");
        foreach (var host in hosts)
            ValidateHostEndpoint(host, defaultHost, allowEndpointPort);
    }

    /// <summary>校验单个主机文本，不进行 DNS 解析以避免保存连接时产生外部副作用。</summary>
    public static void ValidateHost(string? host, string defaultHost) => ValidateHostEndpoint(host, defaultHost, allowEndpointPort: false);

    /// <summary>校验主机、IPv6 括号和可选端口，确保连接地址不携带 URI 或凭据语义。</summary>
    public static void ValidateHostEndpoint(string? host, string defaultHost, bool allowEndpointPort)
    {
        var value = string.IsNullOrWhiteSpace(host) ? defaultHost : host.Trim();
        if (value.Length > 253 || value.Any(character => char.IsWhiteSpace(character) || char.IsControl(character) || character is ';' or '/' or '\\' or '@' or '?' or '#' or '%'))
            throw new FormatException("Database host is invalid.");
        if (value.Equals(".", StringComparison.OrdinalIgnoreCase) || value.Equals("(local)", StringComparison.OrdinalIgnoreCase) || value.Equals("localhost", StringComparison.OrdinalIgnoreCase))
            return;

        if (value.StartsWith('[') || value.EndsWith(']'))
        {
            var closingBracket = value.IndexOf(']');
            if (closingBracket <= 1 || value[0] != '[' || !System.Net.IPAddress.TryParse(value[1..closingBracket], out var bracketedAddress) || bracketedAddress.AddressFamily != System.Net.Sockets.AddressFamily.InterNetworkV6)
                throw new FormatException("Database host is invalid.");
            if (closingBracket == value.Length - 1)
                return;
            if (!allowEndpointPort || value[closingBracket + 1] != ':' || !int.TryParse(value[(closingBracket + 2)..], NumberStyles.Integer, CultureInfo.InvariantCulture, out var bracketedPort) || bracketedPort is < 1 or > 65535)
                throw new FormatException("Database host is invalid.");
            return;
        }

        if (System.Net.IPAddress.TryParse(value, out _))
            return;

        if (allowEndpointPort && value.Count(character => character == ':') == 1)
        {
            var separator = value.IndexOf(':');
            if (separator <= 0 || !int.TryParse(value[(separator + 1)..], NumberStyles.Integer, CultureInfo.InvariantCulture, out var endpointPort) || endpointPort is < 1 or > 65535)
                throw new FormatException("Database host is invalid.");
            ValidateHostEndpoint(value[..separator], defaultHost, allowEndpointPort: false);
            return;
        }

        if (value.Length == 0 || value.Contains(':'))
            throw new FormatException("Database host is invalid.");
        var dnsValue = value.EndsWith('.') ? value[..^1] : value;
        var labels = dnsValue.Split('.');
        if (dnsValue.Length == 0 || labels.Any(label => label.Length is 0 or > 63 || label.StartsWith('-') || label.EndsWith('-') || label.Any(character => !(character is >= 'a' and <= 'z' or >= 'A' and <= 'Z' or >= '0' and <= '9' or '-'))))
            throw new FormatException("Database host is invalid.");
    }

    /// <summary>校验显式端口或使用 Provider 默认端口。</summary>
    public static void ValidatePort(int port, int defaultPort)
    {
        var value = port == 0 ? defaultPort : port;
        if (value is < 1 or > 65535)
            throw new FormatException("Database port is invalid.");
    }

    /// <summary>解析 QuestDB 的可选端口并拒绝非数字文本。</summary>
    public static int ParseOptionalPort(string? value, int defaultPort) =>
        string.IsNullOrWhiteSpace(value)
            ? defaultPort
            : int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var port) ? port : throw new FormatException("Database port is invalid.");

    /// <summary>从同义连接键中读取唯一值，避免驱动按出现顺序静默覆盖配置。</summary>
    public static string? GetSingleConnectionOption(Dictionary<string, string> values, params string[] keys)
    {
        string? result = null;
        foreach (var key in keys)
        {
            if (!values.TryGetValue(key, out var value))
                continue;
            if (result is not null)
                throw new FormatException("Connection option aliases cannot be combined.");
            result = value;
        }
        return result;
    }

    /// <summary>解析可选布尔连接键并拒绝驱动的静默默认回退。</summary>
    public static bool ParseOptionalBoolean(string? value, bool defaultValue) =>
        string.IsNullOrWhiteSpace(value)
            ? defaultValue
            : bool.TryParse(value, out var result) ? result : throw new FormatException("Connection option must be true or false.");

    /// <summary>解析可选正整数连接键并拒绝零值和负值。</summary>
    public static int ParseOptionalPositiveInt(string? value, int defaultValue) =>
        string.IsNullOrWhiteSpace(value)
            ? defaultValue
            : int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var result) && result > 0 ? result : throw new FormatException("Connection timeout must be positive.");

}
