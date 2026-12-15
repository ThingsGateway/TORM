using System.Reflection;

using TORM.IoTDB;

using Xunit;

namespace TGateway.Test.IoTdbTests;

/// <summary>验证正式客户端在SDK借出连接、部分打开和关闭失败时仍承担真实传输所有权。</summary>
public sealed class IoTdbNativeOwnershipTests
{
    /// <summary>两个模型的同步和异步释放都必须发送关闭会话并关闭底层传输。</summary>
    [Theory]
    [InlineData(IoTdbModel.Tree, false)]
    [InlineData(IoTdbModel.Tree, true)]
    [InlineData(IoTdbModel.Table, false)]
    [InlineData(IoTdbModel.Table, true)]
    public async Task DisposeClosesIdleNativeConnection(IoTdbModel model, bool asynchronous)
    {
        using var fixture = await IoTdbNativePoolFixture.CreateAsync(model);
        await DisposeAsync(fixture.Client, asynchronous).WaitAsync(TimeSpan.FromSeconds(3));
        Assert.True(fixture.AllTransportsClosed);
        Assert.Equal(1, fixture.CloseRequests);
    }

    /// <summary>原生池尚未整体打开时，已经建立的会话也不能被成功打开标志掩盖。</summary>
    [Theory]
    [InlineData(IoTdbModel.Tree, false)]
    [InlineData(IoTdbModel.Tree, true)]
    [InlineData(IoTdbModel.Table, false)]
    [InlineData(IoTdbModel.Table, true)]
    public async Task DisposeClosesPartiallyOpenedNativePool(IoTdbModel model, bool asynchronous)
    {
        using var fixture = await IoTdbNativePoolFixture.CreateAsync(model, opened: false);
        await DisposeAsync(fixture.Client, asynchronous).WaitAsync(TimeSpan.FromSeconds(3));
        Assert.True(fixture.AllTransportsClosed);
        Assert.Equal(1, fixture.CloseRequests);
    }

    /// <summary>一个远端关闭失败不能阻断其他已拥有会话的传输回收，错误仍须返回调用者。</summary>
    [Theory]
    [InlineData(IoTdbModel.Tree, false)]
    [InlineData(IoTdbModel.Tree, true)]
    [InlineData(IoTdbModel.Table, false)]
    [InlineData(IoTdbModel.Table, true)]
    public async Task CloseFailureStillReleasesEveryNativeConnection(IoTdbModel model, bool asynchronous)
    {
        using var fixture = await IoTdbNativePoolFixture.CreateAsync(model, failFirstClose: true, connections: 2);
        var error = await Record.ExceptionAsync(() => DisposeAsync(fixture.Client, asynchronous).WaitAsync(TimeSpan.FromSeconds(3)));
        Assert.NotNull(error);
        Assert.Contains("fixture close failure", error.ToString());
        Assert.True(fixture.AllTransportsClosed);
        Assert.Equal(2, fixture.CloseRequests);
    }

    /// <summary>生成五个正式查询入口、两种释放方式以及成功或调用者取消的完整交错。</summary>
    public static IEnumerable<object[]> QueryCases()
    {
        foreach (var model in new[] { IoTdbModel.Tree, IoTdbModel.Table })
            foreach (var mode in model == IoTdbModel.Tree ? new[] { "materialized", "streaming" } : new[] { "materialized", "streaming", "mapped" })
                foreach (var asynchronous in new[] { false, true })
                    foreach (var cancel in new[] { false, true })
                        yield return [model, mode, asynchronous, cancel];
    }

    /// <summary>查询抓取期间不能提前释放；结果集归还后才关闭会话，取消仍保留原令牌。</summary>
    [Theory]
    [MemberData(nameof(QueryCases))]
    public async Task DisposeDrainsNativeQueryBeforeClosing(IoTdbModel model, string mode, bool asynchronous, bool cancel)
    {
        using var fixture = await IoTdbNativePoolFixture.CreateAsync(model, "query");
        using var cancellation = new CancellationTokenSource();
        var operation = ExecuteAsync(fixture.Client, mode, cancellation.Token);
        Task? disposing = null;
        try
        {
            await fixture.Started.WaitAsync(TimeSpan.FromSeconds(3));
            disposing = DisposeAsync(fixture.Client, asynchronous);
            Assert.True(SpinWait.SpinUntil(() => IsDisposed(fixture.Client), TimeSpan.FromSeconds(3)));
            Assert.False(disposing.IsCompleted);
            var concurrentDisposal = ((IAsyncDisposable)fixture.Client).DisposeAsync().AsTask();
            Assert.False(concurrentDisposal.IsCompleted);
            Assert.False(fixture.AllTransportsClosed);
            await Assert.ThrowsAsync<ObjectDisposedException>(() => Task.Run(() => ExecuteAsync(fixture.Client, mode, CancellationToken.None)).WaitAsync(TimeSpan.FromSeconds(3)));
            if (cancel) await cancellation.CancelAsync();
            fixture.Complete();
            if (cancel)
            {
                var error = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => operation.WaitAsync(TimeSpan.FromSeconds(3)));
                Assert.Equal(cancellation.Token, error.CancellationToken);
            }
            else
                Assert.Equal(0, await operation.WaitAsync(TimeSpan.FromSeconds(3)));
            await Task.WhenAll(disposing, concurrentDisposal).WaitAsync(TimeSpan.FromSeconds(3));
            Assert.True(fixture.AllTransportsClosed);
            Assert.Equal(1, fixture.CloseRequests);
        }
        finally
        {
            // 红例也放行本例RPC并观察任务；清理异常不覆盖主体中的真实失败。
            fixture.Complete();
            await Record.ExceptionAsync(() => operation.WaitAsync(TimeSpan.FromSeconds(3)));
            if (disposing is not null) await Record.ExceptionAsync(() => disposing.WaitAsync(TimeSpan.FromSeconds(3)));
        }
    }

    /// <summary>非查询RPC借出的连接同样必须归还后才能关闭。</summary>
    [Theory]
    [InlineData(IoTdbModel.Tree, false)]
    [InlineData(IoTdbModel.Tree, true)]
    [InlineData(IoTdbModel.Table, false)]
    [InlineData(IoTdbModel.Table, true)]
    public async Task DisposeDrainsNativeWriteBeforeClosing(IoTdbModel model, bool asynchronous)
    {
        using var fixture = await IoTdbNativePoolFixture.CreateAsync(model, "write");
        var operation = ExecuteAsync(fixture.Client, "write", CancellationToken.None);
        Task? disposing = null;
        try
        {
            await fixture.Started.WaitAsync(TimeSpan.FromSeconds(3));
            disposing = DisposeAsync(fixture.Client, asynchronous);
            Assert.True(SpinWait.SpinUntil(() => IsDisposed(fixture.Client), TimeSpan.FromSeconds(3)));
            Assert.False(disposing.IsCompleted);
            fixture.Complete();
            await operation.WaitAsync(TimeSpan.FromSeconds(3));
            await disposing.WaitAsync(TimeSpan.FromSeconds(3));
            Assert.True(fixture.AllTransportsClosed);
            Assert.Equal(1, fixture.CloseRequests);
        }
        finally
        {
            fixture.Complete();
            await Record.ExceptionAsync(() => operation.WaitAsync(TimeSpan.FromSeconds(3)));
            if (disposing is not null) await Record.ExceptionAsync(() => disposing.WaitAsync(TimeSpan.FromSeconds(3)));
        }
    }

    /// <summary>经正式公开入口执行真实SDK查询或写入，不直接调用测试替身。</summary>
    private static async Task<int> ExecuteAsync(object client, string mode, CancellationToken token)
    {
        const string sql = "SELECT value FROM ownership";
        if (mode == "write")
            return client is IoTdbTreeClient treeWrite ? await treeWrite.ExecuteNonQueryAsync("FLUSH", token) : await ((IoTdbTableClient)client).ExecuteNonQueryAsync("FLUSH", token);
        if (mode == "mapped")
            return (await ((IoTdbTableClient)client).ExecuteMappedQueryAsync<object?>(sql, _ => row => row.GetValue(0), token)).Count;
        if (mode == "materialized")
            return (client is IoTdbTreeClient tree ? await tree.ExecuteQueryAsync(sql, token) : await ((IoTdbTableClient)client).ExecuteQueryAsync(sql, token)).Rows.Count;
        var rows = client is IoTdbTreeClient streamingTree ? streamingTree.ExecuteQueryRowsAsync(sql, token) : ((IoTdbTableClient)client).ExecuteQueryRowsAsync(sql, token);
        var count = 0;
        await foreach (var row in rows) count++;
        return count;
    }

    /// <summary>同步释放运行在独占任务，异步释放保留真实完成时点。</summary>
    private static Task DisposeAsync(object client, bool asynchronous)
        => asynchronous ? ((IAsyncDisposable)client).DisposeAsync().AsTask() : Task.Run(((IDisposable)client).Dispose);

    /// <summary>观察正式准入标志，排除释放线程尚未开始的假交错。</summary>
    private static bool IsDisposed(object client)
        => (int)client.GetType().GetField("_disposed", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(client)! != 0;
}
