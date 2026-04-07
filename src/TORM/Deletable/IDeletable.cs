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
/// 删除操作接口
/// </summary>
public interface IDeleteable<T> : ISqlString where T : class
{
    /// <summary>
    /// 添加WHERE条件（原始SQL片段）
    /// </summary>
    IDeleteable<T> Where(string whereClause, params (string ParameterName, object? ParameterValue)[] parameters);

    /// <summary>
    /// 添加WHERE条件（Lambda表达式）
    /// </summary>
    IDeleteable<T> Where(Expression<Func<T, bool>> expression);

    /// <summary>
    /// 根据主键值删除
    /// </summary>
    IDeleteable<T> In(params object[] primaryKeyValues);

    /// <summary>
    /// 指定操作的表名（用于分表场景）
    /// </summary>
    IDeleteable<T> As(string tableName);

    /// <summary>
    /// 启用分表自动路由（根据实体中的分表字段值路由到正确的表）
    /// <para>时间分表：根据实体中的时间字段值确定表名</para>
    /// </summary>
    IDeleteable<T> SplitTable();

    /// <summary>
    /// 跨所有分表执行删除操作（时间分表可指定范围）
    /// <para>适用于条件删除场景，会遍历所有分表执行</para>
    /// </summary>
    /// <param name="startTime">开始时间（时间分表时可选）</param>
    /// <param name="endTime">结束时间（时间分表时可选）</param>
    IDeleteable<T> SplitByTime(DateTime? startTime = null, DateTime? endTime = null);

    /// <summary>
    /// 执行删除，返回影响行数
    /// </summary>
    Task<int> ExecuteAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// 是否使用参数化命令
    /// </summary>
    /// <param name="useParameterized"></param>
    void SetUseParameterized(bool useParameterized = true);
}
