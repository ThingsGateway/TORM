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
/// OrmClient - 插入操作入口
/// </summary>
public partial class OrmClient
{
    /// <summary>
    /// 插入多个实体
    /// </summary>
    public IInsertable<T> InsertableRange<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(IEnumerable<T> entities) where T : class
    {
        var client = GetClientForEntity<T>();
        var insertable = client.DbProvider.CreateInsertable<T>(client.Ado, entities);
        if (insertable is InsertableProvider<T> provider)
        {
            provider.WithSplitTableServices(client.GetSplitTableService<T>(), client.GetRowCountSplitTableService<T>(), client.CodeFirst);
        }
        return insertable;
    }

    /// <summary>
    /// 插入单个实体
    /// </summary>
    public IInsertable<T> Insertable<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(T entity) where T : class
    {
        var client = GetClientForEntity<T>();
        var insertable = client.DbProvider.CreateInsertable<T>(client.Ado, [entity]);
        if (insertable is InsertableProvider<T> provider)
        {
            provider.WithSplitTableServices(client.GetSplitTableService<T>(), client.GetRowCountSplitTableService<T>(), client.CodeFirst);
        }
        return insertable;
    }


}
