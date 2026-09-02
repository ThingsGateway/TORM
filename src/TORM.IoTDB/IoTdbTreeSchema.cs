using System.Reflection;

using TORM.IoTDB.Attributes;

namespace TORM.IoTDB;

/// <summary>
/// 树模型实体的设备路径、时间列和 measurement 元数据。
/// </summary>
public sealed class IoTdbTreeSchema
{
    /// <summary>
    /// 创建已经完成约束校验的树模型元数据。
    /// </summary>
    private IoTdbTreeSchema(Type entityType, string pathTemplate, PropertyInfo timestampProperty, IReadOnlyList<IoTdbTreeMeasurement> measurements)
    {
        EntityType = entityType;
        DevicePathTemplate = pathTemplate;
        TimestampProperty = timestampProperty;
        Measurements = measurements;
    }

    /// <summary>映射实体类型。</summary>
    public Type EntityType { get; }

    /// <summary>设备路径模板。</summary>
    public string DevicePathTemplate { get; }

    /// <summary>事件时间属性。</summary>
    public PropertyInfo TimestampProperty { get; }

    /// <summary>按稳定反射顺序排列的 measurement 列。</summary>
    public IReadOnlyList<IoTdbTreeMeasurement> Measurements { get; }

    /// <summary>
    /// 从实体类型读取树模型元数据并验证属性约束。
    /// </summary>
    public static IoTdbTreeSchema FromType<[System.Diagnostics.CodeAnalysis.DynamicallyAccessedMembers(System.Diagnostics.CodeAnalysis.DynamicallyAccessedMemberTypes.All)] T>() where T : class => FromType(typeof(T));

    /// <summary>
    /// 从运行时类型读取树模型元数据并验证属性约束。
    /// </summary>
    public static IoTdbTreeSchema FromType([System.Diagnostics.CodeAnalysis.DynamicallyAccessedMembers(System.Diagnostics.CodeAnalysis.DynamicallyAccessedMemberTypes.PublicProperties)] Type entityType)
    {
        ArgumentNullException.ThrowIfNull(entityType);
        var device = entityType.GetCustomAttribute<IoTdbDeviceAttribute>() ?? throw new InvalidOperationException($"Entity {entityType.Name} requires IoTdbDeviceAttribute for tree model.");
        var properties = entityType.GetProperties(BindingFlags.Instance | BindingFlags.Public).OrderBy(property => property.MetadataToken).ToArray();
        var timestamps = properties.Where(property => property.IsDefined(typeof(IoTdbTimestampAttribute), true)).ToArray();
        if (timestamps.Length != 1 || timestamps[0].PropertyType is not ({ } type) || (type != typeof(DateTime) && type != typeof(DateTimeOffset)))
            throw new InvalidOperationException($"Entity {entityType.Name} requires exactly one DateTime or DateTimeOffset IoTdbTimestamp property.");
        var measurements = new List<IoTdbTreeMeasurement>();
        foreach (var property in properties)
        {
            if (property == timestamps[0])
                continue;
            var declaration = property.GetCustomAttribute<IoTdbMeasurementAttribute>(true);
            if (declaration == null)
                continue;
            var name = declaration.Name ?? property.Name;
            IoTdbIdentifier.Validate(name, property.Name);
            var dataType = declaration.DataType == IoTdbDataType.Auto ? IoTdbValueConverter.InferDataType(property.PropertyType) : declaration.DataType;
            if (dataType == IoTdbDataType.Date)
                throw new InvalidOperationException($"Tree measurement {name} cannot use DATE; use the timestamp property for event time.");
            measurements.Add(new IoTdbTreeMeasurement(name, property, dataType));
        }
        if (measurements.Count == 0)
            throw new InvalidOperationException($"Entity {entityType.Name} requires at least one IoTdbMeasurement property.");
        if (measurements.GroupBy(item => item.Name, StringComparer.OrdinalIgnoreCase).Any(group => group.Count() > 1))
            throw new InvalidOperationException($"Entity {entityType.Name} contains duplicate IoTDB measurement names.");
        return new IoTdbTreeSchema(entityType, device.PathTemplate, timestamps[0], measurements);
    }
}

/// <summary>
/// 树模型单个 measurement 的属性映射。
/// </summary>
public sealed record IoTdbTreeMeasurement(string Name, PropertyInfo Property, IoTdbDataType DataType);
