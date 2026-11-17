

namespace TORM;

/// <summary>
/// OrmClient - 更新操作入口
/// </summary>
public partial class OrmClient
{
    /// <summary>
    /// 更新单个实体
    /// </summary>
    public UpdatableProvider<T> Updatable<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(T entity) where T : class
    {
        var client = GetClientForEntity<T>();
        var updatable = client.DbProvider.CreateUpdatable<T>(client.Ado, [entity]);
        updatable.WithSplitTableServices(client.GetSplitTableService<T>(), client.GetRowCountSplitTableService<T>());
        return updatable;
    }
    /// <summary>
    /// 更新单个实体
    /// </summary>
    public UpdatableProvider<T> Updatable<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>() where T : class
    {
        var client = GetClientForEntity<T>();
        var updatable = client.DbProvider.CreateUpdatable<T>(client.Ado, null);
        updatable.WithSplitTableServices(client.GetSplitTableService<T>(), client.GetRowCountSplitTableService<T>());
        return updatable;
    }
    /// <summary>
    /// 更新多个实体
    /// </summary>
    public UpdatableProvider<T> UpdatableRange<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(IEnumerable<T> entities) where T : class
    {
        var client = GetClientForEntity<T>();
        var updatable = client.DbProvider.CreateUpdatable<T>(client.Ado, entities);
        updatable.WithSplitTableServices(client.GetSplitTableService<T>(), client.GetRowCountSplitTableService<T>());
        return updatable;
    }
}
