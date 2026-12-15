using QuestDbDriver;

using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Text;

namespace TGateway.Test.QuestDbTests;

/// <summary>保留真实QuestDB客户端，仅替换最外层HTTP传输以观察响应所有权。</summary>
internal sealed class QuestDbHttpProbe : IDisposable
{
    /// <summary>实际执行所有待测方法的正式客户端。</summary>
    internal QuestDbClient Client { get; }
    /// <summary>只统计已经进入HTTP处理器的请求。</summary>
    internal int Requests => Volatile.Read(ref _requests);
    /// <summary>避免并发请求丢失计数。</summary>
    private int _requests;

    /// <summary>释放构造时的默认传输，再注入受控处理器；不替代任何产品方法。</summary>
    internal QuestDbHttpProbe(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> respond,
        Func<HttpRequestMessage, CancellationToken, HttpResponseMessage>? respondSynchronously = null)
    {
        Client = new QuestDbClient(new ConnectionStringBuilder { Host = "127.0.0.1", Port = 1, ReadTimeout = 30 });
        var field = typeof(QuestDbClient).GetField("_httpClient", BindingFlags.NonPublic | BindingFlags.Instance)!;
        ((HttpClient)field.GetValue(Client)!).Dispose();
        field.SetValue(Client, new HttpClient(new ProbeHandler(() => Interlocked.Increment(ref _requests), respond, respondSynchronously))
        { Timeout = TimeSpan.FromSeconds(30) });
    }

    /// <summary>通过产品的真实释放入口取消本夹具拥有的传输。</summary>
    public void Dispose() => Client.Dispose();

    /// <summary>只控制传输边界，不复制客户端的超时、反序列化或清理逻辑。</summary>
    private sealed class ProbeHandler(Action countRequest, Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> respond,
        Func<HttpRequestMessage, CancellationToken, HttpResponseMessage>? respondSynchronously) : HttpMessageHandler
    {
        /// <summary>将异步请求与真实取消令牌交给查询夹具。</summary>
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            countRequest();
            return respond(request, cancellationToken);
        }

        /// <summary>立即返回或抛出受控结果，便于观察同步 HTTP 探测的响应所有权。</summary>
        protected override HttpResponseMessage Send(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            countRequest();
            return respondSynchronously == null ? base.Send(request, cancellationToken) : respondSynchronously(request, cancellationToken);
        }
    }
}

/// <summary>观察响应内容的确定性释放；断言后由测试using兜底清理红例。</summary>
internal sealed class QuestDbTrackedContent(string value) : StringContent(value, Encoding.UTF8, "application/json")
{
    /// <summary>内容资源被释放的次数。</summary>
    private int _disposeCalls;
    /// <summary>在夹具兜底释放之前读取产品已经执行的次数。</summary>
    internal int DisposeCalls => Volatile.Read(ref _disposeCalls);
    /// <summary>记录真实响应Dispose对内容的所有权释放。</summary>
    protected override void Dispose(bool disposing)
    {
        if (disposing) Interlocked.Increment(ref _disposeCalls);
        base.Dispose(disposing);
    }
}

/// <summary>独占随机回环端口，在响应头或响应体阶段等待客户端取消并提供后续恢复响应。</summary>
internal sealed class QuestDbHttpLoopback : IAsyncDisposable
{
    /// <summary>不连接外部数据库的真实格式恢复响应。</summary>
    internal const string SuccessJson = """{"columns":[{"name":"value","type":"LONG"}],"dataset":[[7]]}""";
    /// <summary>本夹具唯一拥有的回环监听器。</summary>
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    /// <summary>限制整个夹具最长存活时间并取消自有网络操作。</summary>
    private readonly CancellationTokenSource _shutdown = new(TimeSpan.FromSeconds(15));
    /// <summary>只在第一个请求进入指定停顿阶段后通知测试。</summary>
    private readonly TaskCompletionSource<bool> _entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
    /// <summary>服务端观测到客户端断开后才允许断言取消已释放网络请求。</summary>
    private readonly TaskCompletionSource<bool> _peerClosed = new(TaskCreationOptions.RunContinuationsAsynchronously);
    /// <summary>释放时等待本夹具的全部处理完成。</summary>
    private readonly Task _completion;
    /// <summary>第一个请求是否已发送响应头及部分响应体。</summary>
    private readonly bool _stallBody;
    /// <summary>是否继续处理取消后的同客户端恢复请求。</summary>
    private readonly bool _expectRecovery;
    /// <summary>第一条请求的目标前缀，区分状态探测与查询。</summary>
    private readonly string _firstRequest;
    /// <summary>记录真实收到的请求数量。</summary>
    private int _requests;
    /// <summary>产品客户端仅使用本夹具占用的临时端口。</summary>
    internal string ConnectionString => $"Host=127.0.0.1;Port={((IPEndPoint)_listener.LocalEndpoint).Port};ReadTimeout=10";
    /// <summary>第一个请求已经进入等待阶段。</summary>
    internal Task Entered => _entered.Task;
    /// <summary>对端真实断开的观测结果。</summary>
    internal Task PeerClosed => _peerClosed.Task;
    /// <summary>处理器实际收到的请求数，不由调用方意图推算。</summary>
    internal int Requests => Volatile.Read(ref _requests);

    /// <summary>启动有限数量请求的独占处理器，不创建后台常驻模型。</summary>
    internal QuestDbHttpLoopback(bool stallBody, bool expectRecovery = true, string firstRequest = "GET /exec?query=")
    {
        _stallBody = stallBody;
        _expectRecovery = expectRecovery;
        _firstRequest = firstRequest;
        _listener.Start();
        _completion = RunAsync();
    }

    /// <summary>读取完整 GET 请求头，分别校验首次请求和恢复查询的目标。</summary>
    private async Task ReadRequestAsync(NetworkStream stream, string requestPrefix)
    {
        using var reader = new StreamReader(stream, Encoding.ASCII, leaveOpen: true);
        var request = await reader.ReadLineAsync(_shutdown.Token);
        if (request is null || !request.StartsWith(requestPrefix, StringComparison.Ordinal))
            throw new InvalidDataException($"Expected a QuestDB request beginning with '{requestPrefix}'.");
        while (!string.IsNullOrEmpty(await reader.ReadLineAsync(_shutdown.Token))) { }
        Interlocked.Increment(ref _requests);
    }

    /// <summary>按HTTP声明长度发送完整或部分JSON，部分响应不会被误判为EOF。</summary>
    private async Task RespondAsync(NetworkStream stream, bool partial)
    {
        var body = Encoding.UTF8.GetBytes(SuccessJson);
        var ending = string.Concat((char)13, (char)10);
        var header = Encoding.ASCII.GetBytes($"HTTP/1.1 200 OK{ending}Content-Type: application/json{ending}Content-Length: {body.Length}{ending}Connection: close{ending}{ending}");
        await stream.WriteAsync(header, _shutdown.Token);
        await stream.WriteAsync(body.AsMemory(0, partial ? 5 : body.Length), _shutdown.Token);
        await stream.FlushAsync(_shutdown.Token);
    }

    /// <summary>先观察第一条请求关闭，再接受同客户端恢复请求，避免固定延迟与竞态断言。</summary>
    private async Task RunAsync()
    {
        try
        {
            using (var connection = await _listener.AcceptTcpClientAsync(_shutdown.Token))
            {
                await using var stream = connection.GetStream();
                await ReadRequestAsync(stream, _firstRequest);
                if (_stallBody) await RespondAsync(stream, true);
                _entered.TrySetResult(true);
                try
                {
                    var read = await stream.ReadAsync(new byte[1], _shutdown.Token);
                    if (read != 0) throw new InvalidDataException("Unexpected request body.");
                }
                catch (IOException) when (!_shutdown.IsCancellationRequested) { }
                _peerClosed.TrySetResult(true);
            }
            if (_expectRecovery)
            {
                using var connection = await _listener.AcceptTcpClientAsync(_shutdown.Token);
                await using var stream = connection.GetStream();
                await ReadRequestAsync(stream, "GET /exec?query=");
                await RespondAsync(stream, false);
            }
        }
        catch (Exception error) when (_shutdown.IsCancellationRequested && error is OperationCanceledException or SocketException or IOException) { }
    }

    /// <summary>仅取消和释放本夹具的网络资源，并等待处理任务退出。</summary>
    public async ValueTask DisposeAsync()
    {
        await _shutdown.CancelAsync();
        _listener.Stop();
        try { await _completion.WaitAsync(TimeSpan.FromSeconds(3)); }
        finally { _shutdown.Dispose(); }
    }
}
