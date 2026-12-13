using TORM.IoTDB;

using Xunit;
namespace TGateway.Test.IoTdbTests;
/// <summary>使用真实SDK连续异常应答验证游标归还及后续释放，不启动外部数据库。</summary>
public sealed class IoTdbCursorFailureTests(ITestOutputHelper output)
{
    /// <summary>五个查询入口、同步异步释放，各以两次关闭失败为控制及三次为故障候选。</summary>
    public static IEnumerable<object[]> Cases()
    {
        foreach (var model in new[] { IoTdbModel.Tree, IoTdbModel.Table })
            foreach (var mode in model == IoTdbModel.Tree ? new[] { "materialized", "streaming" } : new[] { "materialized", "streaming", "mapped" })
                foreach (var asyncDispose in new[] { false, true })
                    foreach (var failures in new[] { 2, 3 })
                        yield return [model, mode, asyncDispose, failures];
    }
    /// <summary>异常必须返回调用者；已创建的连接在客户端释放后仍须实际关闭。</summary>
    [Theory]
    [MemberData(nameof(Cases))]
    public async Task CursorFailureMustNotOrphanOwnedTransport(IoTdbModel model, string mode, bool asyncDispose, int failures)
    {
        using var fixture = await IoTdbNativePoolFixture.CreateAsync(model, "query", cursorCloseFailures: failures);
        fixture.Complete();
        var error = await Record.ExceptionAsync(() => QueryAsync(fixture.Client, mode).WaitAsync(TimeSpan.FromSeconds(3)));
        Assert.NotNull(error);
        Assert.Contains("fixture cursor close failure", error.ToString());
        var available = fixture.AvailableClients;
        await (asyncDispose ? ((IAsyncDisposable)fixture.Client).DisposeAsync().AsTask() : Task.Run(((IDisposable)fixture.Client).Dispose)).WaitAsync(TimeSpan.FromSeconds(3));
        output.WriteLine($"failures={failures}, cursorCloseRequests={fixture.CursorCloseRequests}, availableBeforeDispose={available}, closeSessionRequests={fixture.CloseRequests}, transportsClosed={fixture.AllTransportsClosed}");
        Assert.Equal(3, fixture.CursorCloseRequests);
        Assert.Equal(1, fixture.QueryRequests);
        Assert.True(fixture.AllTransportsClosed, $"游标关闭连续失败后连接遗失：available={available}, closeSessionRequests={fixture.CloseRequests}");
        Assert.Equal(1, available);
        Assert.Equal(1, fixture.CloseRequests);
    }
    /// <summary>池准入失败须及时返回SDK异常；容量归还后同一客户端仍能正常查询和释放。</summary>
    [Theory]
    [InlineData(IoTdbModel.Tree, false)]
    [InlineData(IoTdbModel.Tree, true)]
    [InlineData(IoTdbModel.Table, false)]
    [InlineData(IoTdbModel.Table, true)]
    public async Task PoolExhaustionDoesNotStrandQueryHandoff(IoTdbModel model, bool asyncDispose)
    {
        using var fixture = await IoTdbNativePoolFixture.CreateAsync(model, "query", poolWaitTimeoutInMs: 30);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var holding = fixture.NativePool.ExecuteClientOperationAsync(async _ =>
        {
            entered.SetResult();
            await release.Task;
            return 0;
        }, "fixture holds the only connection");
        try
        {
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(3));
            var error = await Record.ExceptionAsync(() => Task.Run(() => QueryAsync(fixture.Client, "materialized")).WaitAsync(TimeSpan.FromSeconds(3)));
            Assert.NotNull(error);
            Assert.Equal("SessionPoolDepletedException", error.GetType().Name);
            Assert.Equal(0, fixture.QueryRequests);
            release.SetResult();
            await holding.WaitAsync(TimeSpan.FromSeconds(3));
            fixture.Complete();
            await QueryAsync(fixture.Client, "materialized").WaitAsync(TimeSpan.FromSeconds(3));
            Assert.Equal(1, fixture.QueryRequests);
            Assert.Equal(1, fixture.AvailableClients);
            await (asyncDispose ? ((IAsyncDisposable)fixture.Client).DisposeAsync().AsTask() : Task.Run(((IDisposable)fixture.Client).Dispose)).WaitAsync(TimeSpan.FromSeconds(3));
            Assert.True(fixture.AllTransportsClosed);
            Assert.Equal(1, fixture.CloseRequests);
        }
        finally
        {
            release.TrySetResult();
            fixture.Complete();
            await holding.WaitAsync(TimeSpan.FromSeconds(3));
        }
    }

    /// <summary>覆盖两模型全部已有读取入口，使用正式客户端完成查询及结果关闭。</summary>
    private static async Task QueryAsync(object client, string mode)
    {
        const string sql = "SELECT value FROM ownership";
        if (mode == "mapped") { await ((IoTdbTableClient)client).ExecuteMappedQueryAsync<object?>(sql, _ => row => row.GetValue(0)); return; }
        if (mode == "materialized")
        {
            if (client is IoTdbTreeClient tree) await tree.ExecuteQueryAsync(sql);
            else await ((IoTdbTableClient)client).ExecuteQueryAsync(sql);
            return;
        }
        var rows = client is IoTdbTreeClient streaming ? streaming.ExecuteQueryRowsAsync(sql) : ((IoTdbTableClient)client).ExecuteQueryRowsAsync(sql);
        await foreach (var row in rows) { }
    }
}
