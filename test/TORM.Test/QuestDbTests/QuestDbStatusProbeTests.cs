using QuestDbDriver;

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
        using var probe = new QuestDbHttpProbe((_, _) => Task.FromResult(response), (_, _) => response);

        Assert.Equal(expected, probe.Client.IsAvailable());
        Assert.Equal(1, content.DisposeCalls);
        Assert.Equal(1, probe.Requests);
    }

    /// <summary>五秒到期必须取消实际在途状态请求，且后续同客户端查询仍可使用。</summary>
    [Fact]
    public async Task StatusDeadlineCancelsPendingRequestAndKeepsClientReusable()
    {
        await using var server = new QuestDbHttpLoopback(stallBody: false, firstRequest: "GET /status ");
        using var client = new QuestDbClient(new ConnectionStringBuilder(server.ConnectionString));
        var status = Task.Run(client.IsAvailable);
        try
        {
            await server.Entered.WaitAsync(TimeSpan.FromSeconds(3));
            Assert.False(await status.WaitAsync(TimeSpan.FromSeconds(7)));
            await server.PeerClosed.WaitAsync(TimeSpan.FromSeconds(3));
            Assert.Equal(7L, (await client.QueryAsync("SELECT after_status_timeout")).Dataset![0][0]!.Value.GetInt64());
            Assert.Equal(2, server.Requests);
        }
        finally
        {
            client.Dispose();
            await status.WaitAsync(TimeSpan.FromSeconds(3));
        }
    }

    /// <summary>传输失败仍按公开同步探测契约返回false，不泄漏异常。</summary>
    [Fact]
    public void StatusTransportFailureReturnsFalse()
    {
        using var probe = new QuestDbHttpProbe(
            static (_, _) => throw new InvalidOperationException("The status probe must use synchronous HTTP."),
            static (_, _) => throw new HttpRequestException("controlled transport failure"));
        Assert.False(probe.Client.IsAvailable());
        Assert.Equal(1, probe.Requests);
    }

    /// <summary>客户端释放中止正在运行的状态探测，释放后的探测不再进入传输。</summary>
    [Fact]
    public async Task DisposeStopsStatusProbeAndRejectsNewProbe()
    {
        await using var server = new QuestDbHttpLoopback(stallBody: false, expectRecovery: false, firstRequest: "GET /status ");
        using var client = new QuestDbClient(new ConnectionStringBuilder(server.ConnectionString));
        var status = Task.Run(client.IsAvailable);
        await server.Entered.WaitAsync(TimeSpan.FromSeconds(3));

        client.Dispose();
        Assert.False(await status.WaitAsync(TimeSpan.FromSeconds(3)));
        await server.PeerClosed.WaitAsync(TimeSpan.FromSeconds(3));
        Assert.False(client.IsAvailable());
        Assert.Equal(1, server.Requests);
    }
}
