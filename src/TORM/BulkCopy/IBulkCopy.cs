//------------------------------------------------------------------------------
//  此代码版权声明为全文件覆盖，如有原作者特别声明，会在下方手动补充
//  此代码版权（除特别声明外的代码）归作者本人Diego所有
//  源代码使用协议遵循本仓库的开源协议及附加协议
//  Gitee源代码仓库：https://gitee.com/diego2098/ThingsGateway
//  Github源代码仓库：https://github.com/kimdiego2098/ThingsGateway
//  使用文档：https://runtime.thingsgateway.cn/
//  QQ群：605534569
//------------------------------------------------------------------------------

using System.Linq.Expressions;

namespace TORM;

/// <summary>
/// 大数据批量操作接口
/// </summary>
public interface IBulkCopy<T> where T : class
{
    /// <summary>
    /// 每批次行数
    /// </summary>
    int BatchSize { get; set; }

    /// <summary>
    /// 指定批量更新或合并时写入的列；批量合并新增记录仍写入全部可插入列
    /// </summary>
    IBulkCopy<T> UpdateColumns(params string[] columns);

    /// <summary>
    /// 指定批量更新或合并时写入的列；批量合并新增记录仍写入全部可插入列
    /// </summary>
    IBulkCopy<T> UpdateColumns(Expression<Func<T, object>> expression);

    /// <summary>
    /// 指定判断记录是否存在的条件列（替代默认的主键匹配）
    /// </summary>
    IBulkCopy<T> WhereColumns(params string[] columns);

    /// <summary>
    /// 指定判断记录是否存在的条件列（Lambda表达式，替代默认的主键匹配）
    /// </summary>
    IBulkCopy<T> WhereColumns(Expression<Func<T, object>> expression);

    /// <summary>
    /// 指定操作的表名（用于分表场景）
    /// </summary>
    IBulkCopy<T> As(string tableName);

    /// <summary>
    /// 启用分表自动路由（根据实体配置的分表策略自动路由到正确的表）
    /// <para>时间分表：根据实体中的时间字段值确定表名</para>
    /// <para>记录数分表：自动查询当前应该写入的表</para>
    /// <para>混合分表：先按时间分表，再按记录数分表</para>
    /// </summary>
    IBulkCopy<T> SplitTable();

    /// <summary>
    /// 大数据批量插入
    /// </summary>
    Task<int> BulkInsertAsync(IEnumerable<T> entities, CancellationToken cancellationToken = default);

    /// <summary>
    /// 大数据批量更新
    /// </summary>
    Task<int> BulkUpdateAsync(IEnumerable<T> entities, CancellationToken cancellationToken = default);

    /// <summary>
    /// 大数据批量插入或更新
    /// </summary>
    Task<int> BulkMergeAsync(IEnumerable<T> entities, CancellationToken cancellationToken = default);
    /// <summary>
    /// 分页批次处理（适用于极大数据量，分批次执行以降低内存压力）
    /// </summary>
    /// <param name="size"></param>
    /// <returns></returns>
    IBulkCopy<T> Page(int size);
}
