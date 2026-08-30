//------------------------------------------------------------------------------
//  此代码版权声明为全文件覆盖，如有原作者特别声明，会在下方手动补充
//  此代码版权（除特别声明外的代码）归作者本人Diego所有
//  源代码使用协议遵循本仓库的开源协议及附加协议
//  Gitee源代码仓库：https://gitee.com/diego2098/ThingsGateway
//  Github源代码仓库：https://github.com/kimdiego2098/ThingsGateway
//  使用文档：https://runtime.thingsgateway.cn/
//  QQ群：605534569
//------------------------------------------------------------------------------

using Microsoft.Data.Sqlite;

using System.Collections.Concurrent;
using System.Data.Common;

namespace TORM;

/// <summary>
/// Sqlite数据库提供程序
/// </summary>
public sealed class SqliteProvider : IDbProvider
{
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

    private ISqlBuilder? _sqlBuilder;
    private IDbBind? _dbBind;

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
    public ISqlBuilder SqlBuilder => _sqlBuilder ??= new SqliteSqlBuilder(this);

    /// <inheritdoc/>
    public IDbBind DbBind => _dbBind ??= new SqliteDbBind();

    /// <inheritdoc/>
    public string ParameterPrefix => "@";

    /// <inheritdoc/>
    public string QuoteLeft => "\"";

    /// <inheritdoc/>
    public string QuoteRight => "\"";

    /// <inheritdoc/>
    public DbConnection CreateConnection(string connectionString)
    {
        var cleanedConnectionString = SqliteDbMaintenance.CleanConnectionString(connectionString);
        RegisterPoolUsage(cleanedConnectionString);
        return new SqliteConnection(cleanedConnectionString);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// 在客户端尚未首次打开连接时即登记池使用权，防止文件释放等待遗漏延迟打开的客户端。
    /// </remarks>
    public IAdo CreateAdo(ConnectionConfig config)
    {
        RegisterPoolUsage(SqliteDbMaintenance.CleanConnectionString(config.ConnectionString));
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
    public IOrmQueryable<T> CreateQueryable<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(IAdo ado) where T : class
        => new SqliteQueryableProvider<T>(ado, this);

    /// <inheritdoc/>
    public IInsertable<T> CreateInsertable<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(IAdo ado, IEnumerable<T> entities) where T : class
        => new SqliteInsertableProvider<T>(ado, this, entities);

    /// <inheritdoc/>
    public ISavable<T> CreateSavable<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(IAdo ado, IEnumerable<T> entities) where T : class
        => new SqliteSavableProvider<T>(ado, this, entities);

    /// <inheritdoc/>
    public IDeletable<T> CreateDeletable<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(IAdo ado, IEnumerable<T>? entities = null) where T : class
        => new SqliteDeletableProvider<T>(ado, this, entities);

    /// <inheritdoc/>
    public IUpdatable<T> CreateUpdatable<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(IAdo ado, IEnumerable<T>? entities = null) where T : class
        => new SqliteUpdatableProvider<T>(ado, this, entities);

    /// <inheritdoc/>
    public IDbMaintenance CreateDbMaintenance(IAdo ado)
        => new SqliteDbMaintenance(ado, this);

    /// <inheritdoc/>
    public ICodeFirst CreateCodeFirst(IAdo ado, IDbMaintenance dbMaintenance)
        => new SqliteCodeFirst(ado, this, dbMaintenance);

    /// <inheritdoc/>
    /// <remarks>
    /// 同连接串仍有其他客户端时只归还自身连接；最后一个客户端释放时清理共享池并释放数据库文件句柄。
    /// </remarks>
    public void AdoClean(IAdo ado)
    {
        SqlitePoolUsage? usage;
        string? usageKey;
        lock (_poolUsageLock)
        {
            usage = _poolUsage;
            usageKey = _poolUsageKey;
            _poolUsage = null;
            _poolUsageKey = null;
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
    public IBulkCopy<T> CreateBulkCopy<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(IAdo ado) where T : class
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
