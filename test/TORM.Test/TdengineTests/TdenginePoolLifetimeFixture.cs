using System.Collections.Concurrent;
using System.Reflection;
using System.Runtime.CompilerServices;

using TDengine.Driver;

using TORM.TaosData;

namespace TGateway.Test.TdengineTests;

/// <summary>只替换原生传输边界，执行正式池、租约及facade的全部所有权代码。</summary>
internal sealed class TdenginePoolLifetimeFixture : IDisposable
{
    /// <summary>本例注入的受控原生客户端。</summary>
    internal List<ControlledNativeClient> Natives { get; } = [];
    /// <summary>保留facade以在红例后独立清理，不用夹具清理作为产品成功证据。</summary>
    private readonly List<TdengineClient> _facades = [];
    /// <summary>正式池的并发额度，只读观察归还是否完整。</summary>
    private readonly SemaphoreSlim _slots;
    /// <summary>正式池的空闲集合，只在创建夹具时种入现有连接。</summary>
    private readonly ConcurrentBag<TdengineClient> _idle;
    /// <summary>被测正式连接池。</summary>
    internal TdengineClientPool Pool { get; }
    /// <summary>当前空闲额度。</summary>
    internal int FreeSlots => _slots.CurrentCount;
    /// <summary>当前仍由池保留的空闲连接。</summary>
    internal int IdleClients => _idle.Count;

    /// <summary>为每个额度种入一个facade，测试不加载原生库或访问外部数据库。</summary>
    internal TdenginePoolLifetimeFixture(int size = 1)
    {
        Pool = new TdengineClientPool(new TdengineConnectionOptions { Protocol = TdengineProtocol.WebSocket, Port = 6041 }, size);
        _slots = (SemaphoreSlim)typeof(TdengineClientPool).GetField("_slots", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(Pool)!;
        _idle = (ConcurrentBag<TdengineClient>)typeof(TdengineClientPool).GetField("_clients", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(Pool)!;
        for (var index = 0; index < size; index++)
        {
            var native = new ControlledNativeClient();
            var facade = (TdengineClient)RuntimeHelpers.GetUninitializedObject(typeof(TdengineClient));
            typeof(TdengineClient).GetField("_client", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(facade, native);
            Natives.Add(native);
            _facades.Add(facade);
            _idle.Add(facade);
        }
    }

    /// <summary>断言结束后兜底清理故障路径，任何清理异常都不遮盖断言。</summary>
    public void Dispose()
    {
        try { Pool.Dispose(); } catch { }
        foreach (var facade in _facades)
            try { facade.Dispose(); } catch { }
    }

    /// <summary>只控制健康检查和关闭边界，其余原生调用一律拒绝。</summary>
    internal sealed class ControlledNativeClient : ITDengineClient
    {
        /// <summary>健康检查可以进入确定性屏障或抛出真实边界异常。</summary>
        internal Func<bool> Health { get; set; } = () => true;
        /// <summary>可选关闭故障。</summary>
        internal Action? Close { get; set; }
        /// <summary>实际调用关闭的累计次数。</summary>
        private int _disposeCalls;
        /// <summary>线程安全读取原生关闭次数。</summary>
        internal int DisposeCalls => Volatile.Read(ref _disposeCalls);
        /// <summary>执行本例指定的健康检查。</summary>
        public bool ConnectionAvailable() => Health();
        /// <summary>记录真实facade发起的原生关闭，再执行可选故障。</summary>
        public void Dispose() { Interlocked.Increment(ref _disposeCalls); Close?.Invoke(); }
        /// <summary>所有查询均应停留在已安排的生命周期路径。</summary>
        public IRows Query(string query) => throw new NotSupportedException("Unexpected native query");
        /// <summary>带请求号查询也不允许访问外部服务。</summary>
        public IRows Query(string query, long requestId) => throw new NotSupportedException("Unexpected native query");
        /// <summary>生命周期测试不执行写入。</summary>
        public long Exec(string query) => throw new NotSupportedException("Unexpected native execution");
        /// <summary>带请求号写入同样被拒绝。</summary>
        public long Exec(string query, long requestId) => throw new NotSupportedException("Unexpected native execution");
        /// <summary>生命周期测试不执行无模式写入。</summary>
        public void SchemalessInsert(string[] lines, TDengineSchemalessProtocol protocol, TDengineSchemalessPrecision precision, int ttl, long requestId) => throw new NotSupportedException("Unexpected native insert");
    }
}
