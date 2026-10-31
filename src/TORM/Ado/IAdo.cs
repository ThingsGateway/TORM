

using System.Data;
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

    /// <summary>将状态确认登记到当前事务；提交或回滚失败时明确报告结果未知，不能当作已回滚。</summary>
    void EnlistTransactionCompletion(Action<TransactionOutcome> completion);

    /// <summary>登记需要异步释放的事务参与者；事务完成及 DisposeAsync 会等待所有参与者收尾。</summary>
    void EnlistTransactionCompletionAsync(Func<TransactionOutcome, ValueTask> completion);

    /// <summary>
    /// 当前数据库连接，可能未打开
    /// </summary>
    DbConnection DbConnection { get; }

    /// <summary>
    /// 按指定隔离级别开始事务；未指定时使用提供程序默认级别，不支持的级别直接报错。
    /// </summary>
    Task BeginTransactionAsync(CancellationToken cancellationToken = default, IsolationLevel isolationLevel = IsolationLevel.Unspecified);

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

/// <summary>事务完成的可观察结果；结果未知时容量预留必须保守保留。</summary>
/// <param name="Committed">是否已确认提交成功。</param>
/// <param name="OutcomeKnown">是否确认数据库最终状态。</param>
public readonly record struct TransactionOutcome(bool Committed, bool OutcomeKnown);
