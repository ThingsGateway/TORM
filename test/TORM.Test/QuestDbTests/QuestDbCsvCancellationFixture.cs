using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace TGateway.Test.QuestDbTests;

/// <summary>独占回环端口，在实际CSV请求体或导入响应阶段停顿并观察取消后连接关闭。</summary>
internal sealed class QuestDbCsvCancellationFixture : IAsyncDisposable
{
    /// <summary>仅表示测试服务确认一行的合法导入响应。</summary>
    private const string SuccessJson = """{"status":"OK","rowsRejected":0,"rowsImported":1,"header":true,"columns":[]}""";
    /// <summary>本用例独占的监听器。</summary>
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    /// <summary>限制整个夹具生命周期，并取消本夹具拥有的网络操作。</summary>
    private readonly CancellationTokenSource _shutdown = new(TimeSpan.FromSeconds(20));
    /// <summary>零为请求体、一为响应头、二为响应体阶段。</summary>
    private readonly int _stage;
    /// <summary>前序批次成功后要阻塞的实际请求序号，负数表示全部正常响应。</summary>
    private readonly int _stallIndex;
    /// <summary>真实到达指定传输阶段后才释放测试。</summary>
    private readonly TaskCompletionSource _entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
    /// <summary>客户端取消完成后才允许读取残余请求体，避免接收器提前解除上传背压。</summary>
    private readonly TaskCompletionSource _allowDrain = new(TaskCreationOptions.RunContinuationsAsynchronously);
    /// <summary>实际读到EOF或连接重置后报告请求已经释放。</summary>
    private readonly TaskCompletionSource _peerClosed = new(TaskCreationOptions.RunContinuationsAsynchronously);
    /// <summary>夹具释放时必须等待的唯一处理循环。</summary>
    private readonly Task _completion;
    /// <summary>只统计实际到达服务端的请求。</summary>
    internal ConcurrentQueue<CsvImportCapture> Requests { get; } = new();
    /// <summary>生产客户端只连接本夹具拥有的随机端口。</summary>
    internal string ConnectionString => $"Host=127.0.0.1;Port={((IPEndPoint)_listener.LocalEndpoint).Port};ReadTimeout=15";
    /// <summary>已到达受控停顿边界。</summary>
    internal Task Entered => _entered.Task;
    /// <summary>对端真实关闭的观测任务。</summary>
    internal Task PeerClosed => _peerClosed.Task;

    /// <summary>启动独占处理器，不使用共享宿主、外部数据库或常驻模型。</summary>
    internal QuestDbCsvCancellationFixture(int stage, int stallIndex)
    {
        _stage = stage;
        _stallIndex = stallIndex;
        _listener.Start();
        _completion = RunAsync();
    }

    /// <summary>请求体只读取首字节后保持背压，取消完成后才排空并观察EOF。</summary>
    internal void ReleaseDrain() => _allowDrain.TrySetResult();

    /// <summary>逐字节读取HTTP头，避免文本读取器预取请求体掩盖上传停顿阶段。</summary>
    private async Task<(string Header, int Length)> ReadHeaderAsync(NetworkStream stream)
    {
        using var header = new MemoryStream();
        var one = new byte[1];
        var tail = 0;
        while (header.Length < 65536)
        {
            await stream.ReadExactlyAsync(one, _shutdown.Token);
            header.WriteByte(one[0]);
            tail = (tail << 8) | one[0];
            if (tail == 0x0D0A0D0A) break;
        }
        var text = Encoding.ASCII.GetString(header.ToArray());
        if (tail != 0x0D0A0D0A || !text.StartsWith("POST /imp?", StringComparison.Ordinal))
            throw new InvalidDataException("Expected a bounded QuestDB CSV POST request.");
        var lengthLine = text.Split(string.Concat((char)13, (char)10)).Single(line => line.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase));
        var length = int.Parse(lengthLine[(lengthLine.IndexOf(':') + 1)..], CultureInfo.InvariantCulture);
        if (length < 1 || length > 20 * 1024 * 1024) throw new InvalidDataException("Unexpected import body length.");
        return (text, length);
    }

    /// <summary>发送完整响应或声明完整长度但只发送部分响应体，保持真实HTTP取消边界。</summary>
    private async Task RespondAsync(NetworkStream stream, bool partial)
    {
        var body = Encoding.UTF8.GetBytes(SuccessJson);
        var ending = string.Concat((char)13, (char)10);
        var header = Encoding.ASCII.GetBytes($"HTTP/1.1 200 OK{ending}Content-Type: application/json{ending}Content-Length: {body.Length}{ending}Connection: close{ending}{ending}");
        await stream.WriteAsync(header, _shutdown.Token);
        await stream.WriteAsync(body.AsMemory(0, partial ? 5 : body.Length), _shutdown.Token);
        await stream.FlushAsync(_shutdown.Token);
    }

    /// <summary>完成请求头验证后按指定边界读取，取消请求结束后继续接受同客户端的新批次。</summary>
    private async Task RunAsync()
    {
        try
        {
            while (!_shutdown.IsCancellationRequested)
            {
                using var connection = await _listener.AcceptTcpClientAsync(_shutdown.Token);
                if (_stage == 0) connection.ReceiveBufferSize = 1024;
                await using var stream = connection.GetStream();
                var (header, length) = await ReadHeaderAsync(stream);
                var stalled = Requests.Count == _stallIndex;
                var bytes = new byte[stalled && _stage == 0 ? 1 : length];
                await stream.ReadExactlyAsync(bytes, _shutdown.Token);
                Requests.Enqueue(new CsvImportCapture(header, Encoding.UTF8.GetString(bytes), length, bytes.Length));
                if (!stalled) { await RespondAsync(stream, false); continue; }
                if (_stage == 2) await RespondAsync(stream, true);
                _entered.TrySetResult();
                await _allowDrain.Task.WaitAsync(_shutdown.Token);
                try
                {
                    var buffer = new byte[8192];
                    while (await stream.ReadAsync(buffer, _shutdown.Token) != 0) { }
                }
                catch (IOException) when (!_shutdown.IsCancellationRequested) { }
                _peerClosed.TrySetResult();
            }
        }
        catch (Exception error) when (_shutdown.IsCancellationRequested && error is OperationCanceledException or SocketException or IOException) { }
        catch (Exception error)
        {
            _entered.TrySetException(error);
            _peerClosed.TrySetException(error);
            throw;
        }
    }

    /// <summary>仅取消本夹具拥有的网络请求并等待处理循环退出。</summary>
    public async ValueTask DisposeAsync()
    {
        ReleaseDrain();
        await _shutdown.CancelAsync();
        _listener.Stop();
        try { await _completion.WaitAsync(TimeSpan.FromSeconds(3)); }
        finally { _shutdown.Dispose(); }
    }
}

/// <summary>记录HTTP线上实际头、已读内容和声明长度，不从客户端调用意图推算请求。</summary>
internal sealed record CsvImportCapture(string Header, string Body, int DeclaredBytes, int ReadBytes);
