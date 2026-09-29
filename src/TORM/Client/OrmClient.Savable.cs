

namespace TORM;

/// <summary>
/// OrmClient - 插入或更新操作入口
/// </summary>
public partial class OrmClient
{
    /// <summary>
    /// 插入或更新单个实体
    /// </summary>
    public ISavable<T> Savable<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(T entity) where T : class
    {
        var client = GetClientForEntity<T>();
        return client.DbProvider.CreateSavable<T>(client.Ado, [entity]);
    }

    /// <summary>
    /// 插入或更新多个实体
    /// </summary>
    public ISavable<T> Savable<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(List<T> entities) where T : class
    {
        var client = GetClientForEntity<T>();
        return client.DbProvider.CreateSavable<T>(client.Ado, entities);
    }

    /// <summary>
    /// 插入或更新多个实体
    /// </summary>
    public ISavable<T> Savable<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(IEnumerable<T> entities) where T : class
    {
        var client = GetClientForEntity<T>();
        return client.DbProvider.CreateSavable<T>(client.Ado, entities);
    }
}
