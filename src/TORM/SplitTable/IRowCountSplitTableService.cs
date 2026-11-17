

namespace TORM;

/// <summary>
/// 记录数分表服务接口，支持按记录数自动分表
/// </summary>
public interface IRowCountSplitTableService
{
    /// <summary>物理名称严格为逻辑前缀加非负十进制编号时可一次筛选真实目录，混合时间桶也无需逐桶查询；其它命名由服务自行解析。</summary>
    bool UsesNumericTableSuffix => false;

    /// <summary>一次预留整个输入批次；失败时由实现释放全部已发放额度，不得返回部分分配结果。</summary>
    Task<IReadOnlyList<IRowCountTableReservation>> ReserveTablesAsync(
        string baseTableName, int requestedCount, AdoProvider ado, CancellationToken cancellationToken = default);

    /// <summary>
    /// 每个分表的最大记录数
    /// </summary>
    int MaxRowCount { get; }

    /// <summary>
    /// 获取当前应该写入的表名（需要查询数据库获取当前记录数）
    /// </summary>
    /// <param name="baseTableName">基础表名（可能是时间分表后的表名）</param>
    /// <param name="ado">数据库访问对象</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns>完整的分表名</returns>
    Task<string> GetTableNameAsync(string baseTableName, AdoProvider ado, CancellationToken cancellationToken = default);

    /// <summary>
    /// 获取所有分表名
    /// </summary>
    /// <param name="baseTableName">基础表名</param>
    /// <param name="ado">数据库访问对象</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns>所有分表名列表</returns>
    Task<IReadOnlyList<string>> GetTableNamesAsync(string baseTableName, AdoProvider ado, CancellationToken cancellationToken = default);

    /// <summary>
    /// 通知指定数据库中表的行数变化，正数表示插入，负数表示事务回滚归还。
    /// </summary>
    /// <param name="tableName">表名</param>
    /// <param name="count">插入为正数，回滚归还为负数。</param>
    /// <param name="ado">行数变化所归属的数据库连接。</param>
    void NotifyInserted(string tableName, int count, AdoProvider ado);
}
