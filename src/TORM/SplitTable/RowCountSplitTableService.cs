using System.Globalization;

namespace TORM;

/// <summary>按数据库协调域维护容量；同进程同库客户端共享预留，不把进程内锁视作跨进程容量保证。</summary>
public sealed class RowCountSplitTableService : IRowCountSplitTableService
{
    /// <summary>此策略的每个物理桶容量，参与共享状态键。</summary>
    private readonly int _maxRowCount;

    /// <summary>容量必须为正数，避免无法推进的写入循环。</summary>
    public RowCountSplitTableService(int maxRowCount)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxRowCount);
        _maxRowCount = maxRowCount;
    }

    /// <summary>返回当前策略的物理桶容量上限。</summary>
    public int MaxRowCount => _maxRowCount;

    /// <summary>内置策略的目录以十进制桶编号命名，允许直接筛选完整目录。</summary>
    public bool UsesNumericTableSuffix => true;

    /// <summary>读取可写桶而不预留；实际批量写入使用一次性租约。</summary>
    public async Task<string> GetTableNameAsync(string baseTableName, AdoProvider ado, CancellationToken cancellationToken = default)
    {
        var state = GetState(baseTableName, ado);
        await state.Gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await InitializeAsync(state, baseTableName, ado, cancellationToken).ConfigureAwait(false);
            lock (state.Sync)
                return $"{baseTableName}_{GetAvailableIndex(state)}";
        }
        finally { state.Gate.Release(); }
    }

    /// <summary>只返回真实存在且严格符合前缀和桶编号规则的表，不为读取虚构空桶。</summary>
    public Task<IReadOnlyList<string>> GetTableNamesAsync(string baseTableName, AdoProvider ado, CancellationToken cancellationToken = default)
        => SplitTableResolver.GetExistingRowTablesAsync(baseTableName, ado, cancellationToken);

    /// <summary>自定义逐块写入通知必须携带数据库归属，避免同名表污染其它数据库。</summary>
    public void NotifyInserted(string tableName, int count, AdoProvider ado)
    {
        if (count == 0)
            return;
        var separator = tableName.LastIndexOf('_');
        if (separator <= 0 || !TryIndex(tableName.AsSpan(separator + 1), out var index))
            return;
        var state = GetState(tableName[..separator], ado);
        lock (state.Sync)
            state.SetCount(index, Math.Max(0, state.Counts.GetValueOrDefault(index) + count));
    }

    /// <summary>整批预留在同一逻辑表的同步区内完成，多个连接不会分别使用旧计数。</summary>
    public async Task<IReadOnlyList<IRowCountTableReservation>> ReserveTablesAsync(
        string baseTableName, int requestedCount, AdoProvider ado, CancellationToken cancellationToken = default)
    {
        if (requestedCount <= 0)
            return [];
        var state = GetState(baseTableName, ado);
        await state.Gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await InitializeAsync(state, baseTableName, ado, cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            lock (state.Sync)
            {
                var result = new List<IRowCountTableReservation>();
                try
                {
                    while (requestedCount > 0)
                    {
                        var index = GetAvailableIndex(state);
                        var current = state.Counts.GetValueOrDefault(index);
                        var count = Math.Min(requestedCount, _maxRowCount - current);
                        state.SetCount(index, current + count);
                        result.Add(new RowCountTableReservation($"{baseTableName}_{index}", count, state, index));
                        requestedCount -= count;
                    }
                    return result;
                }
                catch
                {
                    foreach (var lease in result)
                        lease.ReleasePending();
                    throw;
                }
            }
        }
        finally { state.Gate.Release(); }
    }

    /// <summary>共享键包含物理逻辑前缀和容量，数据库及连接选项由协调域隔离。</summary>
    private RowCountTableState GetState(string baseTableName, AdoProvider ado)
        => SplitTableRuntime.Get(ado).RowCounts.GetOrAdd((baseTableName, _maxRowCount), static key => new RowCountTableState(key.Limit));

    /// <summary>优先回填失败预留留下的空位，没有空位时再推进编号。</summary>
    private static int GetAvailableIndex(RowCountTableState state)
    {
        if (state.WritableIndexes.Count > 0)
            return state.WritableIndexes.Min;
        return state.Counts.Count == 0 ? 1 : checked(state.HighestIndex + 1);
    }

    /// <summary>只统计实际最新桶；数据库错误和取消不能被解释成空表。</summary>
    private async Task InitializeAsync(RowCountTableState state, string baseTableName, AdoProvider ado, CancellationToken cancellationToken)
    {
        if (state.Initialized)
            return;
        var tables = await GetTableNamesAsync(baseTableName, ado, cancellationToken).ConfigureAwait(false);
        var latest = -1;
        foreach (var table in tables)
            if (TryIndex(table.AsSpan(baseTableName.Length + 1), out var index))
                latest = Math.Max(latest, index);
        var count = 0;
        if (latest >= 0)
        {
            using var provider = DbProviderFactory.Create(ado.ConnectionConfig.DatabaseType);
            var scalar = await ado.ExecuteScalarAsync($"SELECT COUNT(*) FROM {provider.QuoteName($"{baseTableName}_{latest}")}", null, cancellationToken).ConfigureAwait(false);
            count = scalar is null or DBNull ? 0 : Convert.ToInt32(scalar);
        }
        lock (state.Sync)
        {
            if (latest >= 0)
                state.SetCount(latest, count);
            state.Initialized = true;
        }
    }

    /// <summary>拒绝正负号、空白和负数，只接受十进制桶编号。</summary>
    private static bool TryIndex(ReadOnlySpan<char> suffix, out int index)
        => int.TryParse(suffix, NumberStyles.None, CultureInfo.InvariantCulture, out index) && index >= 0;
}
