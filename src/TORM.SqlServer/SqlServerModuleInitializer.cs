//------------------------------------------------------------------------------
//  此代码版权声明为全文件覆盖，如有原作者特别声明，会在下方手动补充
//  此代码版权（除特别声明外的代码）归作者本人Diego所有
//  源代码使用协议遵循本仓库的开源协议及附加协议
//  Gitee源代码仓库：https://gitee.com/diego2098/ThingsGateway
//  Github源代码仓库：https://github.com/kimdiego2098/ThingsGateway
//  使用文档：https://thingsgateway.cn/
//  QQ群：605534569
//------------------------------------------------------------------------------

using System.Runtime.CompilerServices;

#pragma warning disable CA2255
namespace TORM;

/// <summary>
/// SQL Server 驱动模块初始化器，在程序集加载时自动注册 SQL Server 数据库提供程序
/// </summary>
internal static class SqlServerModuleInitializer
{
    /// <summary>
    /// 模块初始化，自动注册 SQL Server 提供程序到 <see cref="DbProviderFactory"/>
    /// </summary>
    [ModuleInitializer]
    internal static void Initialize()
    {
        DbProviderFactory.Register(DatabaseType.SqlServer, static () => new SqlServerProvider());
    }
}
