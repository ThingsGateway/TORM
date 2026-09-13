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
/// 查询操作接口
/// </summary>
public interface IOrmQueryable<T> : ISqlString where T : class
{
    /// <summary>
    /// 添加WHERE条件（原始SQL片段）
    /// </summary>
    IOrmQueryable<T> Where(string whereClause, params (string ParameterName, object? ParameterValue)[] parameters);

    /// <summary>
    /// 添加WHERE条件（Lambda表达式）
    /// </summary>
    IOrmQueryable<T> Where(Expression<Func<T, bool>> expression);

    /// <summary>
    /// 添加WHERE条件（Lambda表达式）
    /// </summary>
    IOrmQueryable<T> WhereIF(bool whereif, Expression<Func<T, bool>> expression);

    /// <summary>
    /// 添加ORDER BY（升序）
    /// </summary>
    IOrmQueryable<T> OrderBy(string orderByClause);

    /// <summary>
    /// 添加ORDER BY（多字段排序，格式："字段1 asc|desc"，"字段2 asc|desc"）
    /// </summary>
    IOrmQueryable<T> OrderBy(IEnumerable<string> sortFields);

    /// <summary>
    /// 添加ORDER BY（升序，Lambda表达式）
    /// </summary>
    IOrmQueryable<T> OrderBy(Expression<Func<T, object>> expression);

    /// <summary>
    /// 添加ORDER BY（降序）
    /// </summary>
    IOrmQueryable<T> OrderByDescending(string orderByClause);

    /// <summary>
    /// 添加ORDER BY（降序，Lambda表达式）
    /// </summary>
    IOrmQueryable<T> OrderByDescending(Expression<Func<T, object>> expression);

    /// <summary>
    /// 指定查询列
    /// </summary>
    IOrmQueryable<T> Select(params string[] columns);

    /// <summary>
    /// 指定操作的表名（用于分表场景）
    /// </summary>
    IOrmQueryable<T> As(string tableName);

    /// <summary>
    /// 跨所有分表执行查询操作（时间分表可指定范围）
    /// <para>会遍历所有分表查询并合并结果</para>
    /// </summary>
    /// <param name="startTime">开始时间（时间分表时可选）</param>
    /// <param name="endTime">结束时间（时间分表时可选）</param>
    IOrmQueryable<T> Split(DateTime? startTime = null, DateTime? endTime = null);

    /// <summary>
    /// 取前N条
    /// </summary>
    IOrmQueryable<T> Take(int count);

    /// <summary>
    /// 跳过N条
    /// </summary>
    IOrmQueryable<T> Skip(int count);

    /// <summary>
    /// 执行查询，返回列表
    /// </summary>
    Task<List<T>> ToListAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// 执行查询，返回HashSet
    /// </summary>
    Task<HashSet<T>> ToHashSetAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// 分页查询，返回带总数的分页结果
    /// </summary>
    Task<PagedList<T>> ToPageListAsync(int pageNumber, int pageSize, CancellationToken cancellationToken = default);

    /// <summary>
    /// 执行查询，返回第一条或默认值
    /// </summary>
    Task<T?> FirstAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// 执行查询，返回数量
    /// </summary>
    Task<int> CountAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// 执行查询，判断是否存在
    /// </summary>
    Task<bool> AnyAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// 执行查询，返回指定列的最大值；空结果集返回空值
    /// </summary>
    /// <typeparam name="TColumn">聚合列的 CLR 类型。</typeparam>
    /// <param name="columnSelector">聚合目标列。</param>
    /// <param name="cancellationToken">数据库读取取消令牌。</param>
    Task<TColumn?> MaxAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TColumn>(
        Expression<Func<T, TColumn>> columnSelector, CancellationToken cancellationToken = default) where TColumn : struct;

    /// <summary>
    /// 执行查询，返回指定列的最小值；空结果集返回空值
    /// </summary>
    /// <typeparam name="TColumn">聚合列的 CLR 类型。</typeparam>
    /// <param name="columnSelector">聚合目标列。</param>
    /// <param name="cancellationToken">数据库读取取消令牌。</param>
    Task<TColumn?> MinAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TColumn>(
        Expression<Func<T, TColumn>> columnSelector, CancellationToken cancellationToken = default) where TColumn : struct;

    /// <summary>
    /// 执行查询，返回指定列的合计值；空结果集返回空值
    /// </summary>
    /// <typeparam name="TColumn">聚合列的 CLR 类型。</typeparam>
    /// <param name="columnSelector">聚合目标列。</param>
    /// <param name="cancellationToken">数据库读取取消令牌。</param>
    Task<TColumn?> SumAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TColumn>(
        Expression<Func<T, TColumn>> columnSelector, CancellationToken cancellationToken = default) where TColumn : struct;

    /// <summary>
    /// 在数据库侧按时间桶聚合数值和状态，查询会保留已配置的表名、分表范围与筛选条件。
    /// </summary>
    /// <typeparam name="TValue">数值列的 CLR 类型。</typeparam>
    /// <param name="timeSelector">用于计算桶编号和桶内顺序的时间列。</param>
    /// <param name="valueSelector">需要聚合的数值列。</param>
    /// <param name="stateSelector">需要随时间桶聚合的布尔状态列。</param>
    /// <param name="query">时间桶起点、宽度、聚合方式和返回上限。</param>
    /// <param name="cancellationToken">数据库读取取消令牌。</param>
    /// <returns>按桶编号升序排列的聚合结果。</returns>
    Task<List<OrmTimeBucketResult<TValue>>> ToTimeBucketListAsync<TValue>(
        Expression<Func<T, DateTime>> timeSelector,
        Expression<Func<T, TValue>> valueSelector,
        Expression<Func<T, bool>> stateSelector,
        OrmTimeBucketQuery query,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// 去重查询
    /// </summary>
    IOrmQueryable<T> Distinct();

    /// <summary>
    /// 流式查询，逐行返回结果（IAsyncEnumerable）
    /// </summary>
    IAsyncEnumerable<T> ToAsyncEnumerable(CancellationToken cancellationToken = default);

    /// <summary>
    /// 指定查询列（Lambda表达式）
    /// </summary>
    IProjectedQueryable<T1> Select<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T1>(Expression<Func<T, T1>> expression);

    /// <summary>
    /// 指定查询列
    /// </summary>
    IProjectedQueryable<TTarget> Select<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TTarget>(params string[] columns);

    /// <summary>
    /// 设置是否使用参数化查询
    /// </summary>
    /// <param name="useParameterized">是否使用参数化查询</param>
    void SetUseParameterized(bool useParameterized = true);
}
