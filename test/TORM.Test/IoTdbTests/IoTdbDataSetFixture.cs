using Apache.IoTDB;
using Apache.IoTDB.DataStructure;

using Thrift;
using Thrift.Protocol;
using Thrift.Protocol.Entities;
using Thrift.Transport.Client;

namespace TGateway.Test.IoTdbTests;

/// <summary>使用原生 TsBlock 字节和内存 Thrift 应答驱动真实 SDK，隔离服务连接并观察客户端归还。</summary>
internal sealed class IoTdbDataSetFixture : IDisposable
{
    /// <summary>查询关闭后接收原生客户端的独占队列。</summary>
    private readonly ConcurrentClientQueue _queue = new();
    /// <summary>承载预先编码的关闭应答和实际请求，生命周期覆盖整个结果读取。</summary>
    private readonly TStreamTransport _transport;
    /// <summary>仅网络抓取场景使用的可控应答流，普通缓存场景不创建屏障。</summary>
    private readonly IoTdbFetchReplyStream? _fetchReplies;

    /// <summary>把真实 SDK 的公开构造入口连接到本例独占的协议缓冲。</summary>
    private IoTdbDataSetFixture(byte[] replies, List<string> columns, List<string> types, bool includesTimestamp, List<byte[]> blocks, bool pendingFetch)
    {
        _fetchReplies = pendingFetch ? new IoTdbFetchReplyStream(replies) : null;
        _transport = new TStreamTransport(_fetchReplies as Stream ?? new MemoryStream(replies), new MemoryStream(), new TConfiguration());
        var service = new IClientRPCService.Client(new TBinaryProtocol(_transport));
        var client = new Client(service, 1, 2, null!, null!);
        DataSet = new SessionDataSet("fixture", columns, types, [], 3, 2,
            client, blocks, !includesTimestamp, pendingFetch, "UTC", Enumerable.Range(0, columns.Count).ToList(), _queue);
    }

    /// <summary>交给生产查询入口消费并关闭的原生结果。</summary>
    internal SessionDataSet DataSet { get; }

    /// <summary>已归还到本例队列的客户端数，用于核对异常、取消及提前退出后的所有权。</summary>
    internal int ReturnedClients => _queue.ClientQueue.Count;

    /// <summary>抓取进入协议读阶段的确定性通知，仅在网络抓取夹具上等待。</summary>
    internal Task FetchStarted => _fetchReplies!.Started;

    /// <summary>由测试显式释放抓取屏障，允许结果完成后正常关闭。</summary>
    internal void CompleteFetch() => _fetchReplies!.Release();

    /// <summary>以可空整数列构造固定协议批次，供列序与资源回收场景复用。</summary>
    internal static Task<IoTdbDataSetFixture> CreateAsync(List<string> columns, bool includesTimestamp, params byte[][] blocks)
        => CreateAsync(columns, columns.Select(_ => "INT64").ToList(), includesTimestamp, blocks);

    /// <summary>编码两个 SDK 关闭层需要的成功应答，保留实际元数据类型并隔离服务连接。</summary>
    internal static Task<IoTdbDataSetFixture> CreateAsync(List<string> columns, List<string> types, bool includesTimestamp, params byte[][] blocks)
        => CreateAsync(columns, types, includesTimestamp, false, blocks);

    /// <summary>构造没有缓存块、首次读取必须经过协议抓取的原生结果。</summary>
    internal static Task<IoTdbDataSetFixture> CreateFetchingAsync()
        => CreateAsync(["a"], ["INT64"], false, true, []);

    /// <summary>按场景生成抓取和关闭应答，全部协议读写仍由真实 SDK 执行。</summary>
    private static async Task<IoTdbDataSetFixture> CreateAsync(List<string> columns, List<string> types, bool includesTimestamp, bool pendingFetch, params byte[][] blocks)
    {
        using var replies = new MemoryStream();
        using var encoding = new TStreamTransport(null!, replies, new TConfiguration());
        var protocol = new TBinaryProtocol(encoding);
        if (pendingFetch)
        {
            await protocol.WriteMessageBeginAsync(new TMessage("fetchResultsV2", TMessageType.Reply, 0), CancellationToken.None);
            await protocol.WriteStructBeginAsync(new TStruct("fetchResultsV2_result"), CancellationToken.None);
            await protocol.WriteFieldBeginAsync(new TField("success", TType.Struct, 0), CancellationToken.None);
            await new TSFetchResultsResp { Status = new TSStatus(200), HasResultSet = false, IsAlign = true }.WriteAsync(protocol, CancellationToken.None);
            await protocol.WriteFieldEndAsync(CancellationToken.None);
            await protocol.WriteFieldStopAsync(CancellationToken.None);
            await protocol.WriteStructEndAsync(CancellationToken.None);
            await protocol.WriteMessageEndAsync(CancellationToken.None);
        }
        for (var index = 0; index < 2; index++)
        {
            await protocol.WriteMessageBeginAsync(new TMessage("closeOperation", TMessageType.Reply, 0), CancellationToken.None);
            await protocol.WriteStructBeginAsync(new TStruct("closeOperation_result"), CancellationToken.None);
            await protocol.WriteFieldBeginAsync(new TField("success", TType.Struct, 0), CancellationToken.None);
            await new TSStatus(200).WriteAsync(protocol, CancellationToken.None);
            await protocol.WriteFieldEndAsync(CancellationToken.None);
            await protocol.WriteFieldStopAsync(CancellationToken.None);
            await protocol.WriteStructEndAsync(CancellationToken.None);
            await protocol.WriteMessageEndAsync(CancellationToken.None);
        }
        return new IoTdbDataSetFixture(replies.ToArray(), columns, types, includesTimestamp, blocks.ToList(), pendingFetch);
    }

    /// <summary>按协议编码带独立时间列和可空整数值列的批次，空位只占位图而不占值字节。</summary>
    internal static byte[] Int64Block(long[] timestamps, params long?[][] columns)
    {
        var buffer = new ByteBuffer(128);
        buffer.AddInt(columns.Length);
        foreach (var column in columns)
            buffer.AddByte((byte)TSDataType.INT64);
        buffer.AddInt(timestamps.Length);
        buffer.AddByte((byte)ColumnEncoding.Int64Array);
        foreach (var column in columns)
            buffer.AddByte((byte)ColumnEncoding.Int64Array);
        buffer.AddByte(0);
        foreach (var timestamp in timestamps)
            buffer.AddLong(timestamp);
        foreach (var column in columns)
        {
            buffer.AddByte(1);
            for (var start = 0; start < column.Length; start += 8)
            {
                byte nulls = 0;
                for (var offset = 0; offset < 8 && start + offset < column.Length; offset++)
                    if (!column[start + offset].HasValue)
                        nulls |= (byte)(0x80 >> offset);
                buffer.AddByte(nulls);
            }
            foreach (var value in column)
                if (value.HasValue)
                    buffer.AddLong(value.Value);
        }
        return buffer.GetBuffer();
    }

    /// <summary>固定协议样本覆盖整数边界、负零、非数值浮点数、中文、二进制、日期及普通时间字段。</summary>
    internal static byte[] MixedTypesBlock()
    {
        var buffer = new ByteBuffer(256);
        buffer.AddInt(9);
        foreach (var type in new[] { TSDataType.BOOLEAN, TSDataType.INT32, TSDataType.INT64, TSDataType.FLOAT, TSDataType.DOUBLE, TSDataType.TEXT, TSDataType.TEXT, TSDataType.DATE, TSDataType.TIMESTAMP })
            buffer.AddByte((byte)type);
        buffer.AddInt(1);
        foreach (var encoding in new[] { ColumnEncoding.Int64Array, ColumnEncoding.ByteArray, ColumnEncoding.Int32Array, ColumnEncoding.Int64Array, ColumnEncoding.Int32Array, ColumnEncoding.Int64Array, ColumnEncoding.BinaryArray, ColumnEncoding.BinaryArray, ColumnEncoding.Int32Array, ColumnEncoding.Int64Array })
            buffer.AddByte((byte)encoding);
        buffer.AddByte(0);
        buffer.AddLong(1);
        buffer.AddByte(0);
        buffer.AddByte(0x80);
        buffer.AddByte(0);
        buffer.AddInt(int.MinValue);
        buffer.AddByte(0);
        buffer.AddLong(long.MaxValue);
        buffer.AddByte(0);
        buffer.AddFloat(-0.0f);
        buffer.AddByte(0);
        buffer.AddDouble(double.NaN);
        buffer.AddByte(0);
        buffer.AddStr("稀疏🙂");
        buffer.AddByte(0);
        buffer.AddBinary([0, 255, 1]);
        buffer.AddByte(0);
        buffer.AddInt(20261202);
        buffer.AddByte(0);
        buffer.AddLong(-1);
        return buffer.GetBuffer();
    }

    /// <summary>先补偿测试失败时可能未关闭的结果，再释放本例独占的协议流。</summary>
    public void Dispose()
    {
        DataSet.Dispose();
        _transport.Dispose();
    }
}
