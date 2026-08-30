using System.Globalization;

namespace TORM.IoTDB;

/// <summary>
/// 构建和解析 IoTDB Native API 的当前版本连接串。
/// </summary>
public sealed class IoTdbConnectionStringBuilder
{
    /// <summary>
    /// 保留当前版本连接串字段和值的有序集合。
    /// </summary>
    private readonly Dictionary<string, string> _values = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// 使用连接串初始化构建器。
    /// </summary>
    public IoTdbConnectionStringBuilder(string connectionString)
    {
        Options = IoTdbConnectionOptions.Parse(connectionString);
        LoadOptions(Options);
    }

    /// <summary>
    /// 使用连接选项初始化构建器。
    /// </summary>
    public IoTdbConnectionStringBuilder(IoTdbConnectionOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        options.Validate();
        Options = options;
        LoadOptions(options);
    }

    /// <summary>
    /// 当前连接选项快照。
    /// </summary>
    public IoTdbConnectionOptions Options { get; }

    /// <summary>
    /// 生成可直接交给 Native API 的连接串。
    /// </summary>
    public override string ToString()
    {
        var values = new List<string>(_values.Count);
        foreach (var pair in _values)
            values.Add($"{pair.Key}={pair.Value}");
        return string.Join(';', values) + ";";
    }

    /// <summary>
    /// 生成不包含密码的诊断连接串。
    /// </summary>
    public string ToSafeString()
    {
        var safe = new Dictionary<string, string>(_values, StringComparer.OrdinalIgnoreCase)
        {
            ["Password"] = "***"
        };
        return string.Join(';', safe.Select(pair => $"{pair.Key}={pair.Value}")) + ";";
    }

    /// <summary>
    /// 将强类型选项写入连接串字段集合。
    /// </summary>
    private void LoadOptions(IoTdbConnectionOptions options)
    {
        _values["DataSource"] = options.DataSource;
        _values["Port"] = options.Port.ToString(CultureInfo.InvariantCulture);
        _values["Username"] = options.Username;
        _values["Password"] = options.Password;
        _values["Model"] = options.Model.ToString().ToLowerInvariant();
        if (!string.IsNullOrWhiteSpace(options.RootPath)) _values["RootPath"] = options.RootPath;
        if (!string.IsNullOrWhiteSpace(options.Database)) _values["Database"] = options.Database;
        _values["PoolSize"] = options.PoolSize.ToString(CultureInfo.InvariantCulture);
        _values["FetchSize"] = options.FetchSize.ToString(CultureInfo.InvariantCulture);
        _values["Compression"] = options.Compression.ToString().ToLowerInvariant();
        _values["ZoneId"] = options.ZoneId;
        _values["ConnectionTimeoutInMs"] = options.ConnectionTimeoutInMs.ToString(CultureInfo.InvariantCulture);
        _values["PoolWaitTimeoutInMs"] = options.PoolWaitTimeoutInMs.ToString(CultureInfo.InvariantCulture);
        _values["UseSSL"] = options.UseSsl.ToString().ToLowerInvariant();
        if (!string.IsNullOrWhiteSpace(options.CertificatePath)) _values["CertificatePath"] = options.CertificatePath;
        if (options.NodeUrls.Count > 0) _values["NodeUrls"] = string.Join(',', options.NodeUrls);
    }
}
