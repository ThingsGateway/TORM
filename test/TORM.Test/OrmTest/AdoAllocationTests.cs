using System.Data.Common;

using Xunit;

namespace TGateway.Test.OrmTest;

/// <summary>保护已打开连接和复用命令的分配预算，防止逐行重建任务与 AOP 捕获委托。</summary>
public sealed class AdoAllocationTests
{
    /// <summary>真实 SQLite 同步完成路径预热后，连接复用不应创建任务，写入只承担驱动本身的分配。</summary>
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

        Assert.True(connectionBytes < 4_096, $"Connection reuse allocated {connectionBytes} bytes.");
        Assert.True(commandBytes < 5_000_000, $"Reused commands allocated {commandBytes} bytes.");
        Assert.Equal("sample", await ado.ExecuteScalarAsync("SELECT Value FROM allocation_rows WHERE Id=1"));
    }
}
