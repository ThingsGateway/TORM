

namespace TORM;

/// <summary>
/// OrmClient - 删除操作入口
/// </summary>
public partial class OrmClient
{
    /// <summary>
    /// 删除单个实体
    /// </summary>
    public IDeletable<T> Deletable<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(T entity) where T : class
    {
        var client = GetClientForEntity<T>();
        var deletable = client.DbProvider.CreateDeletable<T>(client.Ado, [entity]);
        if (deletable is DeletableProvider<T> provider)
        {
            provider.WithSplitTableServices(client.GetSplitTableService<T>(), client.GetRowCountSplitTableService<T>());
        }
        return deletable;
    }

    /// <summary>
    /// 删除多个实体
    /// </summary>
    public IDeletable<T> DeletableRange<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(IEnumerable<T> entities) where T : class
    {
        var client = GetClientForEntity<T>();
        var deletable = client.DbProvider.CreateDeletable<T>(client.Ado, entities);
        if (deletable is DeletableProvider<T> provider)
        {
            provider.WithSplitTableServices(client.GetSplitTableService<T>(), client.GetRowCountSplitTableService<T>());
        }
        return deletable;
    }

    /// <summary>
    /// 按条件删除（不传实体）
    /// </summary>
    public IDeletable<T> Deletable<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>() where T : class
    {
        var client = GetClientForEntity<T>();
        var deletable = client.DbProvider.CreateDeletable<T>(client.Ado);
        if (deletable is DeletableProvider<T> provider)
        {
            provider.WithSplitTableServices(client.GetSplitTableService<T>(), client.GetRowCountSplitTableService<T>());
        }
        return deletable;
    }
}
