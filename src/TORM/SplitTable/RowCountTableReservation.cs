namespace TORM;

/// <summary>一个物理桶的容量租约，成功、失败和事务回滚只释放各自仍持有的额度。</summary>
internal sealed class RowCountTableReservation : IRowCountTableReservation
{
    /// <summary>租约始终引用发放时的计数状态，不受后续缓存替换影响。</summary>
    private readonly RowCountTableState _state;
    /// <summary>用于在原桶计数中归还额度。</summary>
    private readonly int _index;
    /// <summary>尚计入状态的额度，原子交换保证重复收尾无副作用。</summary>
    private int _held;
    /// <summary>已执行的租约由事务完成回调负责，不再作为未执行尾部回收。</summary>
    private bool _completed;
    /// <summary>已开始执行的额度归事务所有，写入异常不能提前释放。</summary>
    private bool _enlisted;
    /// <summary>物理表名由逻辑前缀和已验证的桶编号构成。</summary>
    public string TableName { get; }
    /// <summary>本次输入中分配给该桶的记录数。</summary>
    public int Count { get; }

    /// <summary>记录已在状态中预留的额度，本构造函数不重复计数。</summary>
    internal RowCountTableReservation(string tableName, int count, RowCountTableState state, int index)
    {
        TableName = tableName;
        Count = count;
        _held = count;
        _state = state;
        _index = index;
    }

    /// <summary>先登记再执行数据命令，覆盖部分执行后抛错但外部事务未回滚的情况。</summary>
    public void Enlist(AdoProvider ado)
    {
        if (_enlisted)
            return;
        if (ado.Transaction == null)
            throw new InvalidOperationException("A reservation must enlist before executing transactional writes.");
        ado.EnlistTransactionCompletion(outcome =>
        {
            if (outcome.OutcomeKnown && !outcome.Committed)
                Release(Interlocked.Exchange(ref _held, 0));
        });
        _enlisted = true;
    }

    /// <summary>按真实影响行数回收剩余配额，重复完成不会再次修改额度。</summary>
    public void Complete(int affected, AdoProvider ado)
    {
        if (_completed)
            return;
        if (ado.Transaction != null)
            Enlist(ado);
        var retained = Math.Clamp(affected, 0, Count);
        Release(Interlocked.Exchange(ref _held, retained) - retained);
        _completed = true;
    }

    /// <summary>失败、取消或准备阶段中断时回收尚未交给事务的整段预留。</summary>
    public void ReleasePending()
    {
        if (!_completed && !_enlisted)
            Release(Interlocked.Exchange(ref _held, 0));
    }

    /// <summary>归还发放时的桶计数，滚到新桶不会丢失旧桶的预留。</summary>
    private void Release(int count)
    {
        if (count <= 0)
            return;
        lock (_state.Sync)
            _state.SetCount(_index, Math.Max(0, _state.Counts[_index] - count));
    }
}
