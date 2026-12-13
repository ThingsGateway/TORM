using Apache.IoTDB;

using System.Reflection;

using Thrift;
using Thrift.Protocol;
using Thrift.Protocol.Entities;
using Thrift.Transport;
using Thrift.Transport.Client;

using TORM.IoTDB;

namespace TGateway.Test.IoTdbTests;

/// <summary>用真实原生池、Client和Thrift应答固定借出连接交错，不访问数据库服务。</summary>
internal sealed class IoTdbNativePoolFixture : IDisposable
{
    /// <summary>每个原生连接独占的协议应答与关闭观察点。</summary>
    private readonly List<BarrierReplies> _replies = [];
    /// <summary>实际SDK关闭时应负责回收的传输。</summary>
    private readonly List<TFramedTransport> _transports = [];
    /// <summary>实际RPC请求缓冲，用于区分关闭会话与仅清空客户端队列。</summary>
    private readonly List<MemoryStream> _requests = [];

    /// <summary>保存测试独占的正式客户端。</summary>
    private IoTdbNativePoolFixture(object client) => Client = client;

    /// <summary>被测正式客户端。</summary>
    internal object Client { get; }
    /// <summary>第一个连接进入查询抓取或写入应答读取时的确定性通知。</summary>
    internal Task Started => _replies[0].Started;
    /// <summary>所有连接均已进入各自应答屏障，用于验证池内操作仍可并发。</summary>
    internal Task AllStarted => Task.WhenAll(_replies.Select(reply => reply.Started));
    /// <summary>原生连接是否全部实际关闭。</summary>
    internal bool AllTransportsClosed => _replies.All(reply => reply.Closed);
    /// <summary>真实协议请求中已发出的关闭会话数量。</summary>
    internal int CloseRequests => _requests.Sum(stream => System.Text.Encoding.UTF8.GetString(stream.ToArray()).Split("closeSession", StringSplitOptions.None).Length - 1);

    /// <summary>读取正式SDK池的可用容量，区分查询错误与连接永久脱离队列。</summary>
    internal int AvailableClients => NativePool.AvailableClients;
    /// <summary>只在夹具中取得正式SDK池，用于占满容量的确定性测试。</summary>
    internal SessionPool NativePool => (SessionPool)Client.GetType().GetField("_pool", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(Client)!;
    /// <summary>累计查询头数量，用于证明关闭失败后没有重放已经开始消费的查询。</summary>
    internal int QueryRequests => _requests.Sum(stream => System.Text.Encoding.UTF8.GetString(stream.ToArray()).Split("executeQueryStatementV2", StringSplitOptions.None).Length - 1);
    /// <summary>记录真实SDK发出的关闭游标请求，防止未命中预期失败序列。</summary>
    internal int CursorCloseRequests => _requests.Sum(stream => System.Text.Encoding.UTF8.GetString(stream.ToArray()).Split("closeOperation", StringSplitOptions.None).Length - 1);

    /// <summary>构造打开后或部分打开后的真实池状态；后续所有查询和关闭均执行SDK代码。</summary>
    internal static async Task<IoTdbNativePoolFixture> CreateAsync(IoTdbModel model, string operation = "idle", bool opened = true, bool failFirstClose = false, int connections = 1, int cursorCloseFailures = 0, int? poolWaitTimeoutInMs = null)
    {
        var options = new IoTdbConnectionOptions
        {
            Model = model,
            RootPath = model == IoTdbModel.Tree ? "root.ownership" : null,
            Database = model == IoTdbModel.Table ? "ownership" : null,
            PoolSize = connections,
            PoolWaitTimeoutInMs = poolWaitTimeoutInMs ?? new IoTdbConnectionOptions().PoolWaitTimeoutInMs
        };
        object owner = model == IoTdbModel.Tree ? new IoTdbTreeClient(options) : new IoTdbTableClient(options);
        var fixture = new IoTdbNativePoolFixture(owner);
        var native = owner.GetType().GetField("_pool", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(owner)!;
        var pool = native as SessionPool ?? (SessionPool)native.GetType().GetField("sessionPool", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(native)!;
        var queue = new ConcurrentClientQueue { TimeoutInMs = options.PoolWaitTimeoutInMs };
        // 镜像SDK Open建立队列时的诊断回调及毫秒预算，避免夹具错误退回默认超时。
        typeof(ConcurrentClientQueue).GetProperty("DiagnosticReporter", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(queue, pool);
        for (var index = 0; index < connections; index++)
        {
            using var encoded = new MemoryStream();
            using var encoding = new TStreamTransport(null!, encoded, new TConfiguration());
            var protocol = new TBinaryProtocol(encoding);
            long boundary = -1;
            if (operation == "query")
            {
                await ReplyAsync(protocol, "executeQueryStatementV2", async p => await new TSExecuteStatementResp
                {
                    Status = new TSStatus(200),
                    Columns = ["value"],
                    DataTypeList = ["INT64"],
                    QueryId = 3,
                    ColumnNameIndexMap = new Dictionary<string, int> { ["value"] = 0 },
                    ColumnIndex2TsBlockColumnIndexList = [0],
                    IgnoreTimeStamp = true,
                    MoreData = true,
                    QueryResult = []
                }.WriteAsync(p, CancellationToken.None));
                boundary = encoded.Length;
                await ReplyAsync(protocol, "fetchResultsV2", async p => await new TSFetchResultsResp
                { Status = new TSStatus(200), HasResultSet = false, IsAlign = true }.WriteAsync(p, CancellationToken.None));
                for (var close = 0; close < (cursorCloseFailures == 0 ? 2 : Math.Max(cursorCloseFailures, 3)); close++)
                {
                    if (close < cursorCloseFailures)
                    {
                        await protocol.WriteMessageBeginAsync(new TMessage("closeOperation", TMessageType.Exception, 0), CancellationToken.None);
                        await new TApplicationException(TApplicationException.ExceptionType.InternalError, "fixture cursor close failure " + close).WriteAsync(protocol, CancellationToken.None);
                        await protocol.WriteMessageEndAsync(CancellationToken.None);
                    }
                    else
                        await ReplyAsync(protocol, "closeOperation", async p => await new TSStatus(200).WriteAsync(p, CancellationToken.None));
                }
            }
            else if (operation == "write")
            {
                boundary = 0;
                await ReplyAsync(protocol, "executeUpdateStatement", async p => await new TSExecuteStatementResp
                { Status = new TSStatus(200) }.WriteAsync(p, CancellationToken.None));
            }
            else if (operation == "tablet")
            {
                boundary = 0;
                await ReplyAsync(protocol, "insertTablet", async p => await new TSStatus(200).WriteAsync(p, CancellationToken.None));
            }
            if (failFirstClose && index == 0)
            {
                await protocol.WriteMessageBeginAsync(new TMessage("closeSession", TMessageType.Exception, 0), CancellationToken.None);
                await new TApplicationException(TApplicationException.ExceptionType.InternalError, "fixture close failure").WriteAsync(protocol, CancellationToken.None);
                await protocol.WriteMessageEndAsync(CancellationToken.None);
            }
            else
                await ReplyAsync(protocol, "closeSession", async p => await new TSStatus(200).WriteAsync(p, CancellationToken.None));
            var replies = new BarrierReplies(encoded.ToArray(), boundary);
            var requests = new MemoryStream();
            var transport = new TStreamTransport(replies, requests, new TConfiguration());
            var framed = new TFramedTransport(transport);
            queue.Add(new Client(new IClientRPCService.Client(new TBinaryProtocol(transport)), index + 1, 2, framed, new TEndPoint("127.0.0.1", 6667)));
            fixture._replies.Add(replies);
            fixture._transports.Add(framed);
            fixture._requests.Add(requests);
        }
        typeof(SessionPool).GetField("_clients", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(pool, queue);
        typeof(SessionPool).GetField("_isClose", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(pool, !opened);
        owner.GetType().GetField("_opened", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(owner, opened ? 1 : 0);
        return fixture;
    }

    /// <summary>编码真实SDK生成类型的成功返回，不替换RPC客户端实现。</summary>
    private static async Task ReplyAsync(TProtocol protocol, string method, Func<TProtocol, Task> write)
    {
        await protocol.WriteMessageBeginAsync(new TMessage(method, TMessageType.Reply, 0), CancellationToken.None);
        await protocol.WriteStructBeginAsync(new TStruct(method + "_result"), CancellationToken.None);
        await protocol.WriteFieldBeginAsync(new TField("success", TType.Struct, 0), CancellationToken.None);
        await write(protocol);
        await protocol.WriteFieldEndAsync(CancellationToken.None);
        await protocol.WriteFieldStopAsync(CancellationToken.None);
        await protocol.WriteStructEndAsync(CancellationToken.None);
        await protocol.WriteMessageEndAsync(CancellationToken.None);
    }

    /// <summary>显式完成所有本例应答屏障。</summary>
    internal void Complete() { foreach (var reply in _replies) reply.Complete(); }

    /// <summary>测试退出时独立回收传输，红例也不遗留任何服务或套接字。</summary>
    public void Dispose()
    {
        Complete();
        foreach (var transport in _transports) transport.Dispose();
    }

    /// <summary>只在指定应答边界暂停，真实Thrift解码继续读取原始字节。</summary>
    private sealed class BarrierReplies(byte[] bytes, long boundary) : Stream
    {
        /// <summary>原始协议应答。</summary>
        private readonly MemoryStream _inner = new(bytes);
        /// <summary>开始读取在途应答的通知。</summary>
        private readonly TaskCompletionSource _started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        /// <summary>只由本例显式放行的协议屏障。</summary>
        private readonly TaskCompletionSource _release = new(TaskCreationOptions.RunContinuationsAsynchronously);
        /// <summary>传输已经关闭的原子观察状态。</summary>
        private int _closed;
        /// <summary>当前应答进入屏障的通知。</summary>
        internal Task Started => _started.Task;
        /// <summary>底层流是否实际收到关闭。</summary>
        internal bool Closed => Volatile.Read(ref _closed) != 0;
        /// <summary>放行本例在途读取。</summary>
        internal void Complete() => _release.TrySetResult();
        /// <summary>协议应答允许读取。</summary>
        public override bool CanRead => !Closed;
        /// <summary>协议应答不允许定位。</summary>
        public override bool CanSeek => false;
        /// <summary>协议应答只读。</summary>
        public override bool CanWrite => false;
        /// <summary>原始应答总长度。</summary>
        public override long Length => _inner.Length;
        /// <summary>当前位置只供观察。</summary>
        public override long Position { get => _inner.Position; set => throw new NotSupportedException(); }
        /// <summary>读取不能越过尚未放行的应答边界。</summary>
        public override async Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        {
            if (boundary >= 0 && _inner.Position >= boundary)
            {
                _started.TrySetResult();
                await _release.Task.WaitAsync(cancellationToken);
            }
            else if (boundary >= 0)
                count = (int)Math.Min(count, boundary - _inner.Position);
            return await _inner.ReadAsync(buffer.AsMemory(offset, count), cancellationToken);
        }
        /// <summary>同步协议读取不参与异步回归。</summary>
        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        /// <summary>应答流没有待刷新内容。</summary>
        public override void Flush() { }
        /// <summary>应答流不支持跳转。</summary>
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        /// <summary>应答字节长度固定。</summary>
        public override void SetLength(long value) => throw new NotSupportedException();
        /// <summary>请求使用另一个输出流。</summary>
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        /// <summary>记录真实关闭并释放本例协议字节。</summary>
        protected override void Dispose(bool disposing)
        {
            Interlocked.Exchange(ref _closed, 1);
            if (disposing) _inner.Dispose();
            base.Dispose(disposing);
        }
    }
}
