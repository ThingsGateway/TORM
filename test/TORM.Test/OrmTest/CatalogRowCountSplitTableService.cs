namespace TGateway.Test.OrmTest;

/// <summary>由调用方提供真实物理表目录，验证非数字命名策略的条件更新和删除。</summary>
internal sealed class CatalogRowCountSplitTableService(IReadOnlyList<string> tables) : IRowCountSplitTableService
{
    /// <summary>启用记录数分表入口；此夹具不发放写入额度。</summary>
    public int MaxRowCount => 1;

    /// <summary>本夹具只参与已有物理表的修改，意外进入插入分配时立即失败。</summary>
    public Task<IReadOnlyList<IRowCountTableReservation>> ReserveTablesAsync(
        string baseTableName, int requestedCount, AdoProvider ado, CancellationToken cancellationToken = default)
        => throw new NotSupportedException("This catalog only supports existing tables.");

    /// <summary>禁止修改用例通过候选写入接口绕过真实目录。</summary>
    public Task<string> GetTableNameAsync(string baseTableName, AdoProvider ado, CancellationToken cancellationToken = default)
        => throw new NotSupportedException("This catalog only supports existing tables.");

    /// <summary>返回本例已创建的物理表，既保留目录顺序也保留原始名称大小写。</summary>
    public Task<IReadOnlyList<string>> GetTableNamesAsync(string baseTableName, AdoProvider ado, CancellationToken cancellationToken = default)
        => Task.FromResult(tables);

    /// <summary>不拥有容量，意外发送插入通知时拒绝测试越界。</summary>
    public void NotifyInserted(string tableName, int count, AdoProvider ado)
        => throw new NotSupportedException("This catalog does not track inserts.");
}
