//------------------------------------------------------------------------------
//  此代码版权声明为全文件覆盖，如有原作者特别声明，会在下方手动补充
//  此代码版权（除特别声明外的代码）归作者本人Diego所有
//  源代码使用协议遵循本仓库的开源协议及附加协议
//  Gitee源代码仓库：https://gitee.com/diego2098/ThingsGateway
//  Github源代码仓库：https://github.com/kimdiego2098/ThingsGateway
//  使用文档：https://thingsgateway.cn/
//  QQ群：605534569
//------------------------------------------------------------------------------

namespace TORM;

/// <summary>
/// OrmClient - 删除操作入口
/// </summary>
public sealed partial class OrmClient
{
    /// <summary>
    /// 删除单个实体
    /// </summary>
    public IDeleteable<T> Deleteable<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(T entity) where T : class
    {
        var client = GetClientForEntity<T>();
        var deleteable = client.DbProvider.CreateDeleteable<T>(client.Ado, [entity]);
        if (deleteable is DeleteableProvider<T> provider)
        {
            provider.WithSplitTableServices(client.GetSplitTableService<T>(), client.GetRowCountSplitTableService<T>());
        }
        return deleteable;
    }

    /// <summary>
    /// 删除多个实体
    /// </summary>
    public IDeleteable<T> DeleteableRange<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(IEnumerable<T> entities) where T : class
    {
        var client = GetClientForEntity<T>();
        var deleteable = client.DbProvider.CreateDeleteable<T>(client.Ado, entities);
        if (deleteable is DeleteableProvider<T> provider)
        {
            provider.WithSplitTableServices(client.GetSplitTableService<T>(), client.GetRowCountSplitTableService<T>());
        }
        return deleteable;
    }

    /// <summary>
    /// 按条件删除（不传实体）
    /// </summary>
    public IDeleteable<T> Deleteable<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>() where T : class
    {
        var client = GetClientForEntity<T>();
        var deleteable = client.DbProvider.CreateDeleteable<T>(client.Ado);
        if (deleteable is DeleteableProvider<T> provider)
        {
            provider.WithSplitTableServices(client.GetSplitTableService<T>(), client.GetRowCountSplitTableService<T>());
        }
        return deleteable;
    }
}
