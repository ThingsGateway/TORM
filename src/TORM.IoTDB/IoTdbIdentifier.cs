using System.Text.RegularExpressions;

namespace TORM.IoTDB;

/// <summary>
/// 校验 IoTDB 路径、表名和主机输入，防止动态标识符改变 SQL 语义。
/// </summary>
internal static partial class IoTdbIdentifier
{
    /// <summary>
    /// 生成 IoTDB 单段标识符校验表达式。
    /// </summary>
    [GeneratedRegex("^[A-Za-z_][A-Za-z0-9_]*$", RegexOptions.CultureInvariant)]
    private static partial Regex SegmentPattern();

    /// <summary>
    /// 校验单段 IoTDB 标识符。
    /// </summary>
    public static void Validate(string? value, string parameterName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value, parameterName);
        if (value.Length > 255 || !SegmentPattern().IsMatch(value))
            throw new ArgumentException($"IoTDB identifier '{value}' is invalid.", parameterName);
    }

    /// <summary>
    /// 校验树模型路径，并确认路径位于 root 根节点下。
    /// </summary>
    public static void ValidatePath(string? value, string parameterName, bool requireRoot)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value, parameterName);
        var segments = value.Split('.', StringSplitOptions.RemoveEmptyEntries);
        if (segments.Length == 0 || segments.Any(segment => !SegmentPattern().IsMatch(segment)))
            throw new ArgumentException($"IoTDB path '{value}' is invalid.", parameterName);
        if (requireRoot && !string.Equals(segments[0], "root", StringComparison.Ordinal))
            throw new ArgumentException("IoTDB tree paths must start with root.", parameterName);
    }

    /// <summary>
    /// 校验节点地址，允许主机名、IPv4 和带端口的节点字符串。
    /// </summary>
    public static void ValidateHost(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        var valid = value.Length <= 255
            && !value.Any(char.IsControl)
            && Uri.TryCreate($"tcp://{value}", UriKind.Absolute, out var uri)
            && uri.HostNameType != UriHostNameType.Unknown
            && string.IsNullOrEmpty(uri.UserInfo)
            && uri.AbsolutePath == "/"
            && string.IsNullOrEmpty(uri.Query)
            && string.IsNullOrEmpty(uri.Fragment)
            && uri.Port is -1 or (> 0 and <= 65535);
        if (!valid)
            throw new ArgumentException($"IoTDB node '{value}' is invalid.", nameof(value));
    }

    /// <summary>
    /// 将相对设备名拼接到根路径，并返回已校验的树模型路径。
    /// </summary>
    public static string ResolveDevicePath(string rootPath, string devicePath)
    {
        ValidatePath(rootPath, nameof(rootPath), true);
        ArgumentException.ThrowIfNullOrWhiteSpace(devicePath, nameof(devicePath));
        var normalized = devicePath.StartsWith("root.", StringComparison.Ordinal) ? devicePath : $"{rootPath}.{devicePath.Trim('.') }";
        ValidatePath(normalized, nameof(devicePath), true);
        if (!normalized.StartsWith(rootPath + ".", StringComparison.Ordinal) && !string.Equals(normalized, rootPath, StringComparison.Ordinal))
            throw new ArgumentException("Device path must stay below the configured root path.", nameof(devicePath));
        return normalized;
    }

    /// <summary>
    /// 引用已校验的 IoTDB 标识符。
    /// </summary>
    public static string Quote(string value)
    {
        Validate(value, nameof(value));
        return $"\"{value.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";
    }
}
