using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;

using Thrift;
using Thrift.Protocol;
using Thrift.Protocol.Entities;
using Thrift.Transport;
using Thrift.Transport.Client;

namespace TGateway.Test.IoTdbTests;

/// <summary>以独占回环端口应答真实SDK握手，第二个会话失败，后续会话允许重试恢复。</summary>
internal sealed class IoTdbOpenReplyServer : IAsyncDisposable
{
    /// <summary>本例独占的动态端口监听器。</summary>
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    /// <summary>本例总时限及退出取消，不影响其他宿主。</summary>
    private readonly CancellationTokenSource _stop = new(TimeSpan.FromSeconds(15));
    /// <summary>只保存本例已接受连接的处理任务。</summary>
    private readonly ConcurrentBag<Task> _connections = new();
    /// <summary>首次失败阶段的两个传输均收到对端EOF。</summary>
    private readonly TaskCompletionSource _twoClosed = new(TaskCreationOptions.RunContinuationsAsynchronously);
    /// <summary>重试及最终释放后的四个传输均收到对端EOF。</summary>
    private readonly TaskCompletionSource _fourClosed = new(TaskCreationOptions.RunContinuationsAsynchronously);
    /// <summary>本例接受循环。</summary>
    private readonly Task _accepting;
    /// <summary>已经接受的实际TCP连接数。</summary>
    private int _accepted;
    /// <summary>成功完成请求语句ID的会话数。</summary>
    private int _opened;
    /// <summary>实际收到的关闭会话RPC数。</summary>
    private int _closeRequests;
    /// <summary>实际收到对端EOF的连接数。</summary>
    private int _closed;

    /// <summary>启动独占动态端口，所有应答由本例协议处理任务完成。</summary>
    internal IoTdbOpenReplyServer()
    {
        _listener.Start();
        _accepting = AcceptAsync();
    }

    /// <summary>交给正式客户端的回环端口。</summary>
    internal int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;
    /// <summary>实际TCP连接数。</summary>
    internal int Accepted => Volatile.Read(ref _accepted);
    /// <summary>已经完成原生会话握手的数量。</summary>
    internal int Opened => Volatile.Read(ref _opened);
    /// <summary>真实RPC关闭请求数。</summary>
    internal int CloseRequests => Volatile.Read(ref _closeRequests);
    /// <summary>捕获原生握手中的模型方言，不保存用户名或密码。</summary>
    internal ConcurrentQueue<string> Dialects { get; } = new();
    /// <summary>服务端协议错误必须使测试失败，不能把错误夹具当成产品红例。</summary>
    internal ConcurrentQueue<Exception> Errors { get; } = new();

    /// <summary>等待真实对端关闭，不能以服务端主动Dispose代替客户端资源回收。</summary>
    internal Task WaitForClosedAsync(int expected) => expected == 2 ? _twoClosed.Task : _fourClosed.Task;

    /// <summary>接受连接后独立处理，不限制原生池的并行连接能力。</summary>
    private async Task AcceptAsync()
    {
        try
        {
            while (!_stop.IsCancellationRequested)
            {
                var client = await _listener.AcceptTcpClientAsync(_stop.Token);
                var number = Interlocked.Increment(ref _accepted);
                _connections.Add(ServeAsync(client, number));
            }
        }
        catch (Exception error) when (_stop.IsCancellationRequested && error is OperationCanceledException or SocketException or ObjectDisposedException) { }
    }

    /// <summary>读写真实Framed Thrift握手和关闭RPC，不替换生产池或客户端实现。</summary>
    private async Task ServeAsync(TcpClient client, int number)
    {
        using (client)
        using (var stream = client.GetStream())
        using (var framed = new TFramedTransport(new TStreamTransport(stream, stream, new TConfiguration())))
        {
            var protocol = new TBinaryProtocol(framed);
            try
            {
                while (!_stop.IsCancellationRequested)
                {
                    var message = await protocol.ReadMessageBeginAsync(_stop.Token);
                    await protocol.ReadStructBeginAsync(_stop.Token);
                    await protocol.ReadFieldBeginAsync(_stop.Token);
                    if (message.Name == "openSession")
                    {
                        var request = new TSOpenSessionReq();
                        await request.ReadAsync(protocol, _stop.Token);
                        await FinishArgumentsAsync(protocol);
                        Dialects.Enqueue(request.Configuration["sql_dialect"]);
                        if (number == 2)
                        {
                            await protocol.WriteMessageBeginAsync(new TMessage(message.Name, TMessageType.Exception, message.SeqID), _stop.Token);
                            await new TApplicationException(TApplicationException.ExceptionType.InternalError, "fixture rejects second open").WriteAsync(protocol, _stop.Token);
                            await protocol.WriteMessageEndAsync(_stop.Token);
                            await framed.FlushAsync(_stop.Token);
                            await ObservePeerCloseAsync(stream);
                            return;
                        }
                        await ReplyAsync(protocol, framed, message, TType.Struct, async p => await new TSOpenSessionResp
                        { Status = new TSStatus(200), ServerProtocolVersion = TSProtocolVersion.IOTDB_SERVICE_PROTOCOL_V3, SessionId = number }.WriteAsync(p, _stop.Token));
                    }
                    else if (message.Name == "requestStatementId")
                    {
                        await protocol.ReadI64Async(_stop.Token);
                        await FinishArgumentsAsync(protocol);
                        Interlocked.Increment(ref _opened);
                        await ReplyAsync(protocol, framed, message, TType.I64, async p => await p.WriteI64Async(2, _stop.Token));
                    }
                    else if (message.Name == "closeSession")
                    {
                        await new TSCloseSessionReq().ReadAsync(protocol, _stop.Token);
                        await FinishArgumentsAsync(protocol);
                        Interlocked.Increment(ref _closeRequests);
                        await ReplyAsync(protocol, framed, message, TType.Struct, async p => await new TSStatus(200).WriteAsync(p, _stop.Token));
                        await ObservePeerCloseAsync(stream);
                        return;
                    }
                    else
                        throw new InvalidDataException("Unexpected fixture RPC: " + message.Name);
                }
            }
            catch (Exception error)
            {
                if (!_stop.IsCancellationRequested) Errors.Enqueue(error);
            }
        }
    }

    /// <summary>完整消费生成RPC的外层参数结构，防止错误应答掩盖夹具协议问题。</summary>
    private async Task FinishArgumentsAsync(TProtocol protocol)
    {
        await protocol.ReadFieldEndAsync(_stop.Token);
        var end = await protocol.ReadFieldBeginAsync(_stop.Token);
        if (end.Type != TType.Stop) throw new InvalidDataException("Unexpected fixture arguments");
        await protocol.ReadStructEndAsync(_stop.Token);
        await protocol.ReadMessageEndAsync(_stop.Token);
    }

    /// <summary>使用收到的序号及真实生成返回值编码成功应答。</summary>
    private async Task ReplyAsync(TProtocol protocol, TFramedTransport framed, TMessage request, TType type, Func<TProtocol, Task> write)
    {
        await protocol.WriteMessageBeginAsync(new TMessage(request.Name, TMessageType.Reply, request.SeqID), _stop.Token);
        await protocol.WriteStructBeginAsync(new TStruct(request.Name + "_result"), _stop.Token);
        await protocol.WriteFieldBeginAsync(new TField("success", type, 0), _stop.Token);
        await write(protocol);
        await protocol.WriteFieldEndAsync(_stop.Token);
        await protocol.WriteFieldStopAsync(_stop.Token);
        await protocol.WriteStructEndAsync(_stop.Token);
        await protocol.WriteMessageEndAsync(_stop.Token);
        await framed.FlushAsync(_stop.Token);
    }

    /// <summary>只有实际读到对端EOF才记录客户端传输已释放。</summary>
    private async Task ObservePeerCloseAsync(NetworkStream stream)
    {
        if (await stream.ReadAsync(new byte[1], _stop.Token) != 0) throw new InvalidDataException("Unexpected bytes after close");
        var count = Interlocked.Increment(ref _closed);
        if (count >= 2) _twoClosed.TrySetResult();
        if (count >= 4) _fourClosed.TrySetResult();
    }

    /// <summary>仅取消本例监听和连接任务，等待退出后回收本例取消源。</summary>
    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync();
        _listener.Stop();
        await _accepting.WaitAsync(TimeSpan.FromSeconds(3));
        await Task.WhenAll(_connections.ToArray()).WaitAsync(TimeSpan.FromSeconds(3));
        _stop.Dispose();
    }
}
