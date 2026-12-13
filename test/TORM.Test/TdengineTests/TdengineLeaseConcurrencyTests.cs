using System.Collections.Concurrent;

using TORM.TaosData;

using Xunit;

namespace TGateway.Test.TdengineTests;

/// <summary>用独立线程只竞争公开租约Dispose，任何额度或连接丢失都会在下一次租借前停止。</summary>
public sealed class TdengineLeaseConcurrencyTests(ITestOutputHelper output)
{
    /// <summary>两个同时释放者必须由同一赢家持有连接与来源池，不能各拿走一半所有权。</summary>
    [Fact]
    public async Task ConcurrentDisposeMustReturnClientAndSlotTogether()
    {
        const int iterations = 30000;
        using var fixture = new TdenginePoolLifetimeFixture();
        using var barrier = new Barrier(3);
        var errors = new ConcurrentQueue<Exception>();
        TdengineClientLease? current = null;
        var stop = 0;
        var lostAt = -1;
        var workers = new[]
        {
            Task.Factory.StartNew(Release, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default),
            Task.Factory.StartNew(Release, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default)
        };
        try
        {
            for (var index = 0; index < iterations; index++)
            {
                current = fixture.Pool.Rent();
                if (!barrier.SignalAndWait(TimeSpan.FromSeconds(3))) throw new TimeoutException("Start barrier");
                if (!barrier.SignalAndWait(TimeSpan.FromSeconds(3))) throw new TimeoutException("Finish barrier");
                if (fixture.FreeSlots != 1 || fixture.IdleClients != 1 || fixture.Natives[0].DisposeCalls != 0)
                {
                    lostAt = index;
                    break;
                }
            }
        }
        finally
        {
            Volatile.Write(ref stop, 1);
            if (!barrier.SignalAndWait(TimeSpan.FromSeconds(3))) throw new TimeoutException("Stop barrier");
            await Task.WhenAll(workers).WaitAsync(TimeSpan.FromSeconds(3));
        }
        output.WriteLine($"lostAt={lostAt}, freeSlots={fixture.FreeSlots}, idle={fixture.IdleClients}, nativeClose={fixture.Natives[0].DisposeCalls}");
        Assert.Empty(errors);
        Assert.True(lostAt < 0, $"租约并发释放遗失来源池：iteration={lostAt}, freeSlots={fixture.FreeSlots}, idle={fixture.IdleClients}, nativeClose={fixture.Natives[0].DisposeCalls}");

        /// <summary>循环复用同一线程，只同步开始/完成边界，不插桩产品实现。</summary>
        void Release()
        {
            while (true)
            {
                if (!barrier.SignalAndWait(TimeSpan.FromSeconds(3))) throw new TimeoutException("Worker start");
                if (Volatile.Read(ref stop) != 0) return;
                try { current!.Dispose(); } catch (Exception error) { errors.Enqueue(error); }
                if (!barrier.SignalAndWait(TimeSpan.FromSeconds(3))) throw new TimeoutException("Worker finish");
            }
        }
    }
}
