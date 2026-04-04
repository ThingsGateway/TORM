//------------------------------------------------------------------------------
//  此代码版权声明为全文件覆盖，如有原作者特别声明，会在下方手动补充
//  此代码版权（除特别声明外的代码）归作者本人Diego所有
//  源代码使用协议遵循本仓库的开源协议及附加协议
//  Gitee源代码仓库：https://gitee.com/diego2098/ThingsGateway
//  Github源代码仓库：https://github.com/kimdiego2098/ThingsGateway
//  使用文档：https://thingsgateway.cn/
//  QQ群：605534569
//------------------------------------------------------------------------------

namespace TORM;

/// <summary>
/// 插入操作接口
/// </summary>
public interface IInsertable<T> : IBatchSqlString where T : class
{
    /// <summary>
    /// 指定插入列
    /// </summary>
    IInsertable<T> InsertColumns(params string[] columns);

    /// <summary>
    /// 忽略列
    /// </summary>
    IInsertable<T> IgnoreColumns(params string[] columns);

    /// <summary>
    /// 指定操作的表名（用于分表场景覆盖默认表名）
    /// </summary>
    IInsertable<T> As(string tableName);

    /// <summary>
    /// 设置分批次大小，用于批量插入时分批生成SQL
    /// </summary>
    IInsertable<T> BatchSize(int batchSize);

    /// <summary>
    /// 执行插入，返回影响行数
    /// </summary>
    Task<int> ExecuteAsync(CancellationToken cancellationToken = default);
    /// <summary>
    /// 执行插入，返回自增ID
    /// </summary>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    Task<long> ExecuteReturnIdentityAsync(CancellationToken cancellationToken = default);
}
