namespace TORM;

/// <summary>自定义和内置策略共用的批次额度；所有收尾操作必须可重复调用。</summary>
public interface IRowCountTableReservation
{
    /// <summary>本段输入实际写入的物理表，不是待再次解析的逻辑表。</summary>
    string TableName { get; }

    /// <summary>本段预留的输入条数，必须为正且所有段的和等于请求条数。</summary>
    int Count { get; }

    /// <summary>执行写入前绑定事务，即使驱动抛错后调用方仍提交，也不得提前再次发放可能已写入的额度。</summary>
    void Enlist(AdoProvider ado);

    /// <summary>按真实写入数归还剩余额度；已写入额度绑定当前事务，已知回滚归还、未知结果保守保留。</summary>
    void Complete(int affected, AdoProvider ado);

    /// <summary>归还尚未交给事务的额度；成功交给事务的部分由事务结果负责收尾。</summary>
    void ReleasePending();
}
