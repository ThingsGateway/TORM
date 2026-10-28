

using System.Data;

namespace TORM;

/// <summary>
/// OrmClient - 事务操作
/// </summary>
public partial class OrmClient
{
    /// <summary>
    /// 按指定隔离级别执行操作并自动提交或回滚；开启失败时不执行业务操作，也不降低隔离级别。
    /// </summary>
    public async Task UseTranAsync(Func<Task> action, CancellationToken cancellationToken = default, IsolationLevel isolationLevel = IsolationLevel.Unspecified)
    {
        await Ado.BeginTransactionAsync(cancellationToken, isolationLevel).ConfigureAwait(false);
        try
        {
            await action().ConfigureAwait(false);
            await Ado.CommitTransactionAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception)
        {
            try
            {
                await Ado.RollbackTransactionAsync(CancellationToken.None).ConfigureAwait(false);
            }
            catch
            {
            }
            throw;
        }
    }

    /// <summary>
    /// 按指定隔离级别执行操作并返回结果，异常或取消时以独立清理令牌回滚，不降级重试。
    /// </summary>
    public async Task<T> UseTranAsync<T>(Func<Task<T>> action, CancellationToken cancellationToken = default, IsolationLevel isolationLevel = IsolationLevel.Unspecified)
    {
        await Ado.BeginTransactionAsync(cancellationToken, isolationLevel).ConfigureAwait(false);
        try
        {
            var result = await action().ConfigureAwait(false);
            await Ado.CommitTransactionAsync(cancellationToken).ConfigureAwait(false);
            return result;
        }
        catch (Exception)
        {
            try
            {
                await Ado.RollbackTransactionAsync(CancellationToken.None).ConfigureAwait(false);
            }
            catch
            {
            }
            throw;
        }
    }
}
