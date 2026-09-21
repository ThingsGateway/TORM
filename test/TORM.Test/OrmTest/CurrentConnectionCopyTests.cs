using Xunit;

namespace ThingsGatewayRuntime.Test.OrmTest;

/// <summary>单连接副本必须保留数据库身份和拦截器，同时独立拥有连接、事务及释放边界。</summary>
public sealed class CurrentConnectionCopyTests
{
    /// <summary>多库入口复制当前库后，副本独立事务不会提交或释放源客户端，跨库副本仍保留明确路由。</summary>
    [Fact]
    public async Task CopiesOwnTransactionsAndPreserveSelectedDatabase()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"orm-current-copy-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        var logged = 0;
        try
        {
            using var root = new OrmClient(new List<ConnectionConfig>
            {
                new() { ConfigId = "primary", DatabaseType = DatabaseType.Sqlite, ConnectionString = $"Data Source={Path.Combine(directory, "primary.db")};Pooling=False" },
                new() { ConfigId = "secondary", DatabaseType = DatabaseType.Sqlite, ConnectionString = $"Data Source={Path.Combine(directory, "secondary.db")};Pooling=False" }
            });
            root.GetConnection("secondary").Aop.OnLogExecuted = (_, _, _) => logged++;
            await root.Ado.ExecuteNonQueryAsync("CREATE TABLE marker (id INTEGER PRIMARY KEY)");
            await root.GetConnection("secondary").Ado.ExecuteNonQueryAsync("CREATE TABLE marker (id INTEGER PRIMARY KEY)");
            using (var copy = root.GetConnection("secondary").CopyCurrentConnection())
            {
                await copy.Ado.BeginTransactionAsync();
                await copy.Ado.ExecuteNonQueryAsync("INSERT INTO marker VALUES (7)");
                await copy.Ado.RollbackTransactionAsync();
                Assert.Equal(0L, Convert.ToInt64(await copy.Ado.ExecuteScalarAsync("SELECT COUNT(*) FROM marker")));
                await copy.Ado.ExecuteNonQueryAsync("INSERT INTO marker VALUES (8)");
            }
            Assert.True(logged >= 4);
            Assert.Equal(0L, Convert.ToInt64(await root.Ado.ExecuteScalarAsync("SELECT COUNT(*) FROM marker")));
            Assert.Equal(8L, Convert.ToInt64(await root.GetConnection("secondary").Ado.ExecuteScalarAsync("SELECT id FROM marker")));
            await using var all = root.CopyNew();
            Assert.Equal(8L, Convert.ToInt64(await all.GetConnection("secondary").Ado.ExecuteScalarAsync("SELECT id FROM marker")));
        }
        finally { Directory.Delete(directory, true); }
    }

    /// <summary>固定四库下只复制当前连接的分配不得回退为完整路由树，预热后以相同迭代次数比较。</summary>
    [Fact]
    public void CurrentConnectionCopyAvoidsUnusedProviderAllocations()
    {
        using var root = new OrmClient(Enumerable.Range(0, 4).Select(index => new ConnectionConfig
        { ConfigId = $"database-{index}", DatabaseType = DatabaseType.Sqlite, ConnectionString = "Data Source=:memory:" }).ToList());
        for (var index = 0; index < 20; index++) { using var current = root.CopyCurrentConnection(); using var all = root.CopyNew(); }
        var currentBytes = Allocate(root, false);
        var routedBytes = Allocate(root, true);
        Assert.True(currentBytes * 2 < routedBytes, $"单库分配 {currentBytes}，完整路由分配 {routedBytes}");
    }

    /// <summary>测量当前线程上的客户端生命周期分配，测量区间不包含断言、日志或异步调度。</summary>
    private static long Allocate(OrmClient root, bool allConnections)
    {
        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var index = 0; index < 200; index++) { using var copy = allConnections ? root.CopyNew() : root.CopyCurrentConnection(); }
        return GC.GetAllocatedBytesForCurrentThread() - before;
    }
}
