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
/// 标记类为模块初始化器。源生成器会自动收集带有此特性的类，
/// 并生成统一的 ModuleInitializer 调用代码，以支持 AOT 场景。
/// <para>
/// 使用要求：
/// <list type="bullet">
///   <item><description>类必须是 static 类</description></item>
///   <item><description>类必须包含名为 Initialize 的 static void 无参方法</description></item>
/// </list>
/// </para>
/// </summary>
/// <example>
/// <code>
/// [ModuleInit]
/// internal static class MySqlModuleInitializer
/// {
///     internal static void Initialize()
///     {
///         DbProviderFactory.Register(DatabaseType.MySql, static () => new MySqlProvider());
///     }
/// }
/// </code>
/// </example>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
public sealed class ModuleInitAttribute : Attribute
{
}
