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
/// CodeFirst接口，从实体创建/更新数据库表结构
/// </summary>
public interface ICodeFirst
{
    /// <summary>
    /// 指定自定义表名（用于分表场景或动态表名）
    /// </summary>
    /// <param name="tableName">自定义表名</param>
    /// <returns>返回新的ICodeFirst实例</returns>
    ICodeFirst As(string tableName);

    /// <summary>
    /// 初始化数据库（不存在则创建）
    /// </summary>
    Task InitDatabaseAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// 初始化表结构（不存在则创建，存在则更新）
    /// </summary>
    Task InitTableAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(CancellationToken cancellationToken = default) where T : class;
    /// <summary>
    /// 初始化表结构（不存在则创建，存在则更新）
    /// </summary>
    Task InitTableAsync([DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] Type type, CancellationToken cancellationToken = default);
    /// <summary>
    /// 使用指定表名初始化表结构（用于分表场景）
    /// </summary>
    Task InitTableAsync(string tableName, EntityInfo entityInfo, CancellationToken cancellationToken = default);

    /// <summary>
    /// 判断表是否存在
    /// </summary>
    Task<bool> TableExistsAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(CancellationToken cancellationToken = default) where T : class;
}
