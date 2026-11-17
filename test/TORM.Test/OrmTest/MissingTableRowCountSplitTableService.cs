namespace TGateway.Test.OrmTest;

/// <summary>返回指定缺失物理表，验证读取、更新及删除会传播真实数据库错误。</summary>
internal sealed class MissingTableRowCountSplitTableService(string tableName) : IRowCountSplitTableService
{
    /// <summary>使用有效容量，使错误确实来自缺失物理表。</summary>
    public int MaxRowCount => 10;

    /// <summary>此替身只用于已有表定位，禁止在测试中意外进入写入分配。</summary>
    public Task<IReadOnlyList<IRowCountTableReservation>> ReserveTablesAsync(
        string baseTableName, int requestedCount, AdoProvider ado, CancellationToken cancellationToken = default)
        => throw new NotSupportedException("This fixture only supplies a missing read target.");

    /// <summary>返回不存在的候选写入表，不触发额外元数据查询。</summary>
    public Task<string> GetTableNameAsync(string baseTableName, AdoProvider ado, CancellationToken cancellationToken = default)
        => Task.FromResult(tableName);

    /// <summary>故意保留缺失表，使调用方不能将数据库错误吞为零行。</summary>
    public Task<IReadOnlyList<string>> GetTableNamesAsync(string baseTableName, AdoProvider ado, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<string>>([tableName]);

    /// <summary>不持有容量状态，读取场景无需接收写入通知。</summary>
    public void NotifyInserted(string tableName, int count, AdoProvider ado) { }
}
