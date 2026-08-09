//------------------------------------------------------------------------------
//  此代码版权声明为全文件覆盖，如有原作者特别声明，会在下方手动补充
//  此代码版权（除特别声明外的代码）归作者本人Diego所有
//  源代码使用协议遵循本仓库的开源协议及附加协议
//  Gitee源代码仓库：https://gitee.com/diego2098/ThingsGateway
//  Github源代码仓库：https://github.com/kimdiego2098/ThingsGateway
//  使用文档：https://runtime.thingsgateway.cn/
//  QQ群：605534569
//------------------------------------------------------------------------------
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
    public virtual async Task BeginTransactionAsync(CancellationToken cancellationToken = default)
    {
        if (_transaction != null)
            throw new InvalidOperationException("An active transaction already exists");
        var connection = await GetOpenedConnectionAsync(cancellationToken).ConfigureAwait(false);
        _transaction = await connection.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public virtual async Task CommitTransactionAsync(CancellationToken cancellationToken = default)
    {
        if (_transaction == null)
            throw new InvalidOperationException("No active transaction to commit");
        try
        {
            await _transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            await _transaction.DisposeAsync().ConfigureAwait(false);
            _transaction = null;
        }
    }

    /// <inheritdoc/>
    public virtual async Task RollbackTransactionAsync(CancellationToken cancellationToken = default)
    {
        if (_transaction == null)
            throw new InvalidOperationException("No active transaction to rollback");
        try
        {
            await _transaction.RollbackAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            await _transaction.DisposeAsync().ConfigureAwait(false);
            _transaction = null;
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
        if (_transaction != null)
        {
            await _transaction.DisposeAsync().ConfigureAwait(false);
            _transaction = null;
        }
        if (DbConnection != null)
            await DbConnection.DisposeAsync().ConfigureAwait(false);

        await DbProvider.AdoCleanAsync(this).ConfigureAwait(false);
        DbConnection = null!;
    }

    /// <inheritdoc/>
    /// <remarks>
    /// 即使当前客户端尚未创建底层连接，也要通知提供程序释放客户端级资源登记。
    /// </remarks>
    public virtual void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        _transaction?.Dispose();
        _transaction = null;
        if (DbConnection != null)
            DbConnection.Dispose();

        DbProvider?.AdoClean(this);
        DbConnection = null!;
    }

}
