//------------------------------------------------------------------------------
//  此代码版权声明为全文件覆盖，如有原作者特别声明，会在下方手动补充
//  此代码版权（除特别声明外的代码）归作者本人Diego所有
//  源代码使用协议遵循本仓库的开源协议及附加协议
//  Gitee源代码仓库：https://gitee.com/diego2098/ThingsGateway
//  Github源代码仓库：https://github.com/kimdiego2098/ThingsGateway
//  使用文档：https://runtime.thingsgateway.cn/
//  QQ群：605534569
//------------------------------------------------------------------------------

using System.Data.Common;

namespace TORM;

/// <summary>
/// ADO.NET 操作接口
/// </summary>
public interface IAdo : IAsyncDisposable, IDisposable
{
    /// <summary>
    /// AOP拦截器
    /// </summary>
    AopProvider Aop { get; }

    /// <summary>
    /// 连接配置
    /// </summary>
    ConnectionConfig ConnectionConfig { get; }

    /// <summary>
    /// 创建数据库连接
    /// </summary>
    DbConnection CreateConnection();

    /// <summary>
    /// 获取已打开的连接
    /// </summary>
    Task<DbConnection> GetOpenedConnectionAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// 执行非查询SQL
    /// </summary>
    Task<int> ExecuteNonQueryAsync(string sql, DbParameter[]? parameters = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// 执行查询返回DataReader
    /// </summary>
    Task<DbDataReader> ExecuteReaderAsync(string sql, DbParameter[]? parameters = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// 执行查询返回标量值
    /// </summary>
    Task<object?> ExecuteScalarAsync(string sql, DbParameter[]? parameters = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// 创建参数
    /// </summary>
    DbParameter CreateParameter(string parameterName, object parameterValue);

    /// <summary>
    /// 当前活跃事务，无事务时为null
    /// </summary>
    DbTransaction? Transaction { get; }

    /// <summary>
    /// 当前数据库连接，可能未打开
    /// </summary>
    DbConnection DbConnection { get; }

    /// <summary>
    /// 开始事务
    /// </summary>
    Task BeginTransactionAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// 提交事务
    /// </summary>
    Task CommitTransactionAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// 回滚事务
    /// </summary>
    Task RollbackTransactionAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// 执行非查询SQL,可以传入DbCommand对象，支持更复杂的命令配置
    /// </summary>
    Task<int> ExecuteNonQueryAsync(DbCommand? command, DbParameter[]? parameters = null, CancellationToken cancellationToken = default);
}
