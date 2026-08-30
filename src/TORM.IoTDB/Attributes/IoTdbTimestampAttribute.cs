namespace TORM.IoTDB.Attributes;

/// <summary>
/// 标记树模型实体的事件时间属性。
/// </summary>
[AttributeUsage(AttributeTargets.Property, AllowMultiple = false, Inherited = true)]
public sealed class IoTdbTimestampAttribute : Attribute
{
}
