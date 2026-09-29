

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
