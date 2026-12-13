using Apache.IoTDB;
using Apache.IoTDB.DataStructure;

namespace TORM.IoTDB;

/// <summary>统一两个模型的原生池设置与会话回收，补偿SDK仅关闭空闲队列及部分打开清理的边界。</summary>
internal sealed class IoTdbSessionPool : SessionPool
{
    /// <summary>保留构造时的抓取批量，与原生池配置保持同一快照。</summary>
    private readonly int _queryFetchSize;
    /// <summary>保留构造时的时区，避免调用者后改选项改变查询解释。</summary>
    private readonly string _queryZoneId;

    /// <summary>使用与SDK Builder相同的主机构造参数，保留所有连接选项。</summary>
    private IoTdbSessionPool(IoTdbConnectionOptions options)
        : base(options.DataSource, options.Port, options.Username, options.Password, options.FetchSize, options.ZoneId,
            options.PoolSize, options.Compression, options.ConnectionTimeoutInMs, options.UseSsl,
            string.IsNullOrWhiteSpace(options.CertificatePath) ? null : options.CertificatePath,
            options.Model == IoTdbModel.Table ? "table" : "tree", "", options.PoolWaitTimeoutInMs)
    {
        _queryFetchSize = options.FetchSize;
        _queryZoneId = options.ZoneId;
    }

    /// <summary>节点列表沿用SDK Builder的独立构造分支及相同节点顺序。</summary>
    private IoTdbSessionPool(IoTdbConnectionOptions options, List<string> nodes)
        : base(nodes, options.Username, options.Password, options.FetchSize, options.ZoneId,
            options.PoolSize, options.Compression, options.ConnectionTimeoutInMs, options.UseSsl,
            string.IsNullOrWhiteSpace(options.CertificatePath) ? null : options.CertificatePath,
            options.Model == IoTdbModel.Table ? "table" : "tree", "", options.PoolWaitTimeoutInMs)
    {
        _queryFetchSize = options.FetchSize;
        _queryZoneId = options.ZoneId;
    }

    /// <summary>保持原有连接、超时、节点及协议设置；表模型直接使用其SDK包装器内部相同的SessionPool。</summary>
    internal static IoTdbSessionPool Create(IoTdbConnectionOptions options)
    {
        return options.NodeUrls.Count == 0 ? new(options) : new(options, options.NodeUrls.ToList());
    }

    /// <summary>让SDK操作回调持有借出连接至结果关闭，游标内部归还失败也不会遗失连接。</summary>
    internal Task<IoTdbQueryLease> QueryAsync(string sql) => IoTdbQueryLease.OpenAsync(this, sql, _queryFetchSize, _queryZoneId);

    /// <summary>通过SDK受保护的既有表模型入口写入，不复制其编码或重试实现。</summary>
    internal Task<int> InsertTableAsync(Tablet tablet) => InsertRelationalTabletAsync(tablet);

    /// <summary>打开失败时也清理已经成功建立的会话，避免下次Open覆盖部分连接队列。</summary>
    internal static async Task OpenAsync(SessionPool pool, CancellationToken cancellationToken)
    {
        try
        {
            await pool.Open(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception error)
        {
            try
            {
                await CloseAsync(pool, disposePool: false).ConfigureAwait(false);
            }
            catch (Exception cleanupError)
            {
                throw new AggregateException("Opening the IoTDB pool failed and cleanup also failed.", error, cleanupError);
            }
            throw;
        }
    }

    /// <summary>在操作已排空且打开门闩独占时逐个收回会话；一个关闭失败不阻断其他传输释放。</summary>
    internal static async Task CloseAsync(SessionPool pool, bool disposePool)
    {
        var hadQueue = pool.IsOpen() || pool.AvailableClients > 0;
        List<Exception>? errors = null;
        while (pool.AvailableClients > 0)
        {
            var error = await pool.ExecuteClientOperationAsync<Exception?>(async client =>
            {
                Exception? failure = null;
                try
                {
                    await client.ServiceClient.closeSessionAsync(new TSCloseSessionReq(client.SessionId)).ConfigureAwait(false);
                }
                catch (Exception closeError)
                {
                    failure = closeError;
                }
                finally
                {
                    try { client.Transport?.Close(); }
                    catch (Exception transportError) { failure = failure is null ? transportError : new AggregateException(failure, transportError); }
                }
                // 把关闭错误作为结果交回，避免SDK重新连接或把已关闭客户端放回队列。
                return failure;
            }, "Error closing an owned IoTDB session", retryOnFailure: false, putClientBack: false).ConfigureAwait(false);
            if (error is not null) (errors ??= []).Add(error);
        }
        try
        {
            // 此时队列已经排空，Close仅完成SDK关闭状态转换；部分打开的会话也已逐个处理。
            await pool.Close().ConfigureAwait(false);
        }
        catch (Exception error)
        {
            (errors ??= []).Add(error);
        }
        finally
        {
            // SDK在从未打开时Dispose会访问空队列，只有存在原生队列时才做最终托管清理。
            if (disposePool && hadQueue)
            {
                try { pool.Dispose(); }
                catch (Exception error) { (errors ??= []).Add(error); }
            }
        }
        if (errors is not null) throw new AggregateException("Failed to close one or more IoTDB sessions.", errors);
    }

}
