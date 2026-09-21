//------------------------------------------------------------------------------
//  此代码版权声明为全文件覆盖，如有原作者特别声明，会在下方手动补充
//  此代码版权（除特别声明外的代码）归作者本人Diego所有
//  源代码使用协议遵循本仓库的开源协议及附加协议
//  Gitee源代码仓库：https://gitee.com/diego2098/ThingsGateway
//  Github源代码仓库：https://github.com/kimdiego2098/ThingsGateway
//  使用文档：https://runtime.thingsgateway.cn/
//  QQ群：605534569
//------------------------------------------------------------------------------

namespace TORM;

/// <summary>
/// ORM客户端，提供数据库操作的统一入口
/// </summary>
public partial class OrmClient : IAsyncDisposable, IDisposable
{
    private readonly Lazy<ICodeFirst?> _codeFirstLazy;
    private readonly Lazy<IDbMaintenance?> _dbMaintenanceLazy;

    /// <summary>
    /// 所有连接配置（多库场景）
    /// </summary>
    private readonly List<ConnectionConfig> _allConfigs;

    /// <summary>
    /// 多库场景下按ConfigId索引的子客户端（不包含自身）
    /// </summary>
    private readonly Dictionary<string, OrmClient>? _configClients;

    /// <summary>
    /// 是否为子客户端（由多库构造器内部创建）
    /// </summary>
    private readonly bool _isChildClient;

    private int _disposed;

    /// <summary>
    /// 连接配置
    /// </summary>
    public ConnectionConfig ConnectionConfig { get; }

    /// <summary>
    /// 数据库提供程序
    /// </summary>
    public IDbProvider DbProvider { get; }

    /// <summary>
    /// ADO操作
    /// </summary>
    public virtual IAdo Ado { get; }

    /// <summary>
    /// AOP拦截器
    /// </summary>
    public AopProvider Aop => Ado?.Aop!;

    /// <summary>
    /// CodeFirst，null表示当前数据库不支持
    /// </summary>
    public ICodeFirst? CodeFirst => _codeFirstLazy.Value;

    /// <summary>
    /// 数据库维护，null表示当前数据库不支持
    /// </summary>
    public IDbMaintenance? DbMaintenance => _dbMaintenanceLazy.Value;

    /// <summary>
    /// 数据库类型绑定，null表示当前数据库未实现
    /// </summary>
    public IDbBind? DbBind => DbProvider.DbBind;

    /// <summary>
    /// 分表服务，null表示不启用分表
    /// </summary>
    public ISplitTableService? SplitTableService { get; set; }

    /// <summary>
    /// 记录数分表服务，null表示不启用记录数分表
    /// </summary>
    public IRowCountSplitTableService? RowCountSplitTableService { get; set; }

    /// <summary>
    /// 保护构造函数，禁止外部直接实例化，必须通过提供连接配置的构造函数创建实例
    /// </summary>
    protected OrmClient()
    {

    }
    /// <summary>
    /// 单库构造函数
    /// </summary>
    public OrmClient(ConnectionConfig config, Action<OrmClient, ConnectionConfig>? action = null)
    {
        ConnectionConfig = config;
        DbProvider = DbProviderFactory.Create(config.DatabaseType);
        DbProvider.DbBind.EnumAsString = config.EnumAsString;
        Ado = DbProvider.CreateAdo(config);
        _allConfigs = [config];
        _isChildClient = false;
        SplitTableService = config.SplitTableService;
        RowCountSplitTableService = config.RowCountSplitTableService;

        if (config.ConfigId == null)
            config.ConfigId = "default";

        _codeFirstLazy = new Lazy<ICodeFirst?>(() => DbProvider.CreateCodeFirst(Ado, DbMaintenance!), LazyThreadSafetyMode.ExecutionAndPublication);
        _dbMaintenanceLazy = new Lazy<IDbMaintenance?>(() => DbProvider.CreateDbMaintenance(Ado), LazyThreadSafetyMode.ExecutionAndPublication);

        action?.Invoke(this, config);
    }

    /// <summary>
    /// 多库构造函数，传入多个连接配置，自动按 ConfigId 路由
    /// </summary>
    public OrmClient(List<ConnectionConfig> configs, Action<OrmClient, ConnectionConfig>? action = null)
    {
        if (configs == null || configs.Count == 0)
            throw new ArgumentException("At least one connection configuration required", nameof(configs));

        var primaryConfig = configs[0];
        ConnectionConfig = primaryConfig;
        DbProvider = DbProviderFactory.Create(primaryConfig.DatabaseType);
        DbProvider.DbBind.EnumAsString = primaryConfig.EnumAsString;
        Ado = DbProvider.CreateAdo(primaryConfig);
        _allConfigs = new List<ConnectionConfig>(configs);
        _isChildClient = false;
        SplitTableService = primaryConfig.SplitTableService;
        RowCountSplitTableService = primaryConfig.RowCountSplitTableService;

        if (primaryConfig.ConfigId == null)
            primaryConfig.ConfigId = "default";

        _codeFirstLazy = new Lazy<ICodeFirst?>(() => DbProvider.CreateCodeFirst(Ado, DbMaintenance!), LazyThreadSafetyMode.ExecutionAndPublication);
        _dbMaintenanceLazy = new Lazy<IDbMaintenance?>(() => DbProvider.CreateDbMaintenance(Ado), LazyThreadSafetyMode.ExecutionAndPublication);

        action?.Invoke(this, primaryConfig);
        if (configs.Count > 1)
        {
            _configClients = new Dictionary<string, OrmClient>(StringComparer.OrdinalIgnoreCase);
            _configClients[primaryConfig.ConfigId!] = this;
            for (int i = 1; i < configs.Count; i++)
            {
                var cfg = configs[i];
                if (string.IsNullOrEmpty(cfg.ConfigId))
                    throw new ArgumentException($"In multi-database scenario, the {i + 1}th configuration must specify ConfigId");
                if (_configClients.ContainsKey(cfg.ConfigId))
                    throw new ArgumentException($"Duplicate ConfigId: {cfg.ConfigId}");
                _configClients[cfg.ConfigId] = new OrmClient(cfg, isChild: true);
                action?.Invoke(_configClients[cfg.ConfigId], cfg);
            }
            _configClients.Remove(primaryConfig.ConfigId!);
        }
    }

    /// <summary>
    /// 内部构造函数，用于创建子客户端和CopyNew
    /// </summary>
    private OrmClient(ConnectionConfig config, bool isChild)
    {
        ConnectionConfig = config;
        DbProvider = DbProviderFactory.Create(config.DatabaseType);
        DbProvider.DbBind.EnumAsString = config.EnumAsString;
        Ado = DbProvider.CreateAdo(config);
        _allConfigs = [config];
        _isChildClient = isChild;
        SplitTableService = config.SplitTableService;
        RowCountSplitTableService = config.RowCountSplitTableService;

        if (config.ConfigId == null)
            config.ConfigId = "default";

        _codeFirstLazy = new Lazy<ICodeFirst?>(() => DbProvider.CreateCodeFirst(Ado, DbMaintenance!), LazyThreadSafetyMode.ExecutionAndPublication);
        _dbMaintenanceLazy = new Lazy<IDbMaintenance?>(() => DbProvider.CreateDbMaintenance(Ado), LazyThreadSafetyMode.ExecutionAndPublication);
    }

    /// <summary>
    /// 根据 ConfigId 获取对应的 OrmClient 实例
    /// </summary>
    /// <param name="configId">连接配置标识</param>
    /// <returns>对应的 OrmClient</returns>
    public OrmClient GetConnection(string configId)
    {
        if (string.IsNullOrEmpty(configId))
            return this;
        if (_configClients != null && _configClients.TryGetValue(configId, out var client))
            return client;
        return this;
    }

    /// <summary>
    /// 根据实体类型的 ConfigId 特性自动路由到对应的 OrmClient
    /// </summary>
    public OrmClient GetClientForEntity<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>()
    {
        var entityInfo = EntityInfo.GetEntityInfo<T>();
        if (!string.IsNullOrEmpty(entityInfo.ConfigId))
        {
            return GetConnection(entityInfo.ConfigId);
        }
        return this;
    }

    /// <summary>
    /// 创建独立客户端并保留全部数据库路由；只访问当前连接的操作可使用单连接副本。
    /// </summary>
    public OrmClient CopyNew()
    {
        if (_configClients != null)
        {
            var result = new OrmClient(_allConfigs);
            result.SplitTableService = SplitTableService;
            result.RowCountSplitTableService = RowCountSplitTableService;
            return result;
        }

        return CopyCurrentConnection();
    }

    /// <summary>仅复制当前连接及其分表、AOP配置，不构造其它库的提供程序；调用者独立拥有并释放副本。</summary>
    public OrmClient CopyCurrentConnection()
    {
        return new OrmClient(ConnectionConfig)
        {
            SplitTableService = SplitTableService,
            RowCountSplitTableService = RowCountSplitTableService
        };
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        if (DbProvider != null)
        {
            await DbProvider.DisposeAsync().ConfigureAwait(false);
        }
        if (Ado != null)
        {
            await Ado.DisposeAsync().ConfigureAwait(false);
        }
        if (_configClients != null)
        {
            foreach (var client in _configClients.Values)
            {
                await client.DisposeAsync().ConfigureAwait(false);
            }
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        if (DbProvider != null)
        {
            DbProvider.Dispose();
        }
        if (Ado != null)
        {
            Ado.Dispose();
        }

        if (_configClients != null)
        {
            foreach (var client in _configClients.Values)
            {
                client.Dispose();
            }
        }
    }
}
