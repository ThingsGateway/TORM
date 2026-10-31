

namespace TORM;

/// <summary>
/// OrmClient - 插入或更新操作入口
/// </summary>
public partial class OrmClient
{
    /// <summary>数组按实体集合保存，避免泛型推断将整个数组识别为单条实体。</summary>
    public ISavable<T> Savable<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(T[] entities) where T : class
        => Savable<T>((IEnumerable<T>)entities);

    /// <summary>
    /// 插入或更新单个实体
    /// </summary>
    public ISavable<T> Savable<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(T entity) where T : class
    {
        var client = GetClientForEntity<T>();
        return client.Savable<T>((IEnumerable<T>)[entity]);
    }

    /// <summary>
    /// 插入或更新多个实体
    /// </summary>
    public ISavable<T> Savable<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(List<T> entities) where T : class
    {
        var client = GetClientForEntity<T>();
        return client.Savable<T>((IEnumerable<T>)entities);
    }

    /// <summary>
    /// 插入或更新多个实体
    /// </summary>
    public ISavable<T> Savable<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(IEnumerable<T> entities) where T : class
    {
        var client = GetClientForEntity<T>();
        var savable = client.DbProvider.CreateSavable<T>(client.Ado, entities);
        if (savable is SavableProvider<T> provider)
            provider.WithSplitTableServices(client.GetSplitTableService<T>(), client.GetRowCountSplitTableService<T>(), client.CodeFirst);
        return savable;
    }
}
