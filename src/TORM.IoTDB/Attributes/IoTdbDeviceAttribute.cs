namespace TORM.IoTDB.Attributes;

/// <summary>
/// 声明树模型实体对应的设备路径模板或路径前缀。
/// </summary>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
public sealed class IoTdbDeviceAttribute : Attribute
{
    /// <summary>
    /// 初始化设备路径声明。
    /// </summary>
    public IoTdbDeviceAttribute(string pathTemplate)
    {
        IoTdbIdentifier.ValidatePath(pathTemplate, nameof(pathTemplate), true);
        PathTemplate = pathTemplate;
    }

    /// <summary>
    /// 设备路径模板。
    /// </summary>
    public string PathTemplate { get; }
}
