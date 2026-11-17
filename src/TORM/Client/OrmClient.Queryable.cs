

namespace TORM;

/// <summary>
/// OrmClient - 查询操作入口
/// </summary>
public partial class OrmClient
{
    /// <summary>
    /// 查询实体
    /// </summary>
    public OrmQueryableProvider<T> Queryable<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>() where T : class
    {
        var client = GetClientForEntity<T>();
        var queryable = client.DbProvider.CreateQueryable<T>(client.Ado);
        queryable.WithSplitTableServices(client.GetSplitTableService<T>(), client.GetRowCountSplitTableService<T>());
        return queryable;
    }
}
