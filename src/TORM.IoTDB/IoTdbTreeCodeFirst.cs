namespace TORM.IoTDB;

/// <summary>
/// 树模型数据库和 measurement schema 初始化入口。
/// </summary>
public sealed class IoTdbTreeCodeFirst
{
    /// <summary>
    /// 承载树模型元数据操作的 Native 客户端。
    /// </summary>
    private readonly IoTdbTreeClient _client;

    /// <summary>
    /// 使用树模型客户端创建 CodeFirst 入口。
    /// </summary>
    public IoTdbTreeCodeFirst(IoTdbTreeClient client)
    {
        _client = client ?? throw new ArgumentNullException(nameof(client));
    }

    /// <summary>
    /// 初始化配置的根数据库。
    /// </summary>
    public Task InitDatabaseAsync(CancellationToken cancellationToken = default) => _client.InitDatabaseAsync(cancellationToken);

    /// <summary>
    /// 初始化指定设备路径的实体 measurement schema。
    /// </summary>
    public Task InitDeviceSchemaAsync<[System.Diagnostics.CodeAnalysis.DynamicallyAccessedMembers(System.Diagnostics.CodeAnalysis.DynamicallyAccessedMemberTypes.All)] T>(string devicePath, CancellationToken cancellationToken = default) where T : class => _client.InitDeviceSchemaAsync<T>(devicePath, cancellationToken);
}
