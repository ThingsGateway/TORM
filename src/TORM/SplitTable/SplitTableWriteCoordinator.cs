using System.Data.Common;
using System.Runtime.CompilerServices;

namespace TORM;

/// <summary>把可选跨进程锁从方法作用域转交给真实数据事务，外部事务提交前不释放。</summary>
internal sealed class SplitTableWriteCoordinator : IAsyncDisposable
{
    /// <summary>同一连接外部事务可重复写同一逻辑表；弱键不延长客户端生命周期。</summary>
    private static readonly ConditionalWeakTable<AdoProvider, Dictionary<string, SplitTableWriteCoordinator>> Owners = new();
    /// <summary>实现库发放的锁最多释放一次。</summary>
    private IAsyncDisposable? _lease;
    /// <summary>提交结果未知时关闭锁所属会话，防止尚未确定的数据与后续写入交错。</summary>
    private readonly DbConnection _connection;
    /// <summary>事务结束时移除所属连接的登记，不能误删后续事务的锁。</summary>
    private readonly AdoProvider _owner;
    /// <summary>重入键与实现库的锁身份一致。</summary>
    private readonly string _key;
    /// <summary>外部事务拥有锁后，方法退出不能代替事务结束。</summary>
    private bool _enlisted;

    /// <summary>保留真实会话及其锁，不拥有调用方客户端。</summary>
    private SplitTableWriteCoordinator(IAsyncDisposable lease, AdoProvider owner, string key)
    {
        _lease = lease;
        _connection = owner.DbConnection;
        _owner = owner;
        _key = key;
    }

    /// <summary>实现库取得锁后使目录和当前逻辑表计数重新读取；默认快速模式不增加命令。</summary>
    internal static async Task<SplitTableWriteCoordinator?> AcquireAsync(AdoProvider ado, string table, CancellationToken cancellationToken)
    {
        if (!ado.ConnectionConfig.CoordinateSplitTableWrites)
            return null;
        using var provider = DbProviderFactory.Create(ado.ConnectionConfig.DatabaseType);
        var key = provider.GetSplitTableWriteLockKey(table);
        if (Owners.TryGetValue(ado, out var held) && held.TryGetValue(key, out var existing))
        {
            SplitTableRuntime.Get(ado).ResetRowCounts(table);
            return existing;
        }
        var lease = await provider.AcquireSplitTableWriteLockAsync(ado, table, cancellationToken).ConfigureAwait(false);
#pragma warning disable CA2000 // 丢失范围之前释放对象
        var scope = new SplitTableWriteCoordinator(lease, ado, key);
#pragma warning restore CA2000 // 丢失范围之前释放对象
        if (ado.Transaction != null)
            scope.Enlist(ado);
        SplitTableRuntime.Get(ado).ResetRowCounts(table);
        return scope;
    }

    /// <summary>容量同步回调先完成，异步回调再关闭未知会话或释放锁。</summary>
    internal void Enlist(AdoProvider ado)
    {
        if (_enlisted)
            return;
        ado.EnlistTransactionCompletionAsync(async outcome =>
        {
            try
            {
                if (!outcome.OutcomeKnown)
                {
                    using var provider = DbProviderFactory.Create(_owner.ConnectionConfig.DatabaseType);
                    await provider.DiscardSplitTableWriteSessionAsync(_connection).ConfigureAwait(false);
                }
            }
            finally { await ReleaseAsync().ConfigureAwait(false); }
        });
        Owners.GetValue(ado, static _ => new(StringComparer.Ordinal))[_key] = this;
        _enlisted = true;
    }

    /// <summary>准备失败且尚无事务时立即释放；已有事务由完成回调收尾。</summary>
    public ValueTask DisposeAsync() => _enlisted ? ValueTask.CompletedTask : ReleaseAsync();

    /// <summary>原子分离锁引用，使失败清理和事务完成不会重复解锁。</summary>
    private async ValueTask ReleaseAsync()
    {
        var lease = Interlocked.Exchange(ref _lease, null);
        try
        {
            if (lease != null)
                await lease.DisposeAsync().ConfigureAwait(false);
        }
        finally
        {
            if (Owners.TryGetValue(_owner, out var held) && held.TryGetValue(_key, out var current) && ReferenceEquals(current, this))
            {
                held.Remove(_key);
                if (held.Count == 0)
                    Owners.Remove(_owner);
            }
        }
    }
}
