

namespace TORM;

/// <summary>
/// 标记属性不映射到数据库列
/// </summary>
[AttributeUsage(AttributeTargets.Property, AllowMultiple = false, Inherited = true)]
public sealed class OrmIgnoreAttribute : Attribute
{
}
