
#pragma warning disable CA2100 // 检查 SQL 查询是否存在安全漏洞

using System.Data;
using System.Data.Common;

namespace TORM;

/// <summary>
/// ADO.NET 基础操作实现
/// <para>线程安全说明：此类持有单一 DbConnection，非线程安全。同一 OrmClient 实例不应在多线程中并发使用。</para>
/// <para>多线程场景请使用 OrmClient.CopyNew() 为每个线程创建独立实例。</para>
/// </summary>
public class AdoProvider : IAsyncDisposable, IDisposable
{
    /// <summary>
    /// 数据库提供程序
    /// </summary>
    protected internal IDbProvider DbProvider { get; }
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

    /// <summary>当前连接配置的 AOP 拦截器。</summary>
    public AopProvider Aop => ConnectionConfig.Aop!;

    /// <summary>所属客户端的连接配置。</summary>
    public ConnectionConfig ConnectionConfig { get; }

    /// <summary>当前活动事务，没有事务时返回空值。</summary>
    public DbTransaction? Transaction => _transaction;

    /// <summary>将状态确认登记到当前活动事务；提交或回滚失败时报告结果未知，登记不能跨到后续事务。</summary>
    public void EnlistTransactionCompletion(Action<TransactionOutcome> completion)
    {
        ArgumentNullException.ThrowIfNull(completion);
        if (_transaction == null)
            throw new InvalidOperationException("No active transaction to enlist.");
        (_transactionCompletions ??= new()).Add(completion);
    }

    /// <summary>登记当前事务的异步收尾动作，事务完成及 DisposeAsync 等待其结束，参与者不脱离连接生命周期。</summary>
    public void EnlistTransactionCompletionAsync(Func<TransactionOutcome, ValueTask> completion)
    {
        ArgumentNullException.ThrowIfNull(completion);
        if (_transaction == null)
            throw new InvalidOperationException("No active transaction to enlist.");
        (_asyncTransactionCompletions ??= new()).Add(completion);
    }

    /// <summary>先分离登记列表并执行同步回调，再把异步参与者交给事务的异步完成阶段。</summary>
    private List<Func<TransactionOutcome, ValueTask>>? CompleteTransactionCallbacks(TransactionOutcome outcome)
    {
        var callbacks = _transactionCompletions;
        var asyncCallbacks = _asyncTransactionCompletions;
        _transactionCompletions = null;
        _asyncTransactionCompletions = null;
        if (callbacks != null)
            foreach (var callback in callbacks)
            {
                try { callback(outcome); }
                catch (Exception exception) { ReportTransactionCompletionFailure(callback, outcome, false, exception); }
            }
        return asyncCallbacks;
    }

    /// <summary>按登记顺序等待异步参与者，完成前保留参与者可能使用的数据库连接。</summary>
    private async Task CompleteTransactionAsync(bool committed, bool outcomeKnown = true)
    {
        var outcome = new TransactionOutcome(committed, outcomeKnown);
        var asyncCallbacks = CompleteTransactionCallbacks(outcome);
        if (asyncCallbacks != null)
            foreach (var callback in asyncCallbacks)
            {
                try { await callback(outcome).ConfigureAwait(false); }
                catch (Exception exception) { ReportTransactionCompletionFailure(callback, outcome, true, exception); }
            }
    }

    /// <summary>同步 Dispose 必须完成已登记的异步清理，先让其在当前线程脱离调用方上下文启动。</summary>
    /// <remarks>自定义任务调度器上的调用在默认调度器下内联启动，避免清理续体排回调用者占用的调度器。</remarks>
    private void CompleteTransactionOnDispose(bool outcomeKnown)
    {
        if (_asyncTransactionCompletions is not { Count: > 0 })
        {
            CompleteTransactionCallbacks(new TransactionOutcome(false, outcomeKnown));
            return;
        }

        var context = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(null);
        try
        {
            using var start = TaskScheduler.Current == TaskScheduler.Default
                ? null
                : new Task<Task>(() => CompleteTransactionAsync(false, outcomeKnown));
            start?.RunSynchronously(TaskScheduler.Default);
            var completion = start?.Unwrap() ?? CompleteTransactionAsync(false, outcomeKnown);
            completion.GetAwaiter().GetResult();
        }
        finally { SynchronizationContext.SetSynchronizationContext(context); }
    }

    /// <summary>逐个报告失败且不保留历史列表，诊断回调异常不能阻断其余参与者退场。</summary>
    private void ReportTransactionCompletionFailure(Delegate callback, TransactionOutcome outcome, bool isAsync, Exception exception)
    {
        var participant = $"{callback.Method.DeclaringType?.FullName}.{callback.Method.Name}";
        var failure = new TransactionCompletionFailure(outcome, isAsync, participant, exception);
        try
        {
            if (Aop.OnTransactionCompletionError is { } report) report(failure);
            else System.Diagnostics.Trace.TraceError("Transaction completion cleanup failed. Committed={0}, OutcomeKnown={1}, IsAsync={2}, Participant={3}, Exception={4}",
                outcome.Committed, outcome.OutcomeKnown, isAsync, participant, exception);
        }
        catch (Exception diagnosticException) { System.Diagnostics.Debug.WriteLine(diagnosticException); }
    }

    /// <summary>当前数据库连接，可能尚未打开。</summary>
    public DbConnection DbConnection { get; private set; }

    /// <summary>创建或复用数据库连接，损坏连接先释放再重建。</summary>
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

    /// <summary>获取已打开的数据库连接，连接损坏时重建并打开。</summary>
    public virtual async ValueTask<DbConnection> GetOpenedConnectionAsync(CancellationToken cancellationToken = default)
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

    /// <summary>按指定隔离级别开始事务；未指定时使用数据库默认级别，不支持的级别直接报错。</summary>
    public virtual async Task BeginTransactionAsync(CancellationToken cancellationToken = default, IsolationLevel isolationLevel = IsolationLevel.Unspecified)
    {
        if (_transaction != null)
            throw new InvalidOperationException("An active transaction already exists");
        var connection = await GetOpenedConnectionAsync(cancellationToken).ConfigureAwait(false);
        _transaction = await connection.BeginTransactionAsync(isolationLevel, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>提交当前事务，等待状态确认和异步参与者完成。</summary>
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

    /// <summary>回滚当前事务，等待状态确认和异步参与者完成。</summary>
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

    /// <summary>执行非查询 SQL，返回影响行数。</summary>
    public virtual async Task<int> ExecuteNonQueryAsync(string sql, DbParameter[]? parameters = null, CancellationToken cancellationToken = default)
    {
        SafeInvokeAop(Aop.OnLogExecuting, sql, parameters);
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

            if (Aop.OnLogExecuted is { } onExecuted)
                SafeInvokeAop(onExecuted, sql, parameters, sw.GetElapsedTime());
            return result;
        }
        catch (Exception ex)
        {
            SafeInvokeAop(Aop.OnError, sql, parameters, ex);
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
    public virtual async Task<int> ExecuteNonQueryAsync(DbCommand? command, DbParameter[]? parameters = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        SafeInvokeAop(Aop.OnLogExecuting, command.CommandText, parameters);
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
            if (Aop.OnLogExecuted is { } onExecuted)
                SafeInvokeAop(onExecuted, command.CommandText, parameters, sw.GetElapsedTime());
            return result;
        }
        catch (Exception ex)
        {
            SafeInvokeAop(Aop.OnError, command.CommandText, parameters, ex);
            throw;
        }
    }
    /// <summary>执行查询并返回读取器，调用者负责在读取完成后释放。</summary>
    public virtual async Task<DbDataReader> ExecuteReaderAsync(string sql, DbParameter[]? parameters = null, CancellationToken cancellationToken = default)
    {
        SafeInvokeAop(Aop.OnLogExecuting, sql, parameters);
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

            if (Aop.OnLogExecuted is { } onExecuted)
                SafeInvokeAop(onExecuted, sql, parameters, sw.GetElapsedTime());
            return new CommandBoundDbDataReader(result, command);
        }
        catch (Exception ex)
        {
            command.Dispose();
            SafeInvokeAop(Aop.OnError, sql, parameters, ex);
            throw;
        }
    }

    /// <summary>执行最小只读查询测试连接，保留命令超时和取消。</summary>
    public virtual async Task TestConnectionAsync(CancellationToken cancellationToken = default)
        => _ = await ExecuteScalarAsync("SELECT 1", null, cancellationToken).ConfigureAwait(false);

    /// <summary>读取至调用方指定行数后释放游标，供元数据和原生行投影共用有界物化。</summary>
    public virtual async Task<DbQueryResult> QueryRowsAsync(string sql, int maxRows, DbParameter[]? parameters = null, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxRows);
        var reader = await ExecuteReaderAsync(sql, parameters, cancellationToken).ConfigureAwait(false);
        await using var readerScope = reader.ConfigureAwait(false);
        var columns = Enumerable.Range(0, reader.FieldCount).Select(reader.GetName).ToArray();
        var rows = new List<IReadOnlyList<object?>>(Math.Min(maxRows, 512));
        while (rows.Count < maxRows && await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            var values = new object?[reader.FieldCount];
            for (var index = 0; index < values.Length; index++)
                values[index] = await reader.IsDBNullAsync(index, cancellationToken).ConfigureAwait(false) ? null : reader.GetValue(index);
            rows.Add(values);
        }
        return new DbQueryResult(columns, rows);
    }

    /// <summary>执行查询并返回首行首列的标量值。</summary>
    public virtual async Task<object?> ExecuteScalarAsync(string sql, DbParameter[]? parameters = null, CancellationToken cancellationToken = default)
    {
        SafeInvokeAop(Aop.OnLogExecuting, sql, parameters);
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

            if (Aop.OnLogExecuted is { } onExecuted)
                SafeInvokeAop(onExecuted, sql, parameters, sw.GetElapsedTime());
            return result;
        }
        catch (Exception ex)
        {
            SafeInvokeAop(Aop.OnError, sql, parameters, ex);
            throw;
        }
    }

    /// <summary>通过所属数据库驱动创建参数。</summary>
    public virtual DbParameter CreateParameter(string parameterName, object parameterValue)
    {
        return DbProvider.CreateParameter(parameterName, parameterValue);
    }

    /// <summary>直接传递执行参数并隔离回调异常，未订阅时不创建捕获闭包。</summary>
    private static void SafeInvokeAop<T1, T2>(Action<T1, T2>? action, T1 arg1, T2 arg2)
    {
        if (action == null) return;
        try { action(arg1, arg2); }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[TORM] AOP callback exception: {ex}");
        }
    }

    /// <summary>完成和错误回调直接消费本行参数，不在逐行执行路径分配包装委托。</summary>
    private static void SafeInvokeAop<T1, T2, T3>(Action<T1, T2, T3>? action, T1 arg1, T2 arg2, T3 arg3)
    {
        if (action == null) return;
        try { action(arg1, arg2, arg3); }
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
            finally { CompleteTransactionOnDispose(released); }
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

/// <summary>事务完成的可观察结果；结果未知时容量预留必须保守保留。</summary>
/// <param name="Committed">是否已确认提交成功。</param>
/// <param name="OutcomeKnown">是否确认数据库最终状态。</param>
public readonly record struct TransactionOutcome(bool Committed, bool OutcomeKnown);
