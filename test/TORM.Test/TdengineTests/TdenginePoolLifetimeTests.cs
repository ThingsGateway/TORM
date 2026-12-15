using Xunit;

namespace TGateway.Test.TdengineTests;

/// <summary>对正式TDengine连接池验证归还提交、异常退出和释放的资源所有权。</summary>
public sealed class TdenginePoolLifetimeTests
{
    /// <summary>健康检查不得把结束后才归还的连接重新放进已经释放的池。</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    public async Task DisposeDuringHealthProbeClosesReturningConnection(int size)
    {
        using var fixture = new TdenginePoolLifetimeFixture(size);
        var lease = fixture.Pool.Rent();
        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        foreach (var native in fixture.Natives)
            native.Health = () => { entered.Set(); if (!release.Wait(TimeSpan.FromSeconds(3))) throw new TimeoutException("Health barrier not released"); return true; };
        var returning = Task.Run(lease.Dispose);
        try
        {
            Assert.True(entered.Wait(TimeSpan.FromSeconds(3)));
            await Task.Run(fixture.Pool.Dispose).WaitAsync(TimeSpan.FromSeconds(3));
            Assert.Equal(size - 1, fixture.Natives.Sum(native => native.DisposeCalls));
            release.Set();
            await returning.WaitAsync(TimeSpan.FromSeconds(3));
            Assert.All(fixture.Natives, native => Assert.Equal(1, native.DisposeCalls));
            Assert.Equal(0, fixture.IdleClients);
            Assert.Equal(size, fixture.FreeSlots);
        }
        finally
        {
            release.Set();
            await returning.WaitAsync(TimeSpan.FromSeconds(3));
        }
    }

    /// <summary>健康检查抛错时仍关闭连接、释放额度，并把原始错误返回归还方。</summary>
    [Fact]
    public void HealthFailureClosesClientAndReleasesSlot()
    {
        using var fixture = new TdenginePoolLifetimeFixture();
        var lease = fixture.Pool.Rent();
        fixture.Natives[0].Health = () => throw new InvalidOperationException("fixture health failure");
        var error = Assert.Throws<InvalidOperationException>(lease.Dispose);
        Assert.Contains("fixture health failure", error.Message);
        Assert.Equal(1, fixture.Natives[0].DisposeCalls);
        Assert.Equal(1, fixture.FreeSlots);
        Assert.Equal(0, fixture.IdleClients);
    }

    /// <summary>健康检查与随后关闭都失败时，保留两份错误且仍归还额度。</summary>
    [Fact]
    public void HealthAndCloseFailuresPreserveBothErrorsAndReleaseSlot()
    {
        using var fixture = new TdenginePoolLifetimeFixture();
        var lease = fixture.Pool.Rent();
        fixture.Natives[0].Health = () => throw new InvalidOperationException("fixture health failure");
        fixture.Natives[0].Close = () => throw new InvalidOperationException("fixture close failure");
        var error = Assert.Throws<AggregateException>(lease.Dispose);
        Assert.Equal(2, error.InnerExceptions.Count);
        Assert.Contains(error.InnerExceptions, value => value.Message.Contains("fixture health failure", StringComparison.Ordinal));
        Assert.Contains(error.InnerExceptions, value => value.Message.Contains("fixture close failure", StringComparison.Ordinal));
        Assert.Equal(1, fixture.Natives[0].DisposeCalls);
        Assert.Equal(1, fixture.FreeSlots);
    }

    /// <summary>池已关闭时的原生关闭异常也不能吞掉并发额度。</summary>
    [Fact]
    public void ReturningToDisposedPoolReleasesSlotWhenCloseFails()
    {
        using var fixture = new TdenginePoolLifetimeFixture();
        var lease = fixture.Pool.Rent();
        fixture.Pool.Dispose();
        fixture.Natives[0].Close = () => throw new InvalidOperationException("fixture close failure");
        Assert.Throws<InvalidOperationException>(lease.Dispose);
        Assert.Equal(1, fixture.Natives[0].DisposeCalls);
        Assert.Equal(1, fixture.FreeSlots);
    }

    /// <summary>坏连接的关闭失败保留原始错误并释放额度。</summary>
    [Fact]
    public void UnhealthyCloseFailureStillReleasesSlot()
    {
        using var fixture = new TdenginePoolLifetimeFixture();
        var lease = fixture.Pool.Rent();
        fixture.Natives[0].Health = () => false;
        fixture.Natives[0].Close = () => throw new InvalidOperationException("fixture close failure");
        Assert.Throws<InvalidOperationException>(lease.Dispose);
        Assert.Equal(1, fixture.FreeSlots);
        Assert.Equal(0, fixture.IdleClients);
    }

    /// <summary>某个空闲连接关闭失败时仍遍历其余连接，并聚合所有错误。</summary>
    [Theory]
    [InlineData(2)]
    [InlineData(4)]
    public void DisposeClosesEveryIdleClientDespiteErrors(int size)
    {
        using var fixture = new TdenginePoolLifetimeFixture(size);
        foreach (var native in fixture.Natives) native.Close = () => throw new InvalidOperationException("fixture close failure");
        var error = Record.Exception(fixture.Pool.Dispose);
        Assert.NotNull(error);
        Assert.All(fixture.Natives, native => Assert.Equal(1, native.DisposeCalls));
        var aggregate = Assert.IsType<AggregateException>(error);
        Assert.Equal(size, aggregate.InnerExceptions.Count);
        Assert.Equal(0, fixture.IdleClients);
        fixture.Pool.Dispose();
    }

    /// <summary>正常归还仍复用同一连接，额度与原生关闭次数保持一致。</summary>
    [Fact]
    public void HealthyReturnRemainsReusable()
    {
        using var fixture = new TdenginePoolLifetimeFixture();
        fixture.Pool.Rent().Dispose();
        Assert.Equal(1, fixture.IdleClients);
        Assert.Equal(1, fixture.FreeSlots);
        Assert.Equal(0, fixture.Natives[0].DisposeCalls);
        fixture.Pool.Rent().Dispose();
        fixture.Pool.Dispose();
        Assert.Equal(1, fixture.Natives[0].DisposeCalls);
    }

    /// <summary>健康标记失效时成功关闭而不重新缓存连接。</summary>
    [Fact]
    public void UnhealthyReturnClosesInsteadOfCaching()
    {
        using var fixture = new TdenginePoolLifetimeFixture();
        var lease = fixture.Pool.Rent();
        fixture.Natives[0].Health = () => false;
        lease.Dispose();
        Assert.Equal(1, fixture.Natives[0].DisposeCalls);
        Assert.Equal(1, fixture.FreeSlots);
        Assert.Equal(0, fixture.IdleClients);
    }

    /// <summary>释放后归还活动租约时关闭一次，重复租约释放不多归还额度。</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RepeatedLeaseDisposePreservesOwnership(bool disposePoolFirst)
    {
        using var fixture = new TdenginePoolLifetimeFixture();
        var lease = fixture.Pool.Rent();
        if (disposePoolFirst) fixture.Pool.Dispose();
        lease.Dispose();
        lease.Dispose();
        Assert.Equal(1, fixture.FreeSlots);
        fixture.Pool.Dispose();
        Assert.Equal(1, fixture.Natives[0].DisposeCalls);
    }

    /// <summary>池释放后新租约必须在任何新原生连接创建之前被拒绝。</summary>
    [Fact]
    public void RentAfterDisposeFailsWithoutOpeningConnection()
    {
        using var fixture = new TdenginePoolLifetimeFixture();
        fixture.Pool.Dispose();
        Assert.Throws<ObjectDisposedException>(() => fixture.Pool.Rent());
        Assert.Equal(1, fixture.Natives[0].DisposeCalls);
        Assert.Equal(1, fixture.FreeSlots);
    }

    /// <summary>两个额度仍能独立租出，未被归还同步扩大为全程串行。</summary>
    [Fact]
    public void IndependentLeasesRemainConcurrent()
    {
        using var fixture = new TdenginePoolLifetimeFixture(2);
        var first = fixture.Pool.Rent();
        var second = fixture.Pool.Rent();
        Assert.Equal(0, fixture.FreeSlots);
        Assert.Equal(0, fixture.IdleClients);
        first.Dispose();
        second.Dispose();
        Assert.Equal(2, fixture.FreeSlots);
        fixture.Pool.Dispose();
        Assert.All(fixture.Natives, native => Assert.Equal(1, native.DisposeCalls));
    }

    /// <summary>异步租约等待真实额度归还，接手空闲连接后仍能正常归还同一额度。</summary>
    [Fact]
    public async Task RentAsyncWaitsForReturningLease()
    {
        using var fixture = new TdenginePoolLifetimeFixture();
        using var first = fixture.Pool.Rent();
        using var budget = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        budget.CancelAfter(TimeSpan.FromSeconds(3));
        var pending = fixture.Pool.RentAsync(budget.Token);
        Assert.False(pending.IsCompleted);
        first.Dispose();
        using (await pending)
        {
            Assert.Equal(0, fixture.IdleClients);
            Assert.Equal(0, fixture.FreeSlots);
            Assert.Equal(0, fixture.Natives[0].DisposeCalls);
        }

        Assert.Equal(1, fixture.IdleClients);
        Assert.Equal(1, fixture.FreeSlots);
    }

    /// <summary>池满时调用者取消不会消耗额度，原租约归还后仍可继续复用。</summary>
    [Fact]
    public async Task WaitingCancellationDoesNotConsumeSlot()
    {
        using var fixture = new TdenginePoolLifetimeFixture();
        var first = fixture.Pool.Rent();
        using var cancellation = new CancellationTokenSource();
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var waiting = Task.Run(() => { started.SetResult(); return fixture.Pool.Rent(cancellation.Token); });
        try
        {
            await started.Task.WaitAsync(TimeSpan.FromSeconds(3));
            await cancellation.CancelAsync();
            var error = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => waiting.WaitAsync(TimeSpan.FromSeconds(3)));
            Assert.Equal(cancellation.Token, error.CancellationToken);
            first.Dispose();
            fixture.Pool.Rent().Dispose();
            Assert.Equal(1, fixture.FreeSlots);
        }
        finally
        {
            await cancellation.CancelAsync();
            first.Dispose();
        }
    }
}
