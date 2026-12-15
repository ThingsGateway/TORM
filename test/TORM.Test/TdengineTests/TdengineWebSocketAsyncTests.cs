using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

using TDengine.Driver;

using TORM.TaosData;

using Xunit;

namespace TGateway.Test.TdengineTests;

/// <summary>在本机真实 WebSocket 上控制响应时机，验证查询、取消、重连和额度归还。</summary>
public sealed class TdengineWebSocketAsyncTests
{
    /// <summary>连接、查询和数据块分别挂起；读出协议数据后释放服务器结果。</summary>
    [Fact]
    public async Task ColdRentAndReadWaitForProtocolResponses()
    {
        using var deadline = CreateDeadline();
        var token = deadline.Token;
        using var listener = StartListener();
        await using var pool = new TdengineClientPool(CreateOptions(listener), 1);
        var rent = pool.RentAsync(token).AsTask();
        using var socket = await AcceptAsync(listener, token);
        using var version = await ReceiveJsonAsync(socket, "version", token);
        Assert.False(rent.IsCompleted);
        await FinishLoginAsync(socket, token);
        await using var lease = await rent;

        var query = lease.QueryAsync("SELECT 42", token).AsTask();
        var queryFrame = await ReceiveAsync(socket, WebSocketMessageType.Binary, token);
        Assert.Equal("SELECT 42", Encoding.UTF8.GetString(queryFrame.AsSpan(30)));
        Assert.False(query.IsCompleted);
        await SendIntQueryResultAsync(socket, queryFrame, 73, token);
        await using var reader = await query;

        var read = reader.ReadAsync(token).AsTask();
        var fetch = await ReceiveAsync(socket, WebSocketMessageType.Binary, token);
        Assert.Equal(73UL, BinaryPrimitives.ReadUInt64LittleEndian(fetch.AsSpan(8)));
        Assert.False(read.IsCompleted);
        await socket.SendAsync(CreateIntBlock(fetch, 42).AsMemory(), WebSocketMessageType.Binary, true, token);
        Assert.True(await read);
        Assert.Equal(42, reader.GetValue("answer"));
        await reader.DisposeAsync();
        using var free = await ReceiveJsonAsync(socket, "free_result", token);
        Assert.Equal(73UL, free.RootElement.GetProperty("args").GetProperty("id").GetUInt64());
    }

    /// <summary>登录中关闭连接池时，同步和异步入口都不能在登录完成后交付新租约。</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ClosingPoolDuringLoginRejectsUndeliveredLease(bool synchronous)
    {
        using var deadline = CreateDeadline();
        var token = deadline.Token;
        using var listener = StartListener();
        await using var pool = new TdengineClientPool(CreateOptions(listener), 1);
        // 同步入口使用独立工作线程，测试线程负责驱动本机服务器的握手。
        var rent = synchronous ? Task.Run(() => pool.Rent(token), token) : pool.RentAsync(token).AsTask();
        using var socket = await AcceptAsync(listener, token);
        using var version = await ReceiveJsonAsync(socket, "version", token);
        var login = await ReceiveLoginAsync(socket, token);
        Assert.False(rent.IsCompleted);
        await pool.DisposeAsync();
        await SendLoginAsync(socket, login, token);

        await Assert.ThrowsAsync<ObjectDisposedException>(async () =>
        {
            await using var unexpected = await rent.WaitAsync(token);
        });
    }

    /// <summary>池关闭时必须唤醒排队租约，不等待仍由调用方持有的连接归还。</summary>
    [Fact]
    public async Task ClosingPoolWakesWaitersBeforeActiveLeaseReturns()
    {
        using var deadline = CreateDeadline();
        var token = deadline.Token;
        using var listener = StartListener();
        await using var pool = new TdengineClientPool(CreateOptions(listener), 1);
        var rent = pool.RentAsync(token).AsTask();
        using var socket = await AcceptAsync(listener, token);
        using var version = await ReceiveJsonAsync(socket, "version", token);
        await FinishLoginAsync(socket, token);
        await using var lease = await rent;

        using var cancel = new CancellationTokenSource();
        var cancelled = pool.RentAsync(cancel.Token).AsTask();
        var waiting = pool.RentAsync(token).AsTask();
        Assert.False(cancelled.IsCompleted);
        Assert.False(waiting.IsCompleted);
        await cancel.CancelAsync();
        var error = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => cancelled.WaitAsync(token));
        Assert.Equal(cancel.Token, error.CancellationToken);

        await pool.DisposeAsync();
        await Assert.ThrowsAsync<ObjectDisposedException>(() => waiting.WaitAsync(TimeSpan.FromSeconds(2), token));
        // 活动租约的连接由持有方释放，关闭准入不能误关连接。
        var query = lease.QueryAsync("SELECT 42", token).AsTask();
        var frame = await ReceiveAsync(socket, WebSocketMessageType.Binary, token);
        await SendIntQueryResultAsync(socket, frame, 73, token);
        await using var reader = await query;
        await reader.DisposeAsync();
        using var free = await ReceiveJsonAsync(socket, "free_result", token);
        Assert.Equal(73UL, free.RootElement.GetProperty("args").GetProperty("id").GetUInt64());
    }

    /// <summary>达到行数上限时发送结果释放帧，即使服务端仍可提供更多数据块。</summary>
    [Fact]
    public async Task BoundedQueryReleasesResultWithoutFetchingAnotherBlock()
    {
        using var deadline = CreateDeadline();
        var token = deadline.Token;
        using var listener = StartListener();
        var open = TdengineClient.OpenAsync(CreateOptions(listener), token).AsTask();
        using var socket = await AcceptAsync(listener, token);
        using var version = await ReceiveJsonAsync(socket, "version", token);
        await FinishLoginAsync(socket, token);
        await using var client = await open;

        var query = new TdengineSchemaClient(client).GetColumnsAsync("readings", 1, token).AsTask();
        var queryFrame = await ReceiveAsync(socket, WebSocketMessageType.Binary, token);
        Assert.Equal("DESCRIBE `readings`", Encoding.UTF8.GetString(queryFrame.AsSpan(30)));
        await SendIntQueryResultAsync(socket, queryFrame, 73, token);
        var fetch = await ReceiveAsync(socket, WebSocketMessageType.Binary, token);
        Assert.False(query.IsCompleted);
        await socket.SendAsync(CreateIntBlock(fetch, 42).AsMemory(), WebSocketMessageType.Binary, true, token);

        using var free = await ReceiveJsonAsync(socket, "free_result", token);
        Assert.Equal(73UL, free.RootElement.GetProperty("args").GetProperty("id").GetUInt64());
        var result = await query;
        Assert.Equal("answer", Assert.Single(result.Columns));
        Assert.Equal(42, Assert.IsType<int>(Assert.Single(Assert.Single(result.Rows))));
    }

    /// <summary>连接超过驱动期限时保留连接错误码，并为上层提供超时原因。</summary>
    [Fact]
    public async Task UpgradeTimeoutPreservesDriverErrorCodeAndTimeoutCause()
    {
        using var deadline = CreateDeadline();
        var token = deadline.Token;
        using var listener = StartListener();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var options = TdengineConnectionOptions.Parse($"Protocol=WebSocket;Host=127.0.0.1;Port={port};Username=loopback;ConnTimeout=00:00:00.500");
        var open = TdengineClient.OpenAsync(options, token).AsTask();
        using var peer = await listener.AcceptTcpClientAsync(token);

        var failure = await Assert.ThrowsAsync<TDengineError>(() => open);
        Assert.Equal((int)TDengineError.InternalErrorCode.WS_CONNECT_FAILED, failure.Code);
        Assert.IsType<TimeoutException>(failure.InnerException);
    }

    /// <summary>登录取消和查询取消均关闭未完成的会话，并允许后续租约重新连接。</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CancellationReleasesSlotAndRetiresConnection(bool duringLogin)
    {
        using var deadline = CreateDeadline();
        var token = deadline.Token;
        using var cancel = CancellationTokenSource.CreateLinkedTokenSource(token);
        using var listener = StartListener();
        await using var pool = new TdengineClientPool(CreateOptions(listener), 1);
        var rent = pool.RentAsync(cancel.Token).AsTask();
        using (var socket = await AcceptAsync(listener, token))
        {
            using var version = await ReceiveJsonAsync(socket, "version", token);
            var loginId = await ReceiveLoginAsync(socket, token);
            if (duringLogin)
            {
                Assert.False(rent.IsCompleted);
                await cancel.CancelAsync();
                await Assert.ThrowsAnyAsync<OperationCanceledException>(() => rent.WaitAsync(token));
            }
            else
            {
                await SendLoginAsync(socket, loginId, token);
                await using var lease = await rent;
                var query = lease.QueryAsync("SELECT 42", cancel.Token).AsTask();
                await ReceiveAsync(socket, WebSocketMessageType.Binary, token);
                Assert.False(query.IsCompleted);
                await cancel.CancelAsync();
                await Assert.ThrowsAnyAsync<OperationCanceledException>(() => query.WaitAsync(token));
            }
        }

        var retry = pool.RentAsync(token).AsTask();
        using var replacement = await AcceptAsync(listener, token);
        using var replacementVersion = await ReceiveJsonAsync(replacement, "version", token);
        await FinishLoginAsync(replacement, token);
        await using var returned = await retry;
    }

    /// <summary>对端断开后完成重新登录，再重发原请求并读取执行结果。</summary>
    [Fact]
    public async Task ExecuteReconnectsAndRetriesWhenSocketIsLost()
    {
        using var deadline = CreateDeadline();
        var token = deadline.Token;
        using var listener = StartListener();
        var open = TdengineClient.OpenAsync(CreateOptions(listener), token).AsTask();
        using var first = await AcceptAsync(listener, token);
        using var version = await ReceiveJsonAsync(first, "version", token);
        await FinishLoginAsync(first, token);
        await using var client = await open;
        var execution = client.ExecuteAsync("INSERT INTO sample VALUES (NOW, 42)", token).AsTask();
        var firstRequest = await ReceiveAsync(first, WebSocketMessageType.Binary, token);
        first.Dispose();

        using var replacement = await AcceptAsync(listener, token);
        using var replacementVersion = await ReceiveJsonAsync(replacement, "version", token);
        await FinishLoginAsync(replacement, token);
        var retry = await ReceiveAsync(replacement, WebSocketMessageType.Binary, token);
        Assert.Equal(firstRequest, retry);
        var requestId = BinaryPrimitives.ReadUInt64LittleEndian(retry);
        await SendJsonAsync(replacement, $$"""{"action":"query","req_id":{{requestId}},"code":0,"is_update":true,"affected_rows":1}""", token);
        Assert.Equal(1L, await execution);
    }

    /// <summary>测试总时限覆盖网络交错，同时保留测试运行器取消。</summary>
    private static CancellationTokenSource CreateDeadline()
    {
        var deadline = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(12));
        return deadline;
    }

    /// <summary>使用系统分配的回环端口，避免读取部署连接串或依赖外部数据库。</summary>
    private static TcpListener StartListener()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return listener;
    }

    /// <summary>让客户端实际执行驱动的 WebSocket 重连逻辑。</summary>
    private static TdengineConnectionOptions CreateOptions(TcpListener listener)
        => TdengineConnectionOptions.Parse($"Host=127.0.0.1;Port={((IPEndPoint)listener.LocalEndpoint).Port};Username=loopback;Protocol=WebSocket;AutoReconnect=true;ReconnectRetryCount=2;ReconnectIntervalMs=10");

    /// <summary>接收合法的 HTTP Upgrade，后续收发使用框架的 WebSocket 帧实现。</summary>
    private static async Task<WebSocket> AcceptAsync(TcpListener listener, CancellationToken token)
    {
        var tcp = await listener.AcceptTcpClientAsync(token);
        try
        {
            var stream = tcp.GetStream();
            using var headers = new StreamReader(stream, Encoding.ASCII, leaveOpen: true);
            Assert.StartsWith("GET /ws ", await headers.ReadLineAsync(token));
            const string keyHeader = "Sec-WebSocket-Key:";
            string? key = null;
            while (await headers.ReadLineAsync(token) is { Length: > 0 } line)
            {
                if (line.StartsWith(keyHeader, StringComparison.OrdinalIgnoreCase))
                    key = line[keyHeader.Length..].Trim();
            }
            Assert.NotNull(key);
            var accept = Convert.ToBase64String(SHA1.HashData(Encoding.ASCII.GetBytes(key + "258EAFA5-E914-47DA-95CA-C5AB0DC85B11")));
            var response = $"HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Accept: {accept}\r\n\r\n";
            await stream.WriteAsync(Encoding.ASCII.GetBytes(response), token);
            return WebSocket.CreateFromStream(stream, true, null, Timeout.InfiniteTimeSpan);
        }
        catch
        {
            tcp.Dispose();
            throw;
        }
    }

    /// <summary>读取客户端单帧请求，并区分二进制 SQL 与 JSON 会话命令。</summary>
    private static async Task<byte[]> ReceiveAsync(WebSocket socket, WebSocketMessageType type, CancellationToken token)
    {
        var buffer = new byte[4096];
        var message = await socket.ReceiveAsync(buffer.AsMemory(), token);
        Assert.Equal(type, message.MessageType);
        Assert.True(message.EndOfMessage);
        return buffer[..message.Count];
    }

    /// <summary>解析实际会话消息并校验操作类型。</summary>
    private static async Task<JsonDocument> ReceiveJsonAsync(WebSocket socket, string action, CancellationToken token)
    {
        var payload = await ReceiveAsync(socket, WebSocketMessageType.Text, token);
        var json = JsonDocument.Parse(payload);
        Assert.Equal(action, json.RootElement.GetProperty("action").GetString());
        return json;
    }

    /// <summary>发送服务端文本响应，携带驱动读取的原请求标识。</summary>
    private static ValueTask SendJsonAsync(WebSocket socket, string response, CancellationToken token)
        => socket.SendAsync(Encoding.UTF8.GetBytes(response).AsMemory(), WebSocketMessageType.Text, true, token);

    /// <summary>完成版本应答后取得登录请求，允许测试暂扣登录成功响应。</summary>
    private static async Task<ulong> ReceiveLoginAsync(WebSocket socket, CancellationToken token)
    {
        await SendJsonAsync(socket, """{"action":"version","req_id":0,"code":0,"version":"3.3.6.0"}""", token);
        using var login = await ReceiveJsonAsync(socket, "conn", token);
        return login.RootElement.GetProperty("args").GetProperty("req_id").GetUInt64();
    }

    /// <summary>确认当前请求的登录成功。</summary>
    private static ValueTask SendLoginAsync(WebSocket socket, ulong requestId, CancellationToken token)
        => SendJsonAsync(socket, $$"""{"action":"conn","req_id":{{requestId}},"code":0}""", token);

    /// <summary>完成当前连接的版本检查和登录。</summary>
    private static async Task FinishLoginAsync(WebSocket socket, CancellationToken token)
        => await SendLoginAsync(socket, await ReceiveLoginAsync(socket, token), token);

    /// <summary>返回一列 INT 的查询结果元数据，供后续取块和释放同一结果。</summary>
    private static ValueTask SendIntQueryResultAsync(WebSocket socket, byte[] request, ulong resultId, CancellationToken token)
    {
        var requestId = BinaryPrimitives.ReadUInt64LittleEndian(request);
        return SendJsonAsync(socket, $$"""
            {"action":"query","req_id":{{requestId}},"code":0,"id":{{resultId}},"fields_count":1,
             "fields_names":["answer"],"fields_types":[4],"fields_lengths":[4]}
            """, token);
    }

    /// <summary>构造一列一行的 INT 原始块，包含请求标识、列长度、位图及值。</summary>
    private static byte[] CreateIntBlock(byte[] request, int value)
    {
        const int headerLength = 55;
        const int blockLength = 42;
        var message = new byte[headerLength + blockLength];
        BinaryPrimitives.WriteUInt64LittleEndian(message, ulong.MaxValue);
        request.AsSpan(16, 8).CopyTo(message.AsSpan(8));
        BinaryPrimitives.WriteUInt16LittleEndian(message.AsSpan(16), 1);
        request.AsSpan(0, 8).CopyTo(message.AsSpan(26));
        request.AsSpan(8, 8).CopyTo(message.AsSpan(42));
        BinaryPrimitives.WriteInt32LittleEndian(message.AsSpan(51), blockLength);
        var block = message.AsSpan(headerLength);
        BinaryPrimitives.WriteInt32LittleEndian(block, 1);
        BinaryPrimitives.WriteInt32LittleEndian(block[4..], blockLength);
        BinaryPrimitives.WriteInt32LittleEndian(block[8..], 1);
        BinaryPrimitives.WriteInt32LittleEndian(block[12..], 1);
        block[28] = 4;
        BinaryPrimitives.WriteInt32LittleEndian(block[29..], sizeof(int));
        BinaryPrimitives.WriteInt32LittleEndian(block[33..], sizeof(int));
        BinaryPrimitives.WriteInt32LittleEndian(block[38..], value);
        return message;
    }
}
