namespace TORM.IoTDB.Attributes;

/// <summary>
/// 声明表模型列名、类别和可选数据类型。
/// </summary>
[AttributeUsage(AttributeTargets.Property, AllowMultiple = false, Inherited = true)]
public sealed class IoTdbColumnAttribute : Attribute
{
    /// <summary>
    /// 初始化表模型列声明。
    /// </summary>
    public IoTdbColumnAttribute(string? name = null)
    {
        Name = name;
    }

    /// <summary>
    /// 物理列名；为空时使用属性名。
    /// </summary>
    public string? Name { get; }

    /// <summary>
    /// 表模型列类别。
    /// </summary>
    public IoTdbColumnCategory Category { get; set; } = IoTdbColumnCategory.Field;

    /// <summary>
    /// 显式 IoTDB 数据类型。
    /// </summary>
    public IoTdbDataType DataType { get; set; } = IoTdbDataType.Auto;
}
