using Microsoft.Data.Sqlite;

using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;

namespace TORM;

/// <summary>SQLite 文件库使用相邻文件的独占句柄协调进程；文件存在不表示持锁，进程退出会自动释放句柄。</summary>
internal sealed class SqliteSplitTableWriteLock : IAsyncDisposable
{
    /// <summary>句柄生命周期即锁生命周期，文件保留以避免删除及重建产生不同锁身份。</summary>
    private FileStream? _stream;

    /// <summary>内存库不跨进程共享，使用空句柄而不创建伪共享文件。</summary>
    private SqliteSplitTableWriteLock(FileStream? stream) => _stream = stream;

    /// <summary>无事务时可取消等待；外部事务可能已持有数据库写锁，竞争文件锁时立即拒绝，避免反向等待。其它文件错误直接传播。</summary>
    internal static async Task<IAsyncDisposable> AcquireAsync(AdoProvider ado, string table, CancellationToken cancellationToken)
    {
        var connection = (SqliteConnection)await ado.GetOpenedConnectionAsync(cancellationToken).ConfigureAwait(false);
        var path = connection.DataSource;
        if (string.IsNullOrEmpty(path) || path == ":memory:")
            return new SqliteSplitTableWriteLock(null);
        var digest = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(table.ToUpperInvariant())));
        var lockPath = Path.GetFullPath(path) + "." + digest[..16] + ".torm-lock";
        var timer = TUtility.ValueStopwatch.StartNew();
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try { return new SqliteSplitTableWriteLock(new FileStream(lockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None)); }
            catch (IOException error) when ((error.HResult & 0xffff) is 11 or 32 or 33)
            {
                if (ado.Transaction != null)
                    throw new InvalidOperationException("A coordinated SQLite external transaction cannot wait for another writer. Roll back and retry the whole transaction.", error);
                if (ado.ConnectionConfig.CommandTimeout > 0 && timer.GetElapsedTime().TotalSeconds >= ado.ConnectionConfig.CommandTimeout)
                    throw new TimeoutException("The SQLite split-table write lock could not be acquired.", error);
                await Task.Delay(20, cancellationToken).ConfigureAwait(false);
            }
        }
    }

    /// <summary>释放独占句柄，不删除正在被其它进程等待的稳定锁文件。</summary>
    public ValueTask DisposeAsync()
    {
        Interlocked.Exchange(ref _stream, null)?.Dispose();
        return ValueTask.CompletedTask;
    }
}
