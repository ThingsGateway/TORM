using System.Data;
using System.Data.Common;

namespace TORM;

/// <summary>实现库共用会话锁的命令及释放生命周期；锁 SQL 和成功判定均由实现库提供。</summary>
public sealed class SessionSplitTableWriteLock : IAsyncDisposable
{
    /// <summary>锁绑定取得时的真实会话，释放时不能重连到另一个数据库会话。</summary>
    private readonly DbConnection _connection;
    /// <summary>连接级释放命令，事务已完成后不再携带旧事务。</summary>
    private readonly string _releaseSql;
    /// <summary>每次释放只使用自己的参数对象。</summary>
    private readonly DbParameter[] _parameters;
    /// <summary>沿用调用方的命令超时，不无限等待网络清理。</summary>
    private readonly int _timeout;
    /// <summary>实现方负责淘汰物理会话，不能只把可能携锁的会话归还连接池。</summary>
    private readonly Func<DbConnection, ValueTask> _discardSession;
    /// <summary>防止事务回调与正常作用域重复释放。</summary>
    private int _released;

    /// <summary>仅成功取得锁后创建拥有者，不从普通构造路径绕过授权。</summary>
    private SessionSplitTableWriteLock(DbConnection connection, string releaseSql, DbParameter[] parameters, int timeout,
        Func<DbConnection, ValueTask> discardSession)
    {
        _connection = connection;
        _releaseSql = releaseSql;
        _parameters = parameters;
        _timeout = timeout;
        _discardSession = discardSession;
    }

    /// <summary>服务器锁使用读已提交外部事务，避免已建立的旧快照在锁内仍读取过期容量。</summary>
    public static async Task<IAsyncDisposable> AcquireAsync(AdoProvider ado, string acquireSql, string releaseSql,
        DbParameter[] parameters, DbParameter[] releaseParameters, Func<object?, bool> granted,
        Func<DbConnection, ValueTask> discardSession, CancellationToken cancellationToken)
    {
        if (ado.Transaction != null && ado.Transaction.IsolationLevel != IsolationLevel.ReadCommitted)
            throw new InvalidOperationException("Coordinated split writes require ReadCommitted external transactions.");
        var connection = await ado.GetOpenedConnectionAsync(cancellationToken).ConfigureAwait(false);
        object? result;
        try
        {
            result = await ado.ExecuteScalarAsync(acquireSql, parameters, cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            try { await discardSession(connection).ConfigureAwait(false); }
            catch (Exception cleanup) { System.Diagnostics.Debug.WriteLine(cleanup); }
            throw;
        }
        if (!granted(result))
            throw new TimeoutException("The split-table write lock could not be acquired.");
        return new SessionSplitTableWriteLock(connection, releaseSql, releaseParameters, ado.ConnectionConfig.CommandTimeout, discardSession);
    }

    /// <summary>释放失败时关闭原会话，确保连接池不会携带遗留的服务器锁。</summary>
    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _released, 1) != 0 || _connection.State != ConnectionState.Open)
            return;
        try
        {
            using var command = _connection.CreateCommand();
            command.CommandText = _releaseSql;
            command.CommandTimeout = _timeout;
            command.Parameters.AddRange(_parameters);
            await command.ExecuteNonQueryAsync(CancellationToken.None).ConfigureAwait(false);
        }
        catch
        {
            await _discardSession(_connection).ConfigureAwait(false);
            throw;
        }
    }
}
