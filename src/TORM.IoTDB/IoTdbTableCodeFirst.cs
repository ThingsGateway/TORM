namespace TORM.IoTDB;

/// <summary>
/// 表模型数据库和 TIME/TAG/ATTRIBUTE/FIELD schema 初始化入口。
/// </summary>
public sealed class IoTdbTableCodeFirst
{
    /// <summary>
    /// 承载表模型元数据操作的 Native 客户端。
    /// </summary>
    private readonly IoTdbTableClient _client;

    /// <summary>
    /// 使用表模型客户端创建 CodeFirst 入口。
    /// </summary>
    public IoTdbTableCodeFirst(IoTdbTableClient client)
    {
        _client = client ?? throw new ArgumentNullException(nameof(client));
    }

    /// <summary>
    /// 初始化配置的表模型数据库。
    /// </summary>
    public Task InitDatabaseAsync(CancellationToken cancellationToken = default) => _client.InitDatabaseAsync(cancellationToken);

    /// <summary>
    /// 初始化实体对应的表模型 schema。
    /// </summary>
    public Task InitTableAsync<[System.Diagnostics.CodeAnalysis.DynamicallyAccessedMembers(System.Diagnostics.CodeAnalysis.DynamicallyAccessedMemberTypes.All)] T>(CancellationToken cancellationToken = default) where T : class => _client.InitTableAsync<T>(cancellationToken);
}
