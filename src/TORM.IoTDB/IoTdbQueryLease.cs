using Apache.IoTDB;
using Apache.IoTDB.DataStructure;

namespace TORM.IoTDB;

/// <summary>用SDK公开操作回调保留查询连接，归还不再依赖SessionDataSet内部关闭路径。</summary>
internal readonly struct IoTdbQueryLease(SessionDataSet dataSet, TaskCompletionSource release, Task completion) : IAsyncDisposable
{
    /// <summary>复用SDK状态校验，不另写状态码或重定向规则。</summary>
    private static readonly Utils StatusVerifier = new();

    /// <summary>既有结果读取器仍直接消费SDK数据集。</summary>
    internal SessionDataSet DataSet { get; } = dataSet;

    /// <summary>查询头成功后移交读取权，SDK回调等待结果关闭后才把连接放回原池。</summary>
    /// <remarks>保留SDK获取连接及查询头重试；移交后只等待释放，不重放已经消费的查询。</remarks>
    internal static async Task<IoTdbQueryLease> OpenAsync(SessionPool pool, string sql, int fetchSize, string zoneId)
    {
        var ready = new TaskCompletionSource<SessionDataSet>(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var completion = OwnConnectionAsync();
        try
        {
            return new(await ready.Task.ConfigureAwait(false), release, completion);
        }
        catch
        {
            await completion.ConfigureAwait(false);
            throw;
        }

        async Task OwnConnectionAsync()
        {
            try
            {
                await pool.ExecuteClientOperationAsync(async client =>
                {
                    var request = new TSExecuteStatementReq(client.SessionId, sql, client.StatementId)
                    {
                        FetchSize = fetchSize,
                        Timeout = 60_000
                    };
                    var response = await client.ServiceClient.executeQueryStatementV2Async(request).ConfigureAwait(false);
                    if (StatusVerifier.VerifySuccess(response.Status) == -1)
                        throw new InvalidOperationException($"execute query failed, sql: {sql}, message: {response.Status.Message}");

                    // 独立归还队列仅接住SDK数据集的内部归还；原池始终由本回调的finally负责归还。
                    var result = new SessionDataSet(sql, response.Columns, response.DataTypeList, response.ColumnNameIndexMap,
                        response.QueryId, client.StatementId, client, response.QueryResult, response.IgnoreTimeStamp,
                        response.MoreData, zoneId, response.ColumnIndex2TsBlockColumnIndexList, new ConcurrentClientQueue())
                    {
                        FetchSize = fetchSize
                    };
                    ready.SetResult(result);
                    await release.Task.ConfigureAwait(false);
                    return 0;
                }, "Error occurs when executing query statement").ConfigureAwait(false);
            }
            catch (Exception error)
            {
                // 查询头失败必须唤醒等待者；移交后的池归还错误则由释放方观察。
                if (!ready.TrySetException(error)) throw;
            }
        }
    }

    /// <summary>即使SDK关闭游标失败，也先完成原池归还再结束外层操作Lease。</summary>
    public async ValueTask DisposeAsync()
    {
        try
        {
            await DataSet.Close().ConfigureAwait(false);
        }
        finally
        {
            release.TrySetResult();
            await completion.ConfigureAwait(false);
        }
    }
}
