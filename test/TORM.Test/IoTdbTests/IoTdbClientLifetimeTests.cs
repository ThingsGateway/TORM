using System.Reflection;

using TORM.IoTDB;

using Xunit;

namespace TGateway.Test.IoTdbTests;

/// <summary>用首次打开门闩固定释放交错，验证两种原生客户端不会破坏排队打开或其取消。</summary>
public sealed class IoTdbClientLifetimeTests
{
    /// <summary>释放等待打开临界区，排队调用醒来后拒绝使用已释放客户端。</summary>
    [Theory]
    [InlineData(IoTdbModel.Tree, false)]
    [InlineData(IoTdbModel.Tree, true)]
    [InlineData(IoTdbModel.Table, false)]
    [InlineData(IoTdbModel.Table, true)]
    public async Task DisposeWaitsForOpenGateAndRejectsQueuedOpen(IoTdbModel model, bool asynchronous)
    {
        var client = CreateClient(model);
        var gate = GetGate(client);
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(8));
        await gate.WaitAsync(deadline.Token);
        var held = true;
        var queued = OpenAsync(client, deadline.Token);
        Task? disposing = null;
        try
        {
            Assert.False(queued.IsCompleted);
            disposing = DisposeAsync(client, asynchronous);
            Assert.True(SpinWait.SpinUntil(() => IsDisposed(client), TimeSpan.FromSeconds(3)));
            Assert.False(disposing.IsCompleted);
            gate.Release();
            held = false;

            await Assert.ThrowsAsync<ObjectDisposedException>(() => queued.WaitAsync(deadline.Token));
            await disposing.WaitAsync(deadline.Token);
            await Assert.ThrowsAsync<ObjectDisposedException>(() => OpenAsync(client, deadline.Token));
        }
        finally
        {
            // 红例也解除独占门闩并观察排队任务；单独容忍旧版提前释放门闩造成的清理异常。
            if (held)
            {
                try { gate.Release(); }
                catch (ObjectDisposedException) { }
            }
            await deadline.CancelAsync();
            try { await queued.WaitAsync(TimeSpan.FromSeconds(2)); }
            catch (Exception error) when (error is OperationCanceledException or ObjectDisposedException) { }
            // 旧版 Dispose 会遗失信号量等待者；保留主断言，不让有界清理超时覆盖真实失败。
            catch (TimeoutException) { }
            if (disposing is not null)
                await disposing.WaitAsync(TimeSpan.FromSeconds(2));
            await ((IAsyncDisposable)client).DisposeAsync();
        }
    }

    /// <summary>排队取消保留原令牌，不能阻止后续同步或异步释放。</summary>
    [Theory]
    [InlineData(IoTdbModel.Tree, false)]
    [InlineData(IoTdbModel.Tree, true)]
    [InlineData(IoTdbModel.Table, false)]
    [InlineData(IoTdbModel.Table, true)]
    public async Task QueuedCancellationPreservesTokenAndAllowsDispose(IoTdbModel model, bool asynchronous)
    {
        var client = CreateClient(model);
        var gate = GetGate(client);
        using var cancellation = new CancellationTokenSource();
        await gate.WaitAsync();
        try
        {
            var queued = OpenAsync(client, cancellation.Token);
            Assert.False(queued.IsCompleted);
            await cancellation.CancelAsync();
            var error = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => queued.WaitAsync(TimeSpan.FromSeconds(3)));
            Assert.Equal(cancellation.Token, error.CancellationToken);
        }
        finally
        {
            gate.Release();
            await DisposeAsync(client, asynchronous).WaitAsync(TimeSpan.FromSeconds(3));
        }
    }

    /// <summary>未打开客户端重复释放保持幂等，释放后的打开明确失败。</summary>
    [Theory]
    [InlineData(IoTdbModel.Tree, false)]
    [InlineData(IoTdbModel.Tree, true)]
    [InlineData(IoTdbModel.Table, false)]
    [InlineData(IoTdbModel.Table, true)]
    public async Task RepeatedDisposeWithoutOpenRemainsIdempotent(IoTdbModel model, bool asynchronous)
    {
        var client = CreateClient(model);
        await DisposeAsync(client, asynchronous).WaitAsync(TimeSpan.FromSeconds(3));
        await DisposeAsync(client, !asynchronous).WaitAsync(TimeSpan.FromSeconds(3));
        await Assert.ThrowsAsync<ObjectDisposedException>(() => OpenAsync(client, CancellationToken.None));
    }

    /// <summary>仅创建用例独占的原生池，不访问数据库或共享宿主。</summary>
    private static object CreateClient(IoTdbModel model)
    {
        var options = new IoTdbConnectionOptions
        {
            Model = model,
            RootPath = model == IoTdbModel.Tree ? "root.lifetime" : null,
            Database = model == IoTdbModel.Table ? "lifetime" : null,
            PoolSize = 1
        };
        return model == IoTdbModel.Tree ? new IoTdbTreeClient(options) : new IoTdbTableClient(options);
    }

    /// <summary>直接占用真实门闩固定交错，不引入产品测试接口。</summary>
    private static SemaphoreSlim GetGate(object client)
        => Assert.IsType<SemaphoreSlim>(client.GetType().GetField("_openGate", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(client));

    /// <summary>观察释放准入标志，避免凭延时推测线程是否已经进入。</summary>
    private static bool IsDisposed(object client)
        => (int)client.GetType().GetField("_disposed", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(client)! != 0;

    /// <summary>调用两个正式公开打开入口。</summary>
    private static Task OpenAsync(object client, CancellationToken token)
        => client is IoTdbTreeClient tree ? tree.OpenAsync(token) : ((IoTdbTableClient)client).OpenAsync(token);

    /// <summary>同步释放使用独占任务，异步释放保留真实完成状态。</summary>
    private static Task DisposeAsync(object client, bool asynchronous)
        => asynchronous ? ((IAsyncDisposable)client).DisposeAsync().AsTask() : Task.Run(((IDisposable)client).Dispose);
}
