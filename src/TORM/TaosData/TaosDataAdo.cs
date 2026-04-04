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
#pragma warning disable CA1822 // 将成员标记为 static

namespace TORM;


//------------------------------------------------------------------------------
//  此代码版权声明为全文件覆盖，如有原作者特别声明，会在下方手动补充
//  此代码版权（除特别声明外的代码）归作者本人Diego所有
//  源代码使用协议遵循本仓库的开源协议及附加协议
//  Gitee源代码仓库：https://gitee.com/diego2098/ThingsGateway
//  Github源代码仓库：https://github.com/kimdiego2098/ThingsGateway
//  使用文档：https://thingsgateway.cn/
//  QQ群：605534569
//------------------------------------------------------------------------------

using System.Data.Common;

using TDengineAdo;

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
    /// <param name="ParameterName">参数名</param>
    /// <param name="ParameterValue">参数值</param>
    /// <returns>数据库参数</returns>
    public DbParameter CreateParameter(string ParameterName, object ParameterValue)
    {
        return new TDengineParameter(ParameterName, ParameterValue);
    }
}


/// <summary>
/// TDengine ADO实现
/// </summary>
public class TaosDataAdo
{
    /// <summary>
    /// 数据库提供程序
    /// </summary>
    protected TDengineProvider DbProvider { get; }

    /// <summary>
    /// 构造函数
    /// </summary>
    /// <param name="config">连接配置</param>
    public TaosDataAdo(ConnectionConfig config)
    {
        ConnectionConfig = config;
        DbProvider = new TDengineProvider();
    }

    /// <inheritdoc/>
    public AopProvider Aop { get; } = new();

    /// <inheritdoc/>
    public ConnectionConfig ConnectionConfig { get; }

    private DbConnection DbConnection { get; set; }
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
    public virtual async Task<int> ExecuteNonQueryAsync(string sql, DbParameter[]? parameters = null, CancellationToken cancellationToken = default)
    {
        Aop.OnLogExecuting?.Invoke(sql, parameters);
        var sw = ValueStopwatch.StartNew();
        try
        {
            var connection = await GetOpenedConnectionAsync(cancellationToken).ConfigureAwait(false);
            using var command = connection.CreateCommand();
            command.CommandText = sql;
            command.CommandTimeout = ConnectionConfig.CommandTimeout;
            if (parameters != null)
            {
                command.Parameters.AddRange(parameters);
            }
            var result = await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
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
    public virtual async Task<DbDataReader> ExecuteReaderAsync(string sql, DbParameter[]? parameters = null, CancellationToken cancellationToken = default)
    {
        Aop.OnLogExecuting?.Invoke(sql, parameters);
        var sw = ValueStopwatch.StartNew();
        try
        {
            var connection = await GetOpenedConnectionAsync(cancellationToken).ConfigureAwait(false);
            var command = connection.CreateCommand();
            command.CommandText = sql;
            command.CommandTimeout = ConnectionConfig.CommandTimeout;
            if (parameters != null)
            {
                command.Parameters.AddRange(parameters);
            }
            var behavior = System.Data.CommandBehavior.CloseConnection;
            var result = await command.ExecuteReaderAsync(behavior, cancellationToken).ConfigureAwait(false);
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
        var sw = ValueStopwatch.StartNew();
        try
        {
            var connection = await GetOpenedConnectionAsync(cancellationToken).ConfigureAwait(false);
            using var command = connection.CreateCommand();
            command.CommandText = sql;
            command.CommandTimeout = ConnectionConfig.CommandTimeout;
            if (parameters != null)
            {
                command.Parameters.AddRange(parameters);
            }
            var result = await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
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


    /// <summary>
    /// 异步释放资源
    /// </summary>
    public virtual async ValueTask DisposeAsync()
    {

        if (DbConnection != null)
            await DbConnection.DisposeAsync().ConfigureAwait(false);
    }

    /// <summary>
    /// 释放资源
    /// </summary>
    public virtual void Dispose()
    {

        DbConnection?.Dispose();
    }
}
