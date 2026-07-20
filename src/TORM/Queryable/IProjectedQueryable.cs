//------------------------------------------------------------------------------
//  此代码版权声明为全文件覆盖，如有原作者特别声明，会在下方手动补充
//  此代码版权（除特别声明外的代码）归作者本人Diego所有
//  源代码使用协议遵循本仓库的开源协议及附加协议
//  Gitee源代码仓库：https://gitee.com/diego2098/ThingsGateway
//  Github源代码仓库：https://github.com/kimdiego2098/ThingsGateway
//  使用文档：https://runtime.thingsgateway.cn/
//  QQ群：605534569
//------------------------------------------------------------------------------

namespace TORM
{
    /// <summary>
    /// 投影查询接口
    /// </summary>
    /// <typeparam name="TTarget">目标类型</typeparam>
    public interface IProjectedQueryable<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TTarget>
    {
        /// <summary>
        /// 指定用于查询的表名（支持分表场景）
        /// </summary>
        /// <param name="tableName">实际表名</param>
        IProjectedQueryable<TTarget> As(string tableName);

        /// <summary>
        /// 将单列投影结果强制转换为指定类型（内部用于单列投影）
        /// </summary>
        /// <param name="type">目标类型</param>
        IProjectedQueryable<TTarget> Cast([DynamicallyAccessedMembers((DynamicallyAccessedMemberTypes)(-1))] Type type);

        /// <summary>
        /// 执行查询并返回第一条记录或默认值
        /// </summary>
        /// <param name="cancellationToken">取消令牌</param>
        Task<TTarget?> FirstAsync(CancellationToken cancellationToken = default);

        /// <summary>
        /// 添加ORDER BY（多字段，格式："字段1 asc|desc"）
        /// </summary>
        /// <param name="sortFields">排序字段集合</param>
        IProjectedQueryable<TTarget> OrderBy(IEnumerable<string> sortFields);

        /// <summary>
        /// 添加ORDER BY（升序）
        /// </summary>
        /// <param name="orderByClause">排序字段（例如："Name"）</param>
        IProjectedQueryable<TTarget> OrderBy(string orderByClause);

        /// <summary>
        /// 添加ORDER BY（降序）
        /// </summary>
        /// <param name="orderByClause">排序字段（例如："Name"）</param>
        IProjectedQueryable<TTarget> OrderByDescending(string orderByClause);

        /// <summary>
        /// 跳过指定条数（用于分页）
        /// </summary>
        /// <param name="count">要跳过的记录数</param>
        IProjectedQueryable<TTarget> Skip(int count);

        /// <summary>
        /// 限制返回记录数（用于分页或取前N条）
        /// </summary>
        /// <param name="count">返回的记录数</param>
        IProjectedQueryable<TTarget> Take(int count);

        /// <summary>
        /// 去重查询
        /// </summary>
        IProjectedQueryable<TTarget> Distinct();

        /// <summary>
        /// 流式异步枚举查询结果（逐行返回）
        /// </summary>
        /// <param name="cancellationToken">取消令牌</param>
        IAsyncEnumerable<TTarget> ToAsyncEnumerable(CancellationToken cancellationToken = default);

        /// <summary>
        /// 执行查询并以HashSet返回结果（去重）
        /// </summary>
        /// <param name="cancellationToken">取消令牌</param>
        Task<HashSet<TTarget>> ToHashSetAsync(CancellationToken cancellationToken = default);

        /// <summary>
        /// 执行查询并以列表返回结果
        /// </summary>
        /// <param name="cancellationToken">取消令牌</param>
        Task<List<TTarget>> ToListAsync(CancellationToken cancellationToken = default);

        /// <summary>
        /// 分页查询，返回带总数的分页结果
        /// </summary>
        /// <param name="pageNumber">页码（从1开始）</param>
        /// <param name="pageSize">每页条数</param>
        /// <param name="cancellationToken">取消令牌</param>
        Task<PagedList<TTarget>> ToPageListAsync(int pageNumber, int pageSize, CancellationToken cancellationToken = default);

        /// <summary>
        /// 获取将要执行的SQL字符串及对应参数（不执行）
        /// </summary>
        (string Sql, Dictionary<string, object?> Parameters) ToSql();

        /// <summary>
        /// 添加WHERE条件（原始SQL片段）
        /// </summary>
        /// <param name="whereClause">WHERE子句（不含WHERE关键字）</param>
        /// <param name="parameters">参数列表</param>
        IProjectedQueryable<TTarget> Where(string whereClause, params (string ParameterName, object? ParameterValue)[] parameters);

        #region 聚合方法

        /// <summary>
        /// 聚合查询：求和（返回投影查询，需配合 ToListAsync/FirstOrDefaultAsync 使用）
        /// </summary>
        IProjectedQueryable<TResult> Sum<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TResult>();

        /// <summary>
        /// 聚合查询：平均值（返回投影查询，需配合 ToListAsync/FirstOrDefaultAsync 使用）
        /// </summary>
        IProjectedQueryable<TResult> Avg<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TResult>();

        /// <summary>
        /// 聚合查询：最大值（返回投影查询，需配合 ToListAsync/FirstOrDefaultAsync 使用）
        /// </summary>
        IProjectedQueryable<TResult> Max<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TResult>();

        /// <summary>
        /// 聚合查询：最小值（返回投影查询，需配合 ToListAsync/FirstOrDefaultAsync 使用）
        /// </summary>
        IProjectedQueryable<TResult> Min<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TResult>();

        /// <summary>
        /// 聚合查询：计数（返回投影查询，需配合 ToListAsync/FirstOrDefaultAsync 使用）
        /// </summary>
        IProjectedQueryable<int> Count();

        #endregion
    }
}