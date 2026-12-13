namespace TORM.IoTDB;

/// <summary>拒绝释放开始后的新操作，并等待已借用原生连接的操作完整退出，不串行化操作本身。</summary>
internal sealed class IoTdbOperationLifetime
{
    /// <summary>仅保护准入及计数，不覆盖任何网络等待。</summary>
    private readonly object _gate = new();
    /// <summary>已经取得客户端使用权且尚未归还的操作数。</summary>
    private int _active;
    /// <summary>释放开始后永久停止准入。</summary>
    private bool _stopping;
    /// <summary>只在有在途操作的释放路径创建等待通知。</summary>
    private TaskCompletionSource? _drained;

    /// <summary>取得当前操作的资源使用权，结构体凭据不产生独立堆分配。</summary>
    internal Lease Enter(object owner)
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_stopping, owner);
            _active++;
            return new Lease(this);
        }
    }

    /// <summary>停止准入并返回全部在途操作退出的通知。</summary>
    internal Task StopAsync()
    {
        lock (_gate)
        {
            _stopping = true;
            return _active == 0 ? Task.CompletedTask : (_drained ??= new(TaskCreationOptions.RunContinuationsAsynchronously)).Task;
        }
    }

    /// <summary>操作完成、取消或异常时均归还使用权，最后一个操作唤醒释放流程。</summary>
    private void Exit()
    {
        lock (_gate)
        {
            if (--_active == 0 && _stopping)
                _drained?.TrySetResult();
        }
    }

    /// <summary>仅由客户端方法的using持有，不把原生连接或结果集转交给调用者。</summary>
    internal readonly struct Lease(IoTdbOperationLifetime owner) : IDisposable
    {
        /// <summary>释放当前操作对原生池的使用权。</summary>
        public void Dispose() => owner.Exit();
    }
}
