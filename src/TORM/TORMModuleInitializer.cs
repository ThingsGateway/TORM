//------------------------------------------------------------------------------
//  此代码版权声明为全文件覆盖，如有原作者特别声明，会在下方手动补充
//  此代码版权（除特别声明外的代码）归作者本人Diego所有
//  源代码使用协议遵循本仓库的开源协议及附加协议
//  Gitee源代码仓库：https://gitee.com/diego2098/ThingsGateway
//  Github源代码仓库：https://github.com/kimdiego2098/ThingsGateway
//  使用文档：https://thingsgateway.cn/
//  QQ群：605534569
//------------------------------------------------------------------------------

using System.Reflection;
using System.Runtime.CompilerServices;

namespace TORM;

/// <summary>
/// TORM 模块初始化器，在程序集加载时自动注册各数据库提供程序
/// </summary>
[ModuleInit]
internal static class TORMModuleInitializer
{
    /// <summary>
    /// 模块初始化，自动注册 MySQL 提供程序到 <see cref="DbProviderFactory"/>
    /// </summary>
    internal static void Initialize()
    {
        try
        {
            RuntimeHelpers.RunModuleConstructor(Assembly.Load("TORM.Sqlite").GetModules()[0].ModuleHandle);
        }
        catch
        {
        }
        try
        {
            RuntimeHelpers.RunModuleConstructor(Assembly.Load("TORM.MySql").GetModules()[0].ModuleHandle);
        }
        catch
        {
        }
        try
        {
            RuntimeHelpers.RunModuleConstructor(Assembly.Load("TORM.SqlServer").GetModules()[0].ModuleHandle);
        }
        catch
        {
        }
        try
        {
            RuntimeHelpers.RunModuleConstructor(Assembly.Load("TORM.PostgreSql").GetModules()[0].ModuleHandle);
        }
        catch
        {
        }
        try
        {
            RuntimeHelpers.RunModuleConstructor(Assembly.Load("TORM.QuestDb").GetModules()[0].ModuleHandle);
        }
        catch
        {
        }
    }
}
