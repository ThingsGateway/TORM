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
#pragma warning disable CA1822 // 将成员标记为 static

namespace TORM;


using System.Data.Common;

using TDengine.Data.Client;

/// <summary>
/// TDengine数据库提供程序
/// </summary>
public sealed class TDengineProvider
{
    /// <summary>
    /// 参数前缀
    /// </summary>
    public const string ParameterPrefix = "@";

    /// <summary>
    /// 左引号
    /// </summary>
    public const string QuoteLeft = "`";

    /// <summary>
    /// 右引号
    /// </summary>
    public const string QuoteRight = "`";

    /// <summary>
    /// 创建数据库连接
    /// </summary>
    /// <param name="connectionString">连接字符串</param>
    /// <returns>数据库连接</returns>
    public DbConnection CreateConnection(string connectionString)
    {
        return new TDengineConnection(connectionString);
    }

    /// <summary>
    /// 创建参数
    /// </summary>
    /// <param name="parameterName">参数名</param>
    /// <param name="parameterValue">参数值</param>
    /// <returns>数据库参数</returns>
    public DbParameter CreateParameter(string parameterName, object parameterValue)
    {
        return new TDengineParameter(parameterName, parameterValue);
    }
}


/// <summary>
/// TDengine ADO实现
/// </summary>
public class TaosDataAdo : IDisposable, IAsyncDisposable, IAdo
{
    /// <summary>
    /// 数据库提供程序
    /// </summary>
    protected TDengineProvider DbProvider { get; }

    private int _disposed;

    /// <summary>
    /// 构造函数
    /// </summary>
    /// <param name="connectString">连接字符串</param>
    public TaosDataAdo(string connectString)
    {
        ConnectionString = connectString;
        DbConnectionConfig = new() { ConnectionString = ConnectionString };
        DbProvider = new TDengineProvider();
    }

    /// <inheritdoc/>
    public AopProvider Aop { get; } = new();

    /// <inheritdoc/>
    private string ConnectionString { get; }

    /// <inheritdoc/>
    public DbConnection DbConnection { get; private set; }
    private ConnectionConfig DbConnectionConfig { get; set; }
    /// <inheritdoc/>
    public ConnectionConfig ConnectionConfig => DbConnectionConfig;

    /// <inheritdoc/>
    public DbTransaction? Transaction => null;
    /// <inheritdoc/>
    public void AdoClean(IAdo ado) { }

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
    public virtual async Task<int> ExecuteNonQueryAsync(string sql, DbParameter[]? parameters = null, CancellationToken cancellationToken = default)
    {
        SafeInvokeAop(() => Aop.OnLogExecuting?.Invoke(sql, parameters));
        var sw = ValueStopwatch.StartNew();
        try
        {
            var connection = await GetOpenedConnectionAsync(cancellationToken).ConfigureAwait(false);
            using var command = connection.CreateCommand();
            command.CommandText = sql;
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
    /// <inheritdoc/>
    public async Task<int> ExecuteNonQueryAsync(DbCommand? command, DbParameter[]? parameters = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        SafeInvokeAop(() => Aop.OnLogExecuting?.Invoke(command.CommandText, parameters));
        var sw = ValueStopwatch.StartNew();
        try
        {
            var connection = await GetOpenedConnectionAsync(cancellationToken).ConfigureAwait(false);
            command.Connection = connection;
            if (parameters != null)
            {
                command.Parameters.AddRange(parameters);
            }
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
        var sw = ValueStopwatch.StartNew();
        var connection = await GetOpenedConnectionAsync(cancellationToken).ConfigureAwait(false);
        var command = connection.CreateCommand();
        try
        {
            command.CommandText = sql;
            if (parameters != null)
            {
                command.Parameters.AddRange(parameters);
            }
            var result = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
            SafeInvokeAop(() => Aop.OnLogExecuted?.Invoke(sql, parameters, sw.GetElapsedTime()));
            return result;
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
        var sw = ValueStopwatch.StartNew();
        try
        {
            var connection = await GetOpenedConnectionAsync(cancellationToken).ConfigureAwait(false);
            using var command = connection.CreateCommand();
            command.CommandText = sql;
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
        catch { }
    }

    /// <summary>
    /// 异步释放资源
    /// </summary>
    public virtual async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        if (DbConnection != null)
        {
            await DbConnection.DisposeAsync().ConfigureAwait(false);
            DbConnection = null!;
        }
    }

    /// <summary>
    /// 释放资源
    /// </summary>
    public virtual void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        DbConnection?.Dispose();
        DbConnection = null!;
    }
    /// <inheritdoc/>
    public Task BeginTransactionAsync(CancellationToken cancellationToken = default)
    {
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task CommitTransactionAsync(CancellationToken cancellationToken = default)
    {
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task RollbackTransactionAsync(CancellationToken cancellationToken = default)
    {
        return Task.CompletedTask;
    }


}
