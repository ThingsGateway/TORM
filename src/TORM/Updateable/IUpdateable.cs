//------------------------------------------------------------------------------
//  此代码版权声明为全文件覆盖，如有原作者特别声明，会在下方手动补充
//  此代码版权（除特别声明外的代码）归作者本人Diego所有
//  源代码使用协议遵循本仓库的开源协议及附加协议
//  Gitee源代码仓库：https://gitee.com/diego2098/ThingsGateway
//  Github源代码仓库：https://github.com/kimdiego2098/ThingsGateway
//  使用文档：https://thingsgateway.cn/
//  QQ群：605534569
//------------------------------------------------------------------------------

using System.Linq.Expressions;

namespace TORM;

/// <summary>
/// 更新操作接口
/// </summary>
public interface IUpdateable<T> : IBatchSqlString where T : class
{
    /// <summary>
    /// 指定更新列
    /// </summary>
    IUpdateable<T> UpdateColumns(params string[] columns);

    /// <summary>
    /// 指定更新列（Lambda表达式）
    /// </summary>
    IUpdateable<T> UpdateColumns(Expression<Func<T, object>> expression);

    /// <summary>
    /// 忽略列
    /// </summary>
    IUpdateable<T> IgnoreColumns(params string[] columns);

    /// <summary>
    /// 忽略列（Lambda表达式）
    /// </summary>
    IUpdateable<T> IgnoreColumns(Expression<Func<T, object>> expression);

    /// <summary>
    /// 指定用于生成WHERE条件的列
    /// </summary>
    IUpdateable<T> WhereColumns(params string[] columns);

    /// <summary>
    /// 指定用于生成WHERE条件的列（Lambda表达式）
    /// </summary>
    IUpdateable<T> WhereColumns(Expression<Func<T, object>> expression);

    /// <summary>
    /// 按主键作为WHERE条件（默认行为）
    /// </summary>
    IUpdateable<T> WhereByPrimaryKey();

    /// <summary>
    /// 自定义WHERE条件（原始SQL片段）
    /// </summary>
    IUpdateable<T> Where(string whereClause);

    /// <summary>
    /// 自定义WHERE条件（Lambda表达式）
    /// </summary>
    IUpdateable<T> Where(Expression<Func<T, bool>> expression);

    /// <summary>
    /// 指定操作的表名（用于分表场景）
    /// </summary>
    IUpdateable<T> As(string tableName);

    /// <summary>
    /// 设置分批次大小，用于批量更新时分批生成SQL
    /// </summary>
    IUpdateable<T> BatchSize(int batchSize);

    /// <summary>
    /// 执行更新，返回影响行数
    /// </summary>
    Task<int> ExecuteAsync(CancellationToken cancellationToken = default);


    /// <summary>
    /// 直接设置更新值（支持匿名对象或实体）
    /// </summary>
    IUpdateable<T> SetColumns(Expression<Func<T, T>> columns);
}
