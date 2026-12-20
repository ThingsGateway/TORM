using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;

namespace TORM;

/// <summary>按实际连接配置隔离进程内的分表状态；弱引用目录不延长客户端和数据库的生命周期。</summary>
internal sealed class SplitTableRuntime
{
    /// <summary>连接持有协调域，内存数据库按连接独立隔离。</summary>
    private static readonly ConditionalWeakTable<AdoProvider, RuntimeHolder> Owners = new();
    /// <summary>相同数据库配置的活动客户端共享容量状态，目录的读写均由登记锁保护。</summary>
    private static readonly Dictionary<string, WeakReference<SplitTableRuntime>> Domains = new();
    /// <summary>弱引用目标只会在回收后失效，同一轮 GC 之间新增数据库无需反复遍历整个目录。</summary>
    private static int _lastSweepCollection;
    /// <summary>只保护协调域登记，不阻塞数据库查询和写入。</summary>
    private static readonly object DomainLock = new();
    /// <summary>仅记录数分表需要容量状态，失效操作直接检查已发布的缓存。</summary>
    private ConcurrentDictionary<(string Table, int Limit), RowCountTableState>? _rowCounts;
    /// <summary>同一协调域按数据库名称比较规则共享每张逻辑表及容量策略的锁。</summary>
    internal ConcurrentDictionary<(string Table, int Limit), RowCountTableState> RowCounts
        => Volatile.Read(ref _rowCounts) ?? LazyInitializer.EnsureInitialized(ref _rowCounts,
            () => new(new RowCountTableKeyComparer(_tableNameComparison)));
    /// <summary>目录、容量和定点失效共用实现库的名称身份语义，不能把区分大小写的邻表混为一张表。</summary>
    private readonly StringComparison _tableNameComparison;
    /// <summary>显式建表和清理不会创建自动初始化记录。</summary>
    private ConcurrentDictionary<(Type Entity, string Table), byte>? _initializedTables;
    /// <summary>自动初始化首次检查时创建，同一数据库只发布一份成功记录。</summary>
    internal ConcurrentDictionary<(Type Entity, string Table), byte> InitializedTables
        => LazyInitializer.EnsureInitialized(ref _initializedTables, static () => new());
    /// <summary>同步同一数据库的首次自动初始化，热路径直接使用成功记录。</summary>
    internal readonly SemaphoreSlim InitializationLock = new(1, 1);
    /// <summary>仅在调用方明确启用托管目录缓存时保存完整目录。</summary>
    private IReadOnlyList<string>? _catalog;
    /// <summary>目录加载与失效以同一代次发布，阻止在途查询重新填入旧目录。</summary>
    private int _catalogGeneration;
    /// <summary>目录锁只保护快照发布，不跨越数据库异步调用。</summary>
    private readonly object _catalogSync = new();

    /// <summary>创建协调域时固定名称语义，热路径不重复创建提供程序或规范化名称。</summary>
    private SplitTableRuntime(StringComparison tableNameComparison)
    {
        _tableNameComparison = tableNameComparison;
    }

    /// <summary>获取当前连接所拥有的协调域，配置切换后不复用旧数据库状态。</summary>
    internal static SplitTableRuntime Get(AdoProvider ado)
    {
        var holder = Owners.GetValue(ado, static _ => new RuntimeHolder());
        var config = ado.ConnectionConfig;
        if (holder.Runtime != null && holder.ConnectionString == config.ConnectionString &&
            holder.DatabaseType == config.DatabaseType && holder.EnumAsString == config.EnumAsString)
            return holder.Runtime;
        using var alternateProvider = ado.DbProvider.DatabaseType == config.DatabaseType
            ? null : DbProviderFactory.Create(config.DatabaseType);
        var provider = alternateProvider ?? ado.DbProvider;
        var storageIdentity = provider.GetSplitTableStorageIdentity(config.ConnectionString);
        var isolated = storageIdentity == null;
        var identity = $"{config.DatabaseType}|{config.EnumAsString}|{storageIdentity ?? config.ConnectionString}";
        lock (DomainLock)
        {
            if (holder.Identity == identity && holder.Runtime != null)
                return holder.Runtime;
            if (isolated)
                holder.Runtime = new SplitTableRuntime(provider.SplitTableNameComparison);
            else
            {
                var key = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(identity)));
                if (!Domains.TryGetValue(key, out var reference) || !reference.TryGetTarget(out var runtime))
                {
                    var collection = GC.CollectionCount(0);
                    if (_lastSweepCollection != collection)
                    {
                        _lastSweepCollection = collection;
                        foreach (var entry in Domains)
                            if (!entry.Value.TryGetTarget(out _))
                                Domains.Remove(entry.Key);
                    }
                    runtime = new SplitTableRuntime(provider.SplitTableNameComparison);
                    Domains[key] = new WeakReference<SplitTableRuntime>(runtime);
                }
                holder.Runtime = runtime;
            }
            holder.Identity = identity;
            holder.ConnectionString = config.ConnectionString;
            holder.DatabaseType = config.DatabaseType;
            holder.EnumAsString = config.EnumAsString;
            return holder.Runtime;
        }
    }

    /// <summary>释放连接的协调域所有权，空闲弱引用可在下一次登记时回收。</summary>
    internal static void Release(AdoProvider ado) => Owners.Remove(ado);

    /// <summary>外部 DDL、维护或结构同步后显式刷新；不通过过期时间隐藏外部新表。</summary>
    internal void Invalidate()
    {
        Volatile.Read(ref _initializedTables)?.Clear();
        Volatile.Read(ref _rowCounts)?.Clear();
        InvalidateCatalog();
    }

    /// <summary>同一托管域中的 DDL 或事务结束时只使目录失效。</summary>
    internal void InvalidateCatalog()
    {
        lock (_catalogSync)
        {
            _catalogGeneration++;
            _catalog = null;
        }
    }

    /// <summary>跨进程写锁内重建当前逻辑表及月份桶的计数，不清除无关实体的初始化结果。</summary>
    internal void ResetRowCounts(string table)
    {
        InvalidateCatalog();
        var counts = Volatile.Read(ref _rowCounts);
        if (counts == null) return;
        foreach (var key in counts.Keys)
            if (string.Equals(key.Table, table, _tableNameComparison) || key.Table.StartsWith(table + "_", _tableNameComparison))
                counts.TryRemove(key, out _);
    }

    /// <summary>定点清理物理表的结构状态；删除与清空只撤销其所属逻辑桶的容量。</summary>
    internal void InvalidateTable(string tableName, bool resetCounts)
    {
        InvalidateCatalog();
        if (Volatile.Read(ref _initializedTables) is { } initialized)
            foreach (var key in initialized.Keys)
                if (string.Equals(key.Table, tableName, _tableNameComparison))
                    initialized.TryRemove(key, out _);
        if (resetCounts && Volatile.Read(ref _rowCounts) is { } counts)
            foreach (var key in counts.Keys)
                if (tableName.StartsWith(key.Table + "_", _tableNameComparison) &&
                    int.TryParse(tableName.AsSpan(key.Table.Length + 1), out _))
                    counts.TryRemove(key, out _);
    }

    /// <summary>实时读取下推候选名称条件；托管缓存读取完整目录，事务内不发布未提交表。</summary>
    internal async Task<IReadOnlyList<string>> GetTablesAsync(AdoProvider ado, DbMaintenanceBase maintenance, string pattern, CancellationToken cancellationToken)
    {
        if (!ado.ConnectionConfig.CacheSplitTableCatalog || ado.ConnectionConfig.CoordinateSplitTableWrites || ado.Transaction != null)
            return await maintenance.GetTableNamesByPatternAsync(pattern, cancellationToken).ConfigureAwait(false);
        int generation;
        lock (_catalogSync)
        {
            if (_catalog != null)
                return _catalog;
            generation = _catalogGeneration;
        }
        var tables = await maintenance.GetTableNamesAsync(cancellationToken).ConfigureAwait(false);
        var snapshot = tables.ToArray();
        lock (_catalogSync)
            if (generation == _catalogGeneration)
                _catalog = snapshot;
        return snapshot;
    }

    /// <summary>连接的配置指纹与强引用共同决定当前协调域。</summary>
    private sealed class RuntimeHolder
    {
        /// <summary>包含数据库类型、绑定规则和完整连接选项的身份。</summary>
        internal string? Identity;
        /// <summary>热路径直接核对原配置，避免反复解析和摘要分配。</summary>
        internal string? ConnectionString;
        /// <summary>提供程序变化时重新选择协调域。</summary>
        internal DatabaseType DatabaseType;
        /// <summary>参数绑定规则参与身份校验。</summary>
        internal bool EnumAsString;
        /// <summary>只在拥有该连接期间保留运行态。</summary>
        internal SplitTableRuntime? Runtime;
    }
}
