using System.Net;
using System.Net.Sockets;
using System.Text;

namespace TGateway.Test.QuestDbTests;

/// <summary>隔离随机端口并记录实际 SQL，显式启用真实端点时只转发 SELECT 查询。</summary>
internal sealed class QuestDbQueryFixture : IAsyncDisposable
{
    /// <summary>本测试拥有的回环监听器。</summary>
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    /// <summary>取消监听与在途请求，释放时等待任务结束。</summary>
    private readonly CancellationTokenSource _shutdown = new(TimeSpan.FromSeconds(20));
    /// <summary>独占的请求处理任务。</summary>
    private readonly Task _completion;
    /// <summary>按调用次序排定的真实格式响应。</summary>
    private readonly Queue<string> _responses;
    /// <summary>可选真实库转发，仍经过生产 HTTP 客户端。</summary>
    private readonly HttpClient _client = new();
    /// <summary>只在本轮显式提供的真实服务上运行。</summary>
    private readonly string? _endpoint;

    /// <summary>启动回环服务；特殊类型及错误响应可选择固定模拟。</summary>
    public QuestDbQueryFixture(bool allowReal, params string[] responses)
    {
        _responses = new(responses);
        _endpoint = allowReal ? Environment.GetEnvironmentVariable("TORM_TEST_QUESTDB_URL") : null;
        _listener.Start();
        _completion = RunAsync();
    }

    /// <summary>生产客户端使用的本次独占地址。</summary>
    public string ConnectionString => $"Host=127.0.0.1;Port={((IPEndPoint)_listener.LocalEndpoint).Port};ReadTimeout=15";
    /// <summary>服务端收到的解码 SQL，避免从日志匹配行为。</summary>
    public List<string> Queries { get; } = [];

    /// <summary>处理期内每次消费一个响应；意外额外请求立即显现为失败。</summary>
    private async Task RunAsync()
    {
        try
        {
            while (!_shutdown.IsCancellationRequested)
            {
                using var connection = await _listener.AcceptTcpClientAsync(_shutdown.Token);
                await using var stream = connection.GetStream();
                using var reader = new StreamReader(stream, Encoding.ASCII, leaveOpen: true);
                var request = await reader.ReadLineAsync(_shutdown.Token) ?? throw new InvalidDataException("Missing request.");
                while (!string.IsNullOrEmpty(await reader.ReadLineAsync(_shutdown.Token))) { }
                var path = request.Split(' ')[1];
                var query = System.Web.HttpUtility.ParseQueryString(new Uri("http://localhost" + path).Query)["query"]
                    ?? throw new InvalidDataException("Missing query.");
                if (!query.StartsWith("SELECT", StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Only SELECT is allowed.");
                Queries.Add(query);
                var body = Encoding.UTF8.GetBytes(_responses.Dequeue());
                var status = 200;
                if (!string.IsNullOrEmpty(_endpoint))
                {
                    using var response = await _client.GetAsync(_endpoint.TrimEnd('/') + path, _shutdown.Token);
                    status = (int)response.StatusCode;
                    body = await response.Content.ReadAsByteArrayAsync(_shutdown.Token);
                }
                var header = Encoding.ASCII.GetBytes($"HTTP/1.1 {status} Result\r\nContent-Type: application/json\r\nContent-Length: {body.Length}\r\nConnection: close\r\n\r\n");
                await stream.WriteAsync(header, _shutdown.Token);
                await stream.WriteAsync(body, _shutdown.Token);
            }
        }
        catch (Exception exception) when (_shutdown.IsCancellationRequested && exception is OperationCanceledException or SocketException) { }
    }

    /// <summary>等待所属请求终止后再释放网络及取消资源。</summary>
    public async ValueTask DisposeAsync()
    {
        await _shutdown.CancelAsync();
        _listener.Stop();
        try { await _completion; }
        finally { _client.Dispose(); _shutdown.Dispose(); }
    }
}
