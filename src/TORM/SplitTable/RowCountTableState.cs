namespace TORM;

/// <summary>同一数据库、逻辑表及容量上限共享的桶计数，包含尚未完成事务的预留。</summary>
internal sealed class RowCountTableState
{
    /// <summary>容量由协调域键确定，归还和发放使用同一个上限维护可写索引。</summary>
    private readonly int _maxRowCount;
    /// <summary>首次计数与批次预留串行化，其它逻辑表使用自己的信号量。</summary>
    internal readonly SemaphoreSlim Gate = new(1, 1);
    /// <summary>计数修改使用短同步区，事务完成时无需等待数据库访问。</summary>
    internal readonly object Sync = new();
    /// <summary>保留本次协调域中所有被预留的桶，失败后可回收早期桶的空位。</summary>
    internal readonly Dictionary<int, int> Counts = new();
    /// <summary>仅保存还有空位的桶，避免每段分配都从首桶遍历所有已满桶。</summary>
    internal readonly SortedSet<int> WritableIndexes = new();
    /// <summary>没有空位时直接推进编号，不为获取最大编号遍历全部计数。</summary>
    internal int HighestIndex;
    /// <summary>只有目录与当前桶计数均读取成功后才发布初始化结果。</summary>
    internal bool Initialized;

    /// <summary>计数和可写索引共同归属当前容量策略，初始化前尚无数据库快照。</summary>
    internal RowCountTableState(int maxRowCount) => _maxRowCount = maxRowCount;

    /// <summary>调用方持有短同步锁时同时修改计数和可写索引，回滚归还旧桶后仍按最早可写桶分配。</summary>
    internal void SetCount(int index, int count)
    {
        Counts[index] = count;
        HighestIndex = Math.Max(HighestIndex, index);
        if (count < _maxRowCount)
            WritableIndexes.Add(index);
        else
            WritableIndexes.Remove(index);
    }
}
