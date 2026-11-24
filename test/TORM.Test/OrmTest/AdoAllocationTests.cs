using System.Data.Common;

using Xunit;

namespace TGateway.Test.OrmTest;

/// <summary>保护已打开连接和复用命令的分配预算，防止逐行重建任务与 AOP 捕获委托。</summary>
public sealed class AdoAllocationTests
{
    /// <summary>真实 SQLite 同步完成路径预热后，连接复用和复用命令保持稳定的分配预算。</summary>
    /// <remarks>调试构建允许连接调用的八十八字节状态机和每次复用命令六百四十字节；优化构建保留原分配预算。</remarks>
    [Fact]
    public async Task OpenConnectionAndReusedCommand_StayWithinAllocationBudget()
    {
        using var ado = new AdoProvider(new ConnectionConfig
        {
            DatabaseType = DatabaseType.Sqlite,
            ConnectionString = "Data Source=:memory:"
        }, new SqliteProvider());
        var connection = await ado.GetOpenedConnectionAsync();
        await ado.ExecuteNonQueryAsync("CREATE TABLE allocation_rows (Id INTEGER PRIMARY KEY, Value TEXT); INSERT INTO allocation_rows VALUES (1, 'initial')");
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE allocation_rows SET Value=@Value WHERE Id=@Id";
        var id = command.CreateParameter();
        id.ParameterName = "@Id";
        id.Value = 1;
        var value = command.CreateParameter();
        value.ParameterName = "@Value";
        value.Value = "sample";
        command.Parameters.Add(id);
        command.Parameters.Add(value);
        DbParameter[] parameters = [id, value];
        for (var i = 0; i < 2_000; i++)
            await ado.ExecuteNonQueryAsync(command, parameters);

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 20_000; i++)
            await ado.GetOpenedConnectionAsync();
        var connectionBytes = GC.GetAllocatedBytesForCurrentThread() - before;
        before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 10_000; i++)
            await ado.ExecuteNonQueryAsync(command, parameters);
        var commandBytes = GC.GetAllocatedBytesForCurrentThread() - before;

#if DEBUG
        const long connectionAllocationBudget = 20_000L * 88 + 4_096;
        const long commandAllocationBudget = 6_400_000;
#else
        const long connectionAllocationBudget = 4_096;
        const long commandAllocationBudget = 5_000_000;
#endif
        TestContext.Current.TestOutputHelper!.WriteLine($"Connection reuse allocated {connectionBytes} bytes; reused commands allocated {commandBytes} bytes.");
        Assert.True(connectionBytes < connectionAllocationBudget, $"Connection reuse allocated {connectionBytes} bytes.");
        Assert.True(commandBytes < commandAllocationBudget, $"Reused commands allocated {commandBytes} bytes.");
        Assert.Equal("sample", await ado.ExecuteScalarAsync("SELECT Value FROM allocation_rows WHERE Id=1"));
    }
}
