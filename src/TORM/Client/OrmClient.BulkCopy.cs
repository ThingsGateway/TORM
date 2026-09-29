

namespace TORM;

/// <summary>
/// OrmClient - 大数据批量操作入口
/// </summary>
public partial class OrmClient
{
    /// <summary>
    /// 大数据批量操作
    /// </summary>
    public IBulkCopy<T> BulkCopy<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>() where T : class
    {
        var client = GetClientForEntity<T>();
        var bulkCopy = client.DbProvider.CreateBulkCopy<T>(client.Ado);
        if (bulkCopy is BulkCopyProvider<T> provider)
        {
            provider.WithSplitTableServices(client.GetSplitTableService<T>(), client.GetRowCountSplitTableService<T>(), client.CodeFirst);
        }
        return bulkCopy;
    }
}
