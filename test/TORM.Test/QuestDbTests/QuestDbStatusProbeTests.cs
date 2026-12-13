using System.Net;

using Xunit;

namespace TGateway.Test.QuestDbTests;

/// <summary>验证正式同步状态探测的五秒取消边界与响应所有权。</summary>
public sealed class QuestDbStatusProbeTests
{
    /// <summary>成功和失败HTTP状态都必须释放状态响应，断言先于测试using兜底清理。</summary>
    [Theory]
    [InlineData(HttpStatusCode.OK, true)]
    [InlineData(HttpStatusCode.ServiceUnavailable, false)]
    public void StatusProbeDisposesEveryResponse(HttpStatusCode status, bool expected)
    {
        var content = new QuestDbTrackedContent("status");
        using var response = new HttpResponseMessage(status) { Content = content };
        using var probe = new QuestDbHttpProbe((_, _) => Task.FromResult(response));

        Assert.Equal(expected, probe.Client.IsAvailable());
        Assert.Equal(1, content.DisposeCalls);
        Assert.Equal(1, probe.Requests);
    }

    /// <summary>五秒到期必须取消实际在途状态请求，且后续同客户端查询仍可使用。</summary>
    [Fact]
    public async Task StatusDeadlineCancelsPendingRequestAndKeepsClientReusable()
    {
        var entered = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var canceled = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var content = new QuestDbTrackedContent(QuestDbHttpLoopback.SuccessJson);
        using var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
        using var probe = new QuestDbHttpProbe(async (request, token) =>
        {
            if (request.RequestUri!.AbsolutePath == "/status")
            {
                entered.TrySetResult(true);
                try { await Task.Delay(Timeout.InfiniteTimeSpan, token); }
                finally { canceled.TrySetResult(token.IsCancellationRequested); }
            }
            return response;
        });
        var status = Task.Run(probe.Client.IsAvailable);
        try
        {
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(3));
            Assert.False(await status.WaitAsync(TimeSpan.FromSeconds(7)));
            Assert.True(await canceled.Task.WaitAsync(TimeSpan.FromSeconds(3)));
            Assert.Equal(7L, (await probe.Client.QueryAsync("SELECT after_status_timeout")).Dataset![0][0]!.Value.GetInt64());
            Assert.Equal(1, content.DisposeCalls);
            Assert.Equal(2, probe.Requests);
        }
        finally
        {
            probe.Client.Dispose();
            await status.WaitAsync(TimeSpan.FromSeconds(3));
        }
    }

    /// <summary>传输失败仍按公开同步探测契约返回false，不泄漏异常。</summary>
    [Fact]
    public void StatusTransportFailureReturnsFalse()
    {
        using var probe = new QuestDbHttpProbe((_, _) => Task.FromException<HttpResponseMessage>(new HttpRequestException("controlled transport failure")));
        Assert.False(probe.Client.IsAvailable());
        Assert.Equal(1, probe.Requests);
    }

    /// <summary>客户端释放中止正在运行的状态探测，释放后的探测不再进入传输。</summary>
    [Fact]
    public async Task DisposeStopsStatusProbeAndRejectsNewProbe()
    {
        var entered = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var probe = new QuestDbHttpProbe(async (_, token) =>
        {
            entered.TrySetResult(true);
            await Task.Delay(Timeout.InfiniteTimeSpan, token);
            throw new InvalidOperationException("Unreachable after cancellation.");
        });
        var status = Task.Run(probe.Client.IsAvailable);
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(3));

        probe.Client.Dispose();
        Assert.False(await status.WaitAsync(TimeSpan.FromSeconds(3)));
        Assert.False(probe.Client.IsAvailable());
        Assert.Equal(1, probe.Requests);
    }
}
