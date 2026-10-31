namespace TGateway.Test.OrmTest;

/// <summary>容量并发测试使用真实临时文件，所有客户端释放后删除本例拥有的数据库文件。</summary>
internal sealed class SplitTableTestDatabase : IAsyncDisposable
{
    /// <summary>每个测试拥有独立文件，不共享现有数据库。</summary>
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"torm-split-{Guid.NewGuid():N}.db");
    /// <summary>根客户端持有共享运行态，副本由测试调用方释放。</summary>
    internal OrmClient Db { get; }

    /// <summary>使用关闭连接池的 SQLite 文件，使释放后清理不依赖其它测试。</summary>
    internal SplitTableTestDatabase(bool cacheCatalog = false, bool wal = false)
    {
        Db = new OrmClient(new ConnectionConfig
        {
            DatabaseType = DatabaseType.Sqlite,
            ConnectionString = $"Data Source={_path};Pooling=False" + (wal ? ";Journal Mode=WAL;Synchronous=NORMAL" : string.Empty),
            CacheSplitTableCatalog = cacheCatalog
        });
    }

    /// <summary>先释放根连接，再清理数据库及本例可能产生的日志文件。</summary>
    public async ValueTask DisposeAsync()
    {
        await Db.DisposeAsync();
        foreach (var suffix in new[] { "", "-wal", "-shm", "-journal" })
            File.Delete(_path + suffix);
        foreach (var lockFile in Directory.EnumerateFiles(Path.GetDirectoryName(_path)!, Path.GetFileName(_path) + ".*.torm-lock"))
            File.Delete(lockFile);
    }
}
