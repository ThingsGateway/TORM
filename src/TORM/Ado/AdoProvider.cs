
#pragma warning disable CA2100 // 检查 SQL 查询是否存在安全漏洞

using System.Data;
using System.Data.Common;

namespace TORM;

/// <summary>
/// ADO.NET 基础操作实现
/// <para>线程安全说明：此类持有单一 DbConnection，非线程安全。同一 OrmClient 实例不应在多线程中并发使用。</para>
/// <para>多线程场景请使用 OrmClient.CopyNew() 为每个线程创建独立实例。</para>
/// </summary>
public class AdoProvider : IAdo
{
    /// <summary>
    /// 数据库提供程序
    /// </summary>
    protected IDbProvider DbProvider { get; }
    private DbTransaction? _transaction;
    private int _disposed;
    /// <summary>事务结束前保留相关分表状态的确认动作，完成后一次性释放引用。</summary>
    private List<Action<TransactionOutcome>>? _transactionCompletions;
    /// <summary>异步资源在同步状态确认之后释放，跨进程锁不能早于容量及初始化状态完成。</summary>
    private List<Func<TransactionOutcome, ValueTask>>? _asyncTransactionCompletions;

    /// <summary>
    /// 构造函数
    /// </summary>
    /// <param name="config">连接配置</param>
    /// <param name="dbProvider">数据库提供程序</param>
    public AdoProvider(ConnectionConfig config, IDbProvider dbProvider)
    {
        ConnectionConfig = config;
        DbProvider = dbProvider;
        config.Aop ??= new AopProvider();
    }

    /// <inheritdoc/>
    public AopProvider Aop => ConnectionConfig.Aop!;

    /// <inheritdoc/>
    public ConnectionConfig ConnectionConfig { get; }

    /// <inheritdoc/>
    public DbTransaction? Transaction => _transaction;

    /// <summary>当前连接串行执行事务，状态确认必须归属现存事务，不能登记到下一次事务。</summary>
    public void EnlistTransactionCompletion(Action<TransactionOutcome> completion)
    {
        ArgumentNullException.ThrowIfNull(completion);
        if (_transaction == null)
            throw new InvalidOperationException("No active transaction to enlist.");
        (_transactionCompletions ??= new()).Add(completion);
    }

    /// <summary>异步参与者属于当前活动事务，不能挂到后续事务或在后台脱离连接生命周期。</summary>
    public void EnlistTransactionCompletionAsync(Func<TransactionOutcome, ValueTask> completion)
    {
        ArgumentNullException.ThrowIfNull(completion);
        if (_transaction == null)
            throw new InvalidOperationException("No active transaction to enlist.");
        (_asyncTransactionCompletions ??= new()).Add(completion);
    }

    /// <summary>先分离登记列表，再通知所有参与者，避免用户回调异常阻止其它状态释放。</summary>
    private async Task CompleteTransactionAsync(bool committed, bool outcomeKnown = true)
    {
        var callbacks = _transactionCompletions;
        var asyncCallbacks = _asyncTransactionCompletions;
        _transactionCompletions = null;
        _asyncTransactionCompletions = null;
        var outcome = new TransactionOutcome(committed, outcomeKnown);
        if (callbacks != null)
            foreach (var callback in callbacks)
            {
                try { callback(outcome); }
                catch (Exception exception) { System.Diagnostics.Debug.WriteLine(exception); }
            }
        if (asyncCallbacks != null)
            foreach (var callback in asyncCallbacks)
            {
                try { await callback(outcome).ConfigureAwait(false); }
                catch (Exception exception) { System.Diagnostics.Debug.WriteLine(exception); }
            }
    }

    /// <inheritdoc/>
    public DbConnection DbConnection { get; private set; }

    /// <inheritdoc/>
    public virtual DbConnection CreateConnection()
    {
        if (DbConnection != null)
        {
            if (DbConnection.State == ConnectionState.Broken)
            {
                DbConnection.Dispose();
                DbConnection = null;
            }
            else
            {
                return DbConnection;
            }
        }
        DbConnection = DbProvider.CreateConnection(ConnectionConfig.ConnectionString);
        return DbConnection;
    }

    /// <inheritdoc/>
    public virtual async Task<DbConnection> GetOpenedConnectionAsync(CancellationToken cancellationToken = default)
    {
        var connection = CreateConnection();
        if (connection.State == ConnectionState.Closed)
        {
            await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
            return connection;
        }
        if (connection.State == ConnectionState.Broken)
        {
            connection.Dispose();
            var newConnection = DbProvider.CreateConnection(ConnectionConfig.ConnectionString);
            try
            {
                await newConnection.OpenAsync(cancellationToken).ConfigureAwait(false);
            }
            catch
            {
                newConnection.Dispose();
                throw;
            }
            DbConnection = newConnection;
            return newConnection;
        }
        return connection;
    }

    /// <inheritdoc/>
    public virtual async Task BeginTransactionAsync(CancellationToken cancellationToken = default, IsolationLevel isolationLevel = IsolationLevel.Unspecified)
    {
        if (_transaction != null)
            throw new InvalidOperationException("An active transaction already exists");
        var connection = await GetOpenedConnectionAsync(cancellationToken).ConfigureAwait(false);
        _transaction = await connection.BeginTransactionAsync(isolationLevel, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public virtual async Task CommitTransactionAsync(CancellationToken cancellationToken = default)
    {
        if (_transaction == null)
            throw new InvalidOperationException("No active transaction to commit");
        var committed = false;
        try
        {
            await _transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            committed = true;
        }
        finally
        {
            var transaction = _transaction;
            _transaction = null;
            try { await transaction.DisposeAsync().ConfigureAwait(false); }
            finally { await CompleteTransactionAsync(committed, committed).ConfigureAwait(false); }
        }
    }

    /// <inheritdoc/>
    public virtual async Task RollbackTransactionAsync(CancellationToken cancellationToken = default)
    {
        if (_transaction == null)
            throw new InvalidOperationException("No active transaction to rollback");
        var rolledBack = false;
        try
        {
            await _transaction.RollbackAsync(cancellationToken).ConfigureAwait(false);
            rolledBack = true;
        }
        finally
        {
            var transaction = _transaction;
            _transaction = null;
            try { await transaction.DisposeAsync().ConfigureAwait(false); }
            finally { await CompleteTransactionAsync(false, rolledBack).ConfigureAwait(false); }
        }
    }

    /// <inheritdoc/>
    public virtual async Task<int> ExecuteNonQueryAsync(string sql, DbParameter[]? parameters = null, CancellationToken cancellationToken = default)
    {
        SafeInvokeAop(() => Aop.OnLogExecuting?.Invoke(sql, parameters));
        ValueStopwatch sw = default;
        if (Aop.OnLogExecuted != null)
            sw = ValueStopwatch.StartNew();
        try
        {
            var connection = await GetOpenedConnectionAsync(cancellationToken).ConfigureAwait(false);
            using var command = connection.CreateCommand();
            command.Transaction = _transaction;
            command.CommandText = sql;
            command.CommandTimeout = ConnectionConfig.CommandTimeout;
            if (parameters != null)
            {
                command.Parameters.AddRange(parameters);
            }
            var result = await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);

            SafeInvokeAop(() => Aop.OnLogExecuted?.Invoke(sql, parameters, sw.GetElapsedTime()));
            return result;
        }
        catch (Exception ex)
        {
            SafeInvokeAop(() => Aop.OnError?.Invoke(sql, parameters, ex));
            throw;
        }
    }
    /// <summary>
    /// 使用DbCommand执行非查询SQL
    /// </summary>
    /// <param name="command">DbCommand对象</param>
    /// <param name="parameters">参数数组</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns>受影响的行数</returns>
    public virtual async Task<int> ExecuteNonQueryAsync(DbCommand? command, DbParameter[]? parameters, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        SafeInvokeAop(() => Aop.OnLogExecuting?.Invoke(command.CommandText, parameters));
        ValueStopwatch sw = default;
        if (Aop.OnLogExecuted != null)
            sw = ValueStopwatch.StartNew();
        try
        {
            var connection = await GetOpenedConnectionAsync(cancellationToken).ConfigureAwait(false);
            command.Connection = connection;
            command.Transaction = _transaction;
            command.CommandTimeout = ConnectionConfig.CommandTimeout;
            var result = await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
            SafeInvokeAop(() => Aop.OnLogExecuted?.Invoke(command.CommandText, parameters, sw.GetElapsedTime()));
            return result;
        }
        catch (Exception ex)
        {
            SafeInvokeAop(() => Aop.OnError?.Invoke(command.CommandText, parameters, ex));
            throw;
        }
    }
    /// <inheritdoc/>
    public virtual async Task<DbDataReader> ExecuteReaderAsync(string sql, DbParameter[]? parameters = null, CancellationToken cancellationToken = default)
    {
        SafeInvokeAop(() => Aop.OnLogExecuting?.Invoke(sql, parameters));
        ValueStopwatch sw = default;
        if (Aop.OnLogExecuted != null)
            sw = ValueStopwatch.StartNew();
        var connection = await GetOpenedConnectionAsync(cancellationToken).ConfigureAwait(false);
        var command = connection.CreateCommand();
        try
        {
            command.Transaction = _transaction;
            command.CommandText = sql;
            command.CommandTimeout = ConnectionConfig.CommandTimeout;
            if (parameters != null)
            {
                command.Parameters.AddRange(parameters);
            }

            var result = await command.ExecuteReaderAsync(CommandBehavior.Default, cancellationToken).ConfigureAwait(false);

            SafeInvokeAop(() => Aop.OnLogExecuted?.Invoke(sql, parameters, sw.GetElapsedTime()));
            return new CommandBoundDbDataReader(result, command);
        }
        catch (Exception ex)
        {
            command.Dispose();
            SafeInvokeAop(() => Aop.OnError?.Invoke(sql, parameters, ex));
            throw;
        }
    }

    /// <inheritdoc/>
    public virtual async Task<object?> ExecuteScalarAsync(string sql, DbParameter[]? parameters = null, CancellationToken cancellationToken = default)
    {
        SafeInvokeAop(() => Aop.OnLogExecuting?.Invoke(sql, parameters));
        ValueStopwatch sw = default;
        if (Aop.OnLogExecuted != null)
            sw = ValueStopwatch.StartNew();
        try
        {
            var connection = await GetOpenedConnectionAsync(cancellationToken).ConfigureAwait(false);
            using var command = connection.CreateCommand();
            command.Transaction = _transaction;
            command.CommandText = sql;
            command.CommandTimeout = ConnectionConfig.CommandTimeout;
            if (parameters != null)
            {
                command.Parameters.AddRange(parameters);
            }
            var result = await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);

            SafeInvokeAop(() => Aop.OnLogExecuted?.Invoke(sql, parameters, sw.GetElapsedTime()));
            return result;
        }
        catch (Exception ex)
        {
            SafeInvokeAop(() => Aop.OnError?.Invoke(sql, parameters, ex));
            throw;
        }
    }

    /// <inheritdoc/>
    public virtual DbParameter CreateParameter(string parameterName, object parameterValue)
    {
        return DbProvider.CreateParameter(parameterName, parameterValue);
    }

    private static void SafeInvokeAop(Action action)
    {
        try { action(); }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[TORM] AOP callback exception: {ex}");
        }
    }

    /// <inheritdoc/>
    /// <remarks>
    /// 即使当前客户端尚未创建底层连接，也要通知提供程序释放客户端级资源登记。
    /// </remarks>
    public virtual async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        try
        {
            var transaction = _transaction;
            _transaction = null;
            var released = false;
            try
            {
                if (transaction != null)
                    await transaction.DisposeAsync().ConfigureAwait(false);
                released = true;
            }
            finally { await CompleteTransactionAsync(false, released).ConfigureAwait(false); }
        }
        finally
        {
            try
            {
                if (DbConnection != null)
                    await DbConnection.DisposeAsync().ConfigureAwait(false);
            }
            finally
            {
                try { await DbProvider.AdoCleanAsync(this).ConfigureAwait(false); }
                finally
                {
                    DbConnection = null!;
                    SplitTableRuntime.Release(this);
                }
            }
        }
    }

    /// <inheritdoc/>
    /// <remarks>
    /// 即使当前客户端尚未创建底层连接，也要通知提供程序释放客户端级资源登记。
    /// </remarks>
    public virtual void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        try
        {
            var transaction = _transaction;
            _transaction = null;
            var released = false;
            try
            {
                transaction?.Dispose();
                released = true;
            }
            finally
            {
                if (_asyncTransactionCompletions is { Count: > 0 })
                    Task.Run(() => CompleteTransactionAsync(false, released)).GetAwaiter().GetResult();
                else
                    CompleteTransactionAsync(false, released).GetAwaiter().GetResult();
            }
        }
        finally
        {
            try { DbConnection?.Dispose(); }
            finally
            {
                try { DbProvider?.AdoClean(this); }
                finally
                {
                    DbConnection = null!;
                    SplitTableRuntime.Release(this);
                }
            }
        }
    }
}
