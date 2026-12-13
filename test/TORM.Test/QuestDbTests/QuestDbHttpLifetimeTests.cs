using QuestDbDriver;

using System.Net;
using System.Text.Json;

using TORM.QuestDb;

using Xunit;

namespace TGateway.Test.QuestDbTests;

/// <summary>通过真实回环HTTP验证查询消费者的取消、释放、超时及同客户端恢复。</summary>
public sealed class QuestDbHttpLifetimeTests
{
    /// <summary>响应头或响应体等待中的目录查询取消后，服务端连接关闭且同一消费者可以再次查询。</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CancelInFlightQueryClosesRequestAndRecovers(bool stallBody)
    {
        await using var server = new QuestDbHttpLoopback(stallBody);
        using var client = new QuestDbClient(new ConnectionStringBuilder(server.ConnectionString));
        var consumer = new QuestDbTableClient(client);
        using var cancellation = new CancellationTokenSource();
        var query = consumer.GetTablesAsync(1, cancellation.Token);
        await server.Entered.WaitAsync(TimeSpan.FromSeconds(3));

        await cancellation.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => query.WaitAsync(TimeSpan.FromSeconds(3)));
        await server.PeerClosed.WaitAsync(TimeSpan.FromSeconds(3));
        var recovered = await consumer.GetTablesAsync(1).WaitAsync(TimeSpan.FromSeconds(3));

        Assert.Equal(7L, Assert.Single(Assert.Single(recovered.Rows)));
        Assert.Equal(2, server.Requests);
    }

    /// <summary>真实传输的读取超时只终止当前请求，不破坏后续同客户端查询。</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ReadTimeoutClosesRequestAndRecovers(bool stallBody)
    {
        await using var server = new QuestDbHttpLoopback(stallBody);
        using var client = new QuestDbClient(new ConnectionStringBuilder(server.ConnectionString) { ReadTimeout = 1 });
        var query = client.QueryAsync("SELECT timeout");
        await server.Entered.WaitAsync(TimeSpan.FromSeconds(3));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => query.WaitAsync(TimeSpan.FromSeconds(3)));
        await server.PeerClosed.WaitAsync(TimeSpan.FromSeconds(3));
        var recovered = await client.QueryAsync("SELECT recovered").WaitAsync(TimeSpan.FromSeconds(3));

        Assert.Equal(7L, recovered.Dataset![0][0]!.Value.GetInt64());
        Assert.Equal(2, server.Requests);
    }

    /// <summary>释放真实客户端会中止响应头或响应体等待，后续请求立即被拒绝且不访问网络。</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DisposeClosesInFlightQueryAndRejectsReuse(bool stallBody)
    {
        await using var server = new QuestDbHttpLoopback(stallBody, false);
        using var client = new QuestDbClient(new ConnectionStringBuilder(server.ConnectionString));
        var query = client.QueryAsync("SELECT pending");
        await server.Entered.WaitAsync(TimeSpan.FromSeconds(3));

        client.Dispose();
        client.Dispose();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => query.WaitAsync(TimeSpan.FromSeconds(3)));
        await server.PeerClosed.WaitAsync(TimeSpan.FromSeconds(3));
        await Assert.ThrowsAsync<ObjectDisposedException>(() => client.QueryAsync("SELECT after_dispose"));
        Assert.Equal(1, server.Requests);
    }

    /// <summary>预取消在进入处理器前生效，不发送任何HTTP请求。</summary>
    [Fact]
    public async Task PreCanceledQueryDoesNotSendRequest()
    {
        await using var server = new QuestDbHttpLoopback(false, false);
        using var client = new QuestDbClient(new ConnectionStringBuilder(server.ConnectionString));
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => client.QueryAsync("SELECT canceled", cancellation.Token));
        Assert.Equal(0, server.Requests);
    }

    /// <summary>正常查询、连接测试和执行入口都确定性释放自己取得的响应。</summary>
    [Theory]
    [InlineData("query")]
    [InlineData("connection")]
    [InlineData("execute")]
    public async Task SuccessfulEntryPointDisposesResponse(string entry)
    {
        var content = new QuestDbTrackedContent(entry == "execute" ? """{"updated":3}""" : QuestDbHttpLoopback.SuccessJson);
        using var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
        using var probe = new QuestDbHttpProbe((_, _) => Task.FromResult(response));

        if (entry == "connection") await probe.Client.TestConnectionAsync();
        else if (entry == "execute") Assert.Equal(3, await probe.Client.ExecuteAsync("UPDATE test"));
        else Assert.Equal(7L, (await probe.Client.QueryAsync("SELECT value")).Dataset![0][0]!.Value.GetInt64());

        Assert.Equal(1, content.DisposeCalls);
        Assert.Equal(1, probe.Requests);
    }

    /// <summary>空响应、无效JSON和服务端错误都在抛出真实异常前后释放响应内容。</summary>
    [Theory]
    [InlineData("null", typeof(QuestDbException))]
    [InlineData("invalid json", typeof(JsonException))]
    [InlineData("""{"error":"controlled failure"}""", typeof(QuestDbException))]
    public async Task FailedQueryDisposesResponse(string body, Type expectedError)
    {
        var content = new QuestDbTrackedContent(body);
        using var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
        using var probe = new QuestDbHttpProbe((_, _) => Task.FromResult(response));

        var error = await Record.ExceptionAsync(() => probe.Client.QueryAsync("SELECT failure"));

        Assert.NotNull(error);
        Assert.True(expectedError.IsInstanceOfType(error), error.ToString());
        Assert.Equal(1, content.DisposeCalls);
    }

    /// <summary>HTTP失败不能因响应体是合法JSON而变成成功，驱动与正式目录消费者都必须拒绝并释放响应。</summary>
    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, false)]
    [InlineData(HttpStatusCode.Unauthorized, true)]
    [InlineData(HttpStatusCode.ServiceUnavailable, false)]
    [InlineData(HttpStatusCode.ServiceUnavailable, true)]
    public async Task NonSuccessQueryRejectsValidJsonAndDisposesResponse(HttpStatusCode status, bool throughConsumer)
    {
        var content = new QuestDbTrackedContent(QuestDbHttpLoopback.SuccessJson);
        using var response = new HttpResponseMessage(status) { Content = content };
        using var probe = new QuestDbHttpProbe((_, _) => Task.FromResult(response));
        var consumer = new QuestDbTableClient(probe.Client);

        var error = await Assert.ThrowsAsync<QuestDbException>(async () =>
        {
            if (throughConsumer) _ = await consumer.GetTablesAsync(1);
            else _ = await probe.Client.QueryAsync("SELECT rejected");
        });

        Assert.Contains(status.ToString(), error.Message, StringComparison.Ordinal);
        Assert.Contains(QuestDbHttpLoopback.SuccessJson, error.Message, StringComparison.Ordinal);
        Assert.Equal(1, content.DisposeCalls);
        Assert.Equal(1, probe.Requests);
    }

    /// <summary>取消单个并发请求不会取消另一个已经进入同一HttpClient的请求。</summary>
    [Fact]
    public async Task CancelOneQueryDoesNotCancelConcurrentQuery()
    {
        var firstEntered = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var secondEntered = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseSecond = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var content = new QuestDbTrackedContent(QuestDbHttpLoopback.SuccessJson);
        using var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
        using var probe = new QuestDbHttpProbe(async (request, token) =>
        {
            if (request.RequestUri!.Query.Contains("first", StringComparison.Ordinal))
            {
                firstEntered.TrySetResult(true);
                await Task.Delay(Timeout.InfiniteTimeSpan, token);
            }
            secondEntered.TrySetResult(true);
            await releaseSecond.Task.WaitAsync(token);
            return response;
        });
        using var cancellation = new CancellationTokenSource();
        var first = probe.Client.QueryAsync("SELECT first", cancellation.Token);
        var second = probe.Client.QueryAsync("SELECT second");
        await Task.WhenAll(firstEntered.Task, secondEntered.Task).WaitAsync(TimeSpan.FromSeconds(3));

        await cancellation.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => first.WaitAsync(TimeSpan.FromSeconds(3)));
        Assert.False(second.IsCompleted);
        releaseSecond.TrySetResult(true);
        Assert.Equal(7L, (await second.WaitAsync(TimeSpan.FromSeconds(3))).Dataset![0][0]!.Value.GetInt64());
        Assert.Equal(1, content.DisposeCalls);
        Assert.Equal(2, probe.Requests);
    }
}
