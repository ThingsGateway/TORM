//------------------------------------------------------------------------------
//  此代码版权声明为全文件覆盖，如有原作者特别声明，会在下方手动补充
//  此代码版权（除特别声明外的代码）归作者本人Diego所有
//  源代码使用协议遵循本仓库的开源协议及附加协议
//  Gitee源代码仓库：https://gitee.com/diego2098/ThingsGateway
//  Github源代码仓库：https://github.com/kimdiego2098/ThingsGateway
//  使用文档：https://runtime.thingsgateway.cn/
//  QQ群：605534569
//------------------------------------------------------------------------------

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
