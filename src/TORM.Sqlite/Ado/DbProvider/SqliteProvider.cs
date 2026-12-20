

using Microsoft.Data.Sqlite;

using System.Collections.Concurrent;
using System.Data.Common;

namespace TORM;

/// <summary>
/// Sqlite数据库提供程序
/// </summary>
public sealed class SqliteProvider : IDbProvider
{
    /// <summary>校验 SQLite 数据源并拒绝可疑的远程 URI 形式。</summary>
    /// <remarks>通过 TORM SQLite Provider 使用统一的 WAL 和 Synchronous 连接串清洗逻辑。</remarks>
    public void ValidateConnectionString(string connectionString)
    {
        using var connection = new SqliteConnection(SqliteDbMaintenance.CleanConnectionString(connectionString));
        if (string.IsNullOrWhiteSpace(connection.DataSource) || connection.DataSource.StartsWith("file://", StringComparison.OrdinalIgnoreCase))
            throw new FormatException("SQLite data source is invalid.");
    }

    /// <summary>数据库右引号的缓存双写文本。</summary>
    private readonly string _escapedRightQuote = "\"\"";

    /// <inheritdoc/>
    public string EscapedQuoteRight => _escapedRightQuote;

    /// <inheritdoc/>
    public string GetCaseInsensitiveColumnExpression(string quotedColumn) => $"{quotedColumn} COLLATE NOCASE";

    /// <summary>
    /// 按连接串跟踪仍在使用 SQLite 连接池的提供程序实例，确保仅最后一个实例释放时清理连接池。
    /// </summary>
    private static readonly ConcurrentDictionary<string, SqlitePoolUsage> PoolUsages = new(StringComparer.Ordinal);

    private SqlBuilderBase? _sqlBuilder;
    private DbBindBase? _dbBind;

    /// <summary>仅随当前提供程序保留一份连接配置，避免按数据库路径建立进程级缓存。</summary>
    private volatile SqliteConnectionOptions? _connectionOptions;

    /// <summary>复用建库、分表识别和实际连接共用的解析结果，原串变化后按新配置解析。</summary>
    internal SqliteConnectionOptions GetConnectionOptions(string connectionString)
    {
        var options = _connectionOptions;
        if (options != null && options.ConnectionString == connectionString)
            return options;

        options = SqliteDbMaintenance.NormalizeConnectionString(connectionString);
        _connectionOptions = options;
        return options;
    }

    /// <summary>
    /// 串行化当前提供程序实例的连接池登记与释放，避免重复计数。
    /// </summary>
    private readonly object _poolUsageLock = new();

    /// <summary>
    /// 当前提供程序实例登记的连接池键。
    /// </summary>
    private string? _poolUsageKey;

    /// <summary>
    /// 当前提供程序实例持有的连接池使用状态。
    /// </summary>
    private SqlitePoolUsage? _poolUsage;

    /// <inheritdoc/>
    public DatabaseType DatabaseType => DatabaseType.Sqlite;

    /// <inheritdoc/>
    public SqlBuilderBase SqlBuilder => _sqlBuilder ??= new SqliteSqlBuilder(this);

    /// <inheritdoc/>
    public DbBindBase DbBind => _dbBind ??= new SqliteDbBind();

    /// <inheritdoc/>
    public string ParameterPrefix => "@";

    /// <inheritdoc/>
    public string QuoteLeft => "\"";

    /// <inheritdoc/>
    public string QuoteRight => "\"";

    /// <inheritdoc/>
    public int MaxParametersPerCommand => 900;

    /// <inheritdoc/>
    public int MaxUnionAllTerms => 400;

    /// <summary>本地往返便宜，先探测首表避免常用记录每次编译和分配整段百表联合查询。</summary>
    public int InitialSplitLookupTables => 1;

    /// <summary>SQLite 的表标识符不区分大小写，与驱动解析规则一致。</summary>
    public StringComparison SplitTableNameComparison => StringComparison.OrdinalIgnoreCase;

    /// <summary>文件句柄在异步事务完成时释放；具体文件身份由 SQLite 驱动解析。</summary>
    public Task<IAsyncDisposable> AcquireSplitTableWriteLockAsync(AdoProvider ado, string baseTableName, CancellationToken cancellationToken)
        => SqliteSplitTableWriteLock.AcquireAsync(ado, baseTableName, cancellationToken);

    /// <summary>SQLite 标识符不区分大小写，同一物理表的不同写法必须竞争同一个文件锁。</summary>
    public string GetSplitTableWriteLockKey(string baseTableName) => baseTableName.ToUpperInvariant();

    /// <summary>由驱动规范化连接串别名并保留 TORM 日志选项，同一文件共享容量，内存库仍按连接隔离。</summary>
    public string? GetSplitTableStorageIdentity(string connectionString)
    {
        var options = GetConnectionOptions(connectionString);
        var builder = new SqliteConnectionStringBuilder(options.CleanedConnectionString);
        var source = builder.DataSource;
        if (source.Length == 0 || source.Contains(":memory:", StringComparison.OrdinalIgnoreCase) || builder.Mode == SqliteOpenMode.Memory)
            return null;
        if (!source.StartsWith("file:", StringComparison.OrdinalIgnoreCase))
            builder.DataSource = Path.GetFullPath(source);
        return $"{builder.ConnectionString}|{options.JournalMode}|{options.Synchronous}";
    }

    /// <inheritdoc/>
    public DbConnection CreateConnection(string connectionString)
    {
        var cleanedConnectionString = GetConnectionOptions(connectionString).CleanedConnectionString;
        RegisterPoolUsage(cleanedConnectionString);
        return new SqliteConnection(cleanedConnectionString);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// 在客户端尚未首次打开连接时即登记池使用权，防止文件释放等待遗漏延迟打开的客户端。
    /// </remarks>
    public AdoProvider CreateAdo(ConnectionConfig config)
    {
        RegisterPoolUsage(GetConnectionOptions(config.ConnectionString).CleanedConnectionString);
        return new AdoProvider(config, this);
    }

    /// <summary>
    /// 等待指定连接串的全部 SQLite 提供程序释放，并完成共享连接池清理。
    /// </summary>
    /// <param name="connectionString">包含 TORM SQLite 选项的原始连接串。</param>
    /// <param name="cancellationToken">等待取消令牌。</param>
    public static async Task WaitForPoolReleaseAsync(string connectionString, CancellationToken cancellationToken = default)
    {
        var usageKey = SqliteDbMaintenance.CleanConnectionString(connectionString);
        if (!PoolUsages.TryGetValue(usageKey, out var usage))
        {
            return;
        }

        Task releaseTask;
        lock (usage.SyncRoot)
        {
            releaseTask = usage.Released.Task;
        }

        await releaseTask.WaitAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public DbParameter CreateParameter(string parameterName, object? parameterValue)
    {
        return new SqliteParameter(parameterName, parameterValue ?? DBNull.Value);
    }

    /// <inheritdoc/>
    public OrmQueryableProvider<T> CreateQueryable<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(AdoProvider ado) where T : class
        => new OrmQueryableProvider<T>(ado, this);

    /// <inheritdoc/>
    public InsertableProvider<T> CreateInsertable<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(AdoProvider ado, IEnumerable<T> entities) where T : class
        => new SqliteInsertableProvider<T>(ado, this, entities);

    /// <inheritdoc/>
    public SavableProvider<T> CreateSavable<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(AdoProvider ado, IEnumerable<T> entities) where T : class
        => new SqliteSavableProvider<T>(ado, this, entities);

    /// <inheritdoc/>
    public DeletableProvider<T> CreateDeletable<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(AdoProvider ado, IEnumerable<T>? entities = null) where T : class
        => new DeletableProvider<T>(ado, this, entities);

    /// <inheritdoc/>
    public UpdatableProvider<T> CreateUpdatable<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(AdoProvider ado, IEnumerable<T>? entities = null) where T : class
        => new SqliteUpdatableProvider<T>(ado, this, entities);

    /// <inheritdoc/>
    public DbMaintenanceBase CreateDbMaintenance(AdoProvider ado)
        => new SqliteDbMaintenance(ado, this);

    /// <inheritdoc/>
    public CodeFirstBase CreateCodeFirst(AdoProvider ado, DbMaintenanceBase dbMaintenance)
        => new SqliteCodeFirst(ado, this, dbMaintenance);

    /// <inheritdoc/>
    /// <remarks>
    /// 同连接串仍有其他客户端时只归还自身连接；最后一个客户端释放时清理共享池并释放数据库文件句柄。
    /// </remarks>
    public void AdoClean(AdoProvider ado)
    {
        SqlitePoolUsage? usage;
        string? usageKey;
        lock (_poolUsageLock)
        {
            usage = _poolUsage;
            usageKey = _poolUsageKey;
            _poolUsage = null;
            _poolUsageKey = null;
            _connectionOptions = null;
        }

        if (usage == null || usageKey == null)
        {
            return;
        }

        lock (usage.SyncRoot)
        {
            usage.OwnerCount--;
            if (usage.OwnerCount > 0)
            {
                return;
            }

            usage.IsRetired = true;
            try
            {
                if (ado.DbConnection is SqliteConnection sqliteConnection)
                {
                    SqliteConnection.ClearPool(sqliteConnection);
                }
                else
                {
                    using var poolConnection = new SqliteConnection(usageKey);
                    SqliteConnection.ClearPool(poolConnection);
                }
            }
            finally
            {
                RemovePoolUsage(usageKey, usage);
                usage.Released.TrySetResult(true);
            }
        }
    }

    /// <summary>
    /// 为当前提供程序实例登记连接池使用权，并避开正在退出的旧状态对象。
    /// </summary>
    private void RegisterPoolUsage(string connectionString)
    {
        lock (_poolUsageLock)
        {
            if (_poolUsage != null)
            {
                return;
            }

            while (true)
            {
                var usage = PoolUsages.GetOrAdd(connectionString, static _ => new SqlitePoolUsage());
                lock (usage.SyncRoot)
                {
                    if (usage.IsRetired)
                    {
                        RemovePoolUsage(connectionString, usage);
                        continue;
                    }

                    usage.OwnerCount++;
                    _poolUsageKey = connectionString;
                    _poolUsage = usage;
                    return;
                }
            }
        }
    }

    /// <summary>
    /// 仅在字典仍引用指定状态对象时移除连接池使用记录，防止误删后续登记的新状态。
    /// </summary>
    private static void RemovePoolUsage(string connectionString, SqlitePoolUsage usage)
    {
        ((ICollection<KeyValuePair<string, SqlitePoolUsage>>)PoolUsages)
            .Remove(new KeyValuePair<string, SqlitePoolUsage>(connectionString, usage));
    }

    /// <summary>
    /// 保存单个 SQLite 连接池的活动提供程序数量与退出状态。
    /// </summary>
    private sealed class SqlitePoolUsage
    {
        /// <summary>
        /// 串行化同一连接池的登记、释放和清理。
        /// </summary>
        public object SyncRoot { get; } = new();

        /// <summary>
        /// 当前仍持有该连接池使用权的提供程序数量。
        /// </summary>
        public int OwnerCount { get; set; }

        /// <summary>
        /// 指示该状态是否已经进入最终清理，后续登记必须创建新状态。
        /// </summary>
        public bool IsRetired { get; set; }

        /// <summary>
        /// 在最后一个提供程序清理共享连接池后唤醒文件生命周期等待者。
        /// </summary>
        public TaskCompletionSource<bool> Released { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    /// <inheritdoc/>
    public BulkCopyProvider<T> CreateBulkCopy<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(AdoProvider ado) where T : class
        => new SqliteBulkCopyProvider<T>(ado, this);

    /// <summary>
    /// 异步释放资源
    /// </summary>
    /// <returns>ValueTask</returns>
    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    /// <summary>
    /// 释放资源
    /// </summary>
    public void Dispose()
    {
    }
}
