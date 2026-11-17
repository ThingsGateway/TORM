namespace TGateway.Test.OrmTest;

/// <summary>通过公开租约契约包装真实分配器，可模拟自定义服务返回错误额度。</summary>
internal sealed class CustomReservationSplitTableService(int limit) : IRowCountSplitTableService
{
    /// <summary>容量状态仍由真实服务维护，测试不会伪造数据库结果。</summary>
    private readonly RowCountSplitTableService _inner = new(limit);
    /// <summary>多发一条额度用于验证执行器在任何写入之前拒绝不完整契约。</summary>
    internal bool InvalidAllocation { get; set; }
    /// <summary>公开策略上限与被包装服务一致。</summary>
    public int MaxRowCount => _inner.MaxRowCount;
    /// <summary>包装服务保留数字后缀语义，公共层应按能力读取混合目录，不依赖其具体类型。</summary>
    public bool UsesNumericTableSuffix => _inner.UsesNumericTableSuffix;
    /// <summary>错误模式多预留一条，失败后所有真实额度仍应被回收。</summary>
    public Task<IReadOnlyList<IRowCountTableReservation>> ReserveTablesAsync(string baseTableName, int requestedCount,
        AdoProvider ado, CancellationToken cancellationToken = default)
        => _inner.ReserveTablesAsync(baseTableName, requestedCount + (InvalidAllocation ? 1 : 0), ado, cancellationToken);
    /// <summary>候选写入表复用真实计数。</summary>
    public Task<string> GetTableNameAsync(string baseTableName, AdoProvider ado, CancellationToken cancellationToken = default)
        => _inner.GetTableNameAsync(baseTableName, ado, cancellationToken);
    /// <summary>读取只返回真实存在的物理表。</summary>
    public Task<IReadOnlyList<string>> GetTableNamesAsync(string baseTableName, AdoProvider ado, CancellationToken cancellationToken = default)
        => _inner.GetTableNamesAsync(baseTableName, ado, cancellationToken);
    /// <summary>显式通知继续携带数据库归属。</summary>
    public void NotifyInserted(string tableName, int count, AdoProvider ado) => _inner.NotifyInserted(tableName, count, ado);
}
