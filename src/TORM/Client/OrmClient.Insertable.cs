

namespace TORM;

/// <summary>
/// OrmClient - 插入操作入口
/// </summary>
public partial class OrmClient
{
    /// <summary>
    /// 插入多个实体
    /// </summary>
    public InsertableProvider<T> InsertableRange<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(IEnumerable<T> entities) where T : class
    {
        var client = GetClientForEntity<T>();
        var insertable = client.DbProvider.CreateInsertable<T>(client.Ado, entities);
        insertable.WithSplitTableServices(client.GetSplitTableService<T>(), client.GetRowCountSplitTableService<T>(), client.CodeFirst);
        return insertable;
    }

    /// <summary>
    /// 插入单个实体
    /// </summary>
    public InsertableProvider<T> Insertable<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(T entity) where T : class
    {
        var client = GetClientForEntity<T>();
        var insertable = client.DbProvider.CreateInsertable<T>(client.Ado, [entity]);
        insertable.WithSplitTableServices(client.GetSplitTableService<T>(), client.GetRowCountSplitTableService<T>(), client.CodeFirst);
        return insertable;
    }


}
