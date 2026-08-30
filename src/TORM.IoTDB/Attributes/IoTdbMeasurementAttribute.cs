namespace TORM.IoTDB.Attributes;

/// <summary>
/// 声明树模型 measurement 名称和可选数据类型。
/// </summary>
[AttributeUsage(AttributeTargets.Property, AllowMultiple = false, Inherited = true)]
public sealed class IoTdbMeasurementAttribute : Attribute
{
    /// <summary>
    /// 初始化 measurement 声明。
    /// </summary>
    public IoTdbMeasurementAttribute(string? name = null)
    {
        Name = name;
    }

    /// <summary>
    /// 物理 measurement 名称；为空时使用属性名。
    /// </summary>
    public string? Name { get; }

    /// <summary>
    /// 显式 IoTDB 类型。
    /// </summary>
    public IoTdbDataType DataType { get; set; } = IoTdbDataType.Auto;
}
