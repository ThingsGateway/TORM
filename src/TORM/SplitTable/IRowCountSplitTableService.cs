//------------------------------------------------------------------------------
//  此代码版权声明为全文件覆盖，如有原作者特别声明，会在下方手动补充
//  此代码版权（除特别声明外的代码）归作者本人Diego所有
//  源代码使用协议遵循本仓库的开源协议及附加协议
//  Gitee源代码仓库：https://gitee.com/diego2098/ThingsGateway
//  Github源代码仓库：https://github.com/kimdiego2098/ThingsGateway
//  使用文档：https://runtime.thingsgateway.cn/
//  QQ群：605534569
//------------------------------------------------------------------------------

namespace TORM;

/// <summary>
/// 记录数分表服务接口，支持按记录数自动分表
/// </summary>
public interface IRowCountSplitTableService
{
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
    Task<string> GetTableNameAsync(string baseTableName, IAdo ado, CancellationToken cancellationToken = default);

    /// <summary>
    /// 获取所有分表名
    /// </summary>
    /// <param name="baseTableName">基础表名</param>
    /// <param name="ado">数据库访问对象</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns>所有分表名列表</returns>
    Task<IReadOnlyList<string>> GetTableNamesAsync(string baseTableName, IAdo ado, CancellationToken cancellationToken = default);

    /// <summary>
    /// 通知服务指定表已插入指定数量的记录（用于优化缓存）
    /// </summary>
    /// <param name="tableName">表名</param>
    /// <param name="count">插入的记录数</param>
    void NotifyInserted(string tableName, int count);
}

internal readonly record struct RowCountTableReservation(string TableName, int Count);

internal interface IRowCountSplitTableReservationService
{
    Task<IReadOnlyList<RowCountTableReservation>> ReserveTablesAsync(
        string baseTableName,
        int requestedCount,
        IAdo ado,
        CancellationToken cancellationToken = default);

    void ReleaseReservation(string tableName, int count);
}
