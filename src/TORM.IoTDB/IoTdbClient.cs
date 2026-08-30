namespace TORM.IoTDB;

/// <summary>
/// 按显式 Model 路由到 IoTDB 树模型或表模型 Native API 的统一客户端。
/// </summary>
public sealed class IoTdbClient : IAsyncDisposable, IDisposable
{
    /// <summary>
    /// 树模型客户端；表模型实例中为空。
    /// </summary>
    private readonly IoTdbTreeClient? _tree;
    /// <summary>
    /// 表模型客户端；树模型实例中为空。
    /// </summary>
    private readonly IoTdbTableClient? _table;
    /// <summary>
    /// 防止连接池重复释放的原子状态。
    /// </summary>
    private int _disposed;

    /// <summary>
    /// 使用连接选项创建 IoTDB 客户端，不会自动切换模型。
    /// </summary>
    public IoTdbClient(IoTdbConnectionOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        options.Validate();
        Options = options;
        if (options.Model == IoTdbModel.Tree)
            _tree = new IoTdbTreeClient(options);
        else
            _table = new IoTdbTableClient(options);
    }

    /// <summary>
    /// 使用当前版本连接串创建 IoTDB 客户端。
    /// </summary>
    public IoTdbClient(string connectionString) : this(IoTdbConnectionOptions.Parse(connectionString))
    {
    }

    /// <summary>当前客户端连接选项。</summary>
    public IoTdbConnectionOptions Options { get; }

    /// <summary>当前客户端物理模型。</summary>
    public IoTdbModel Model => Options.Model;

    /// <summary>树模型客户端；表模型下访问会抛出异常。</summary>
    public IoTdbTreeClient Tree => _tree ?? throw new InvalidOperationException("IoTDB client is configured for table model.");

    /// <summary>表模型客户端；树模型下访问会抛出异常。</summary>
    public IoTdbTableClient Table => _table ?? throw new InvalidOperationException("IoTDB client is configured for tree model.");

    /// <summary>树模型 CodeFirst 入口。</summary>
    public IoTdbTreeCodeFirst TreeCodeFirst => new(Tree);

    /// <summary>表模型 CodeFirst 入口。</summary>
    public IoTdbTableCodeFirst TableCodeFirst => new(Table);

    /// <summary>
    /// 创建绑定设备路径的树模型 Tablet writer。
    /// </summary>
    public IoTdbTreeTabletWriter<T> CreateTreeWriter<[System.Diagnostics.CodeAnalysis.DynamicallyAccessedMembers(System.Diagnostics.CodeAnalysis.DynamicallyAccessedMemberTypes.All)] T>(string devicePath) where T : class => new(Tree, devicePath);

    /// <summary>
    /// 创建表模型 Tablet writer。
    /// </summary>
    public IoTdbTableTabletWriter<T> CreateTableWriter<[System.Diagnostics.CodeAnalysis.DynamicallyAccessedMembers(System.Diagnostics.CodeAnalysis.DynamicallyAccessedMemberTypes.All)] T>() where T : class => new(Table);

    /// <summary>
    /// 打开当前模型连接池。
    /// </summary>
    public Task OpenAsync(CancellationToken cancellationToken = default) => Model == IoTdbModel.Tree ? Tree.OpenAsync(cancellationToken) : Table.OpenAsync(cancellationToken);

    /// <summary>
    /// 创建当前模型的默认数据库或根路径。
    /// </summary>
    public Task InitDatabaseAsync(CancellationToken cancellationToken = default) => Model == IoTdbModel.Tree ? Tree.InitDatabaseAsync(cancellationToken) : Table.InitDatabaseAsync(cancellationToken);

    /// <summary>
    /// 初始化树模型实体的设备 schema。
    /// </summary>
    public Task InitDeviceSchemaAsync<[System.Diagnostics.CodeAnalysis.DynamicallyAccessedMembers(System.Diagnostics.CodeAnalysis.DynamicallyAccessedMemberTypes.All)] T>(string devicePath, CancellationToken cancellationToken = default) where T : class => Tree.InitDeviceSchemaAsync<T>(devicePath, cancellationToken);

    /// <summary>
    /// 初始化表模型实体的表 schema。
    /// </summary>
    public Task InitTableAsync<[System.Diagnostics.CodeAnalysis.DynamicallyAccessedMembers(System.Diagnostics.CodeAnalysis.DynamicallyAccessedMemberTypes.All)] T>(CancellationToken cancellationToken = default) where T : class => Table.InitTableAsync<T>(cancellationToken);

    /// <summary>
    /// 写入树模型 Tablet。
    /// </summary>
    public Task<int> InsertTabletAsync<[System.Diagnostics.CodeAnalysis.DynamicallyAccessedMembers(System.Diagnostics.CodeAnalysis.DynamicallyAccessedMemberTypes.All)] T>(string devicePath, IEnumerable<T> entities, CancellationToken cancellationToken = default) where T : class => Tree.InsertTabletAsync(devicePath, entities, cancellationToken);

    /// <summary>
    /// 写入树模型 Record。
    /// </summary>
    public Task<int> InsertRecordAsync<[System.Diagnostics.CodeAnalysis.DynamicallyAccessedMembers(System.Diagnostics.CodeAnalysis.DynamicallyAccessedMemberTypes.All)] T>(string devicePath, T entity, CancellationToken cancellationToken = default) where T : class => Tree.InsertRecordAsync(devicePath, entity, cancellationToken);

    /// <summary>
    /// 写入表模型 Tablet。
    /// </summary>
    public Task<int> InsertAsync<[System.Diagnostics.CodeAnalysis.DynamicallyAccessedMembers(System.Diagnostics.CodeAnalysis.DynamicallyAccessedMemberTypes.All)] T>(IEnumerable<T> entities, CancellationToken cancellationToken = default) where T : class => Table.InsertAsync(entities, cancellationToken);

    /// <summary>
    /// 执行当前模型查询。
    /// </summary>
    public Task<IoTdbQueryResult> ExecuteQueryAsync(string sql, CancellationToken cancellationToken = default, int maxRows = IoTdbQueryResult.DefaultMaxMaterializedRows) => Model == IoTdbModel.Tree ? Tree.ExecuteQueryAsync(sql, cancellationToken, maxRows) : Table.ExecuteQueryAsync(sql, cancellationToken, maxRows);

    /// <summary>
    /// 执行当前模型查询并以异步枚举逐行消费结果。
    /// </summary>
    public IAsyncEnumerable<IReadOnlyDictionary<string, object?>> ExecuteQueryRowsAsync(string sql, CancellationToken cancellationToken = default) => Model == IoTdbModel.Tree ? Tree.ExecuteQueryRowsAsync(sql, cancellationToken) : Table.ExecuteQueryRowsAsync(sql, cancellationToken);

    /// <summary>
    /// 执行当前模型非查询语句。
    /// </summary>
    public Task<int> ExecuteNonQueryAsync(string sql, CancellationToken cancellationToken = default) => Model == IoTdbModel.Tree ? Tree.ExecuteNonQueryAsync(sql, cancellationToken) : Table.ExecuteNonQueryAsync(sql, cancellationToken);

    /// <summary>
    /// 释放当前模型客户端。
    /// </summary>
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
            return;
        if (Model == IoTdbModel.Tree)
            Tree.Dispose();
        else
            Table.Dispose();
        GC.SuppressFinalize(this);
    }

    /// <summary>
    /// 异步释放当前模型客户端。
    /// </summary>
    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
            return;
        if (Model == IoTdbModel.Tree)
            await Tree.DisposeAsync().ConfigureAwait(false);
        else
            await Table.DisposeAsync().ConfigureAwait(false);
        GC.SuppressFinalize(this);
    }
}
