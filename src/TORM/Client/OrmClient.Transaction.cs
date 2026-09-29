

namespace TORM;

/// <summary>
/// OrmClient - 事务操作
/// </summary>
public partial class OrmClient
{
    /// <summary>
    /// 使用事务执行操作，自动提交或回滚
    /// </summary>
    public async Task UseTranAsync(Func<Task> action, CancellationToken cancellationToken = default)
    {
        await Ado.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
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
    /// 使用事务执行操作并返回结果，自动提交或回滚
    /// </summary>
    public async Task<T> UseTranAsync<T>(Func<Task<T>> action, CancellationToken cancellationToken = default)
    {
        await Ado.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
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
