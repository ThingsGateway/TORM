//------------------------------------------------------------------------------
//  此代码版权声明为全文件覆盖，如有原作者特别声明，会在下方手动补充
//  此代码版权（除特别声明外的代码）归作者本人Diego所有
//  源代码使用协议遵循本仓库的开源协议及附加协议
//  Gitee源代码仓库：https://gitee.com/diego2098/ThingsGateway
//  Github源代码仓库：https://github.com/kimdiego2098/ThingsGateway
//  使用文档：https://thingsgateway.cn/
//  QQ群：605534569
//------------------------------------------------------------------------------
#pragma warning disable CA2100 // 检查 SQL 查询是否存在安全漏洞

using System.Data;
using System.Data.Common;

namespace TORM;

/// <summary>
/// ADO.NET 基础操作实现
/// </summary>
public class AdoProvider : IAdo
{
    /// <summary>
    /// 数据库提供程序
    /// </summary>
    protected IDbProvider DbProvider { get; }
    private DbTransaction? _transaction;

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
        if (DbConnection != null) return DbConnection;
        DbConnection = DbProvider.CreateConnection(ConnectionConfig.ConnectionString);
        return DbConnection;
    }

    /// <inheritdoc/>
    public virtual async Task<DbConnection> GetOpenedConnectionAsync(CancellationToken cancellationToken = default)
    {
        var connection = CreateConnection();
        if (connection.State != ConnectionState.Open)
        {
            await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
            return connection;
        }
        return connection;
    }

    /// <inheritdoc/>
    public virtual async Task BeginTransactionAsync(CancellationToken cancellationToken = default)
    {
        if (_transaction != null)
            throw new InvalidOperationException("已存在活跃的事务");
        var connection = await GetOpenedConnectionAsync(cancellationToken).ConfigureAwait(false);
        _transaction = await connection.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public virtual async Task CommitTransactionAsync(CancellationToken cancellationToken = default)
    {
        if (_transaction == null)
            throw new InvalidOperationException("没有活跃的事务可提交");
        await _transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        await _transaction.DisposeAsync().ConfigureAwait(false);
        _transaction = null;
    }

    /// <inheritdoc/>
    public virtual async Task RollbackTransactionAsync(CancellationToken cancellationToken = default)
    {
        if (_transaction == null)
            throw new InvalidOperationException("没有活跃的事务可回滚");
        await _transaction.RollbackAsync(cancellationToken).ConfigureAwait(false);
        await _transaction.DisposeAsync().ConfigureAwait(false);
        _transaction = null;
    }

    /// <inheritdoc/>
    public virtual async Task<int> ExecuteNonQueryAsync(string sql, DbParameter[]? parameters = null, CancellationToken cancellationToken = default)
    {
        Aop.OnLogExecuting?.Invoke(sql, parameters);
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

            if (Aop.OnLogExecuted != null)
                Aop.OnLogExecuted?.Invoke(sql, parameters, sw.GetElapsedTime());
            return result;
        }
        catch (Exception ex)
        {
            Aop.OnError?.Invoke(sql, parameters, ex);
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
        Aop.OnLogExecuting?.Invoke(command.CommandText, parameters);
        ValueStopwatch sw = default;
        if (Aop.OnLogExecuted != null)
            sw = ValueStopwatch.StartNew();
        try
        {
            var connection = await GetOpenedConnectionAsync(cancellationToken).ConfigureAwait(false);
            command.Transaction = _transaction;
            command.CommandTimeout = ConnectionConfig.CommandTimeout;
            var result = await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
            if (Aop.OnLogExecuted != null)
                Aop.OnLogExecuted?.Invoke(command.CommandText, parameters, sw.GetElapsedTime());
            return result;
        }
        catch (Exception ex)
        {
            Aop.OnError?.Invoke(command.CommandText, parameters, ex);
            throw;
        }
    }
    /// <inheritdoc/>
    public virtual async Task<DbDataReader> ExecuteReaderAsync(string sql, DbParameter[]? parameters = null, CancellationToken cancellationToken = default)
    {
        Aop.OnLogExecuting?.Invoke(sql, parameters);
        ValueStopwatch sw = default;
        if (Aop.OnLogExecuted != null)
            sw = ValueStopwatch.StartNew();
        try
        {
            var connection = await GetOpenedConnectionAsync(cancellationToken).ConfigureAwait(false);
            var command = connection.CreateCommand();
            command.Transaction = _transaction;
            command.CommandText = sql;
            command.CommandTimeout = ConnectionConfig.CommandTimeout;
            if (parameters != null)
            {
                command.Parameters.AddRange(parameters);
            }

            var result = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);

            if (Aop.OnLogExecuted != null)
                Aop.OnLogExecuted?.Invoke(sql, parameters, sw.GetElapsedTime());
            return result;
        }
        catch (Exception ex)
        {
            Aop.OnError?.Invoke(sql, parameters, ex);
            throw;
        }
    }

    /// <inheritdoc/>
    public virtual async Task<object?> ExecuteScalarAsync(string sql, DbParameter[]? parameters = null, CancellationToken cancellationToken = default)
    {
        Aop.OnLogExecuting?.Invoke(sql, parameters);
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

            if (Aop.OnLogExecuted != null)
                Aop.OnLogExecuted?.Invoke(sql, parameters, sw.GetElapsedTime());
            return result;
        }
        catch (Exception ex)
        {
            Aop.OnError?.Invoke(sql, parameters, ex);
            throw;
        }
    }

    /// <inheritdoc/>
    public virtual DbParameter CreateParameter(string ParameterName, object ParameterValue)
    {
        return DbProvider.CreateParameter(ParameterName, ParameterValue);
    }


    /// <inheritdoc/>
    public virtual async ValueTask DisposeAsync()
    {
        if (_transaction != null)
        {
            await _transaction.DisposeAsync().ConfigureAwait(false);
            _transaction = null;
        }
        if (DbConnection != null)
        {
            await DbConnection.DisposeAsync().ConfigureAwait(false);
            await DbProvider.AdoCleanAsync(this).ConfigureAwait(false);
        }
    }

    /// <inheritdoc/>
    public virtual void Dispose()
    {
        _transaction?.Dispose();
        _transaction = null;
        if (DbConnection != null)
        {
            DbConnection.Dispose();
            DbProvider.AdoClean(this);
        }
    }
}
