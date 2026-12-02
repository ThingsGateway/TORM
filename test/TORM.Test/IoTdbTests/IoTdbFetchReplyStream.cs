namespace TGateway.Test.IoTdbTests;

/// <summary>在首个原生抓取应答处设置确定性屏障，验证取消期间不能并发关闭或归还连接。</summary>
internal sealed class IoTdbFetchReplyStream(byte[] replies) : Stream
{
    /// <summary>屏障释放后交给真实 Thrift 解码器读取的固定应答。</summary>
    private readonly MemoryStream _inner = new(replies);
    /// <summary>通知测试抓取已经进入协议读取，排除取消发生在调用前的情况。</summary>
    private readonly TaskCompletionSource _started = new(TaskCreationOptions.RunContinuationsAsynchronously);
    /// <summary>测试显式完成抓取之前保持原生读操作在途。</summary>
    private readonly TaskCompletionSource _release = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>首次协议读取已到达屏障的通知。</summary>
    internal Task Started => _started.Task;
    /// <summary>完成本次抓取应答，让 SDK 随后正常处理关闭请求。</summary>
    internal void Release() => _release.TrySetResult();

    /// <summary>支持异步读取协议应答。</summary>
    public override bool CanRead => true;
    /// <summary>协议屏障不支持位置跳转。</summary>
    public override bool CanSeek => false;
    /// <summary>应答流只读，请求由独立输出流承载。</summary>
    public override bool CanWrite => false;
    /// <summary>协议应答字节长度。</summary>
    public override long Length => _inner.Length;
    /// <summary>当前位置仅供观察，不允许越过抓取屏障。</summary>
    public override long Position { get => _inner.Position; set => throw new NotSupportedException(); }

    /// <summary>真实 SDK 开始读取后等待测试释放，随后保持正常字节流读取语义。</summary>
    public override async Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
    {
        _started.TrySetResult();
        await _release.Task.WaitAsync(cancellationToken);
        return await _inner.ReadAsync(buffer.AsMemory(offset, count), cancellationToken);
    }

    /// <summary>同步读取不参与异步抓取验证，拒绝隐式绕过屏障。</summary>
    public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    /// <summary>只读内存应答没有需要刷新的数据。</summary>
    public override void Flush() { }
    /// <summary>协议应答不支持随机访问。</summary>
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
    /// <summary>协议应答长度由固定字节定义，不允许修改。</summary>
    public override void SetLength(long value) => throw new NotSupportedException();
    /// <summary>客户端请求由独立输出流接收，应答流禁止写入。</summary>
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    /// <summary>释放本例独占的应答内存，不影响任何真实服务或其他用例。</summary>
    protected override void Dispose(bool disposing)
    {
        if (disposing) _inner.Dispose();
        base.Dispose(disposing);
    }
}
