using System.Diagnostics;

namespace TORM;

/// <summary>为三个 SQLite 实体写入器统一异常后的事务收尾，回滚失败独立报告，不能替换调用者正在处理的原始异常。</summary>
internal static class SqliteWriteTransaction
{
    /// <summary>失败批次使用未取消的令牌回滚；ADO 负责清理事务字段及通知参与者，清理异常以未知结果报告。</summary>
    internal static async Task RollbackAfterFailureAsync(AdoProvider ado)
    {
        try
        {
            await ado.RollbackTransactionAsync(CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            var failure = new TransactionCompletionFailure(new(false, false), true, typeof(SqliteWriteTransaction).FullName!, exception);
            try
            {
                if (ado.Aop.OnTransactionCompletionError is { } report) report(failure);
                else Trace.TraceError("SQLite write rollback failed; the original operation error is preserved. Exception={0}", exception);
            }
            catch (Exception diagnosticException) { Debug.WriteLine(diagnosticException); }
        }
    }
}
