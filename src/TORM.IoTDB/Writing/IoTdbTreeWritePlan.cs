using Apache.IoTDB;
using Apache.IoTDB.DataStructure;

using System.Diagnostics.CodeAnalysis;

namespace TORM.IoTDB;

/// <summary>
/// 树模型 Native Tablet 的静态写入计划。
/// </summary>
internal sealed class IoTdbTreeWritePlan<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T> where T : class
{
    /// <summary>创建固定 measurement 顺序和 getter 的树模型写入计划。</summary>
    private IoTdbTreeWritePlan(IoTdbTreeSchema schema, List<string> measurements, List<TSDataType> nativeTypes, IoTdbDataType[] dataTypes, Func<T, object?>[] getters, Func<T, object?> timestampGetter)
    {
        Schema = schema;
        Measurements = measurements;
        NativeTypes = nativeTypes;
        DataTypes = dataTypes;
        Getters = getters;
        TimestampGetter = timestampGetter;
    }

    /// <summary>实体树模型 schema。</summary>
    public IoTdbTreeSchema Schema { get; }
    /// <summary>Native Tablet measurement 名称。</summary>
    public List<string> Measurements { get; }
    /// <summary>Native Tablet measurement 类型。</summary>
    public List<TSDataType> NativeTypes { get; }
    /// <summary>TORM measurement 类型。</summary>
    public IoTdbDataType[] DataTypes { get; }
    /// <summary>measurement getter。</summary>
    public Func<T, object?>[] Getters { get; }
    /// <summary>时间戳 getter。</summary>
    public Func<T, object?> TimestampGetter { get; }

    /// <summary>从实体 schema 创建共享写入计划。</summary>
    public static IoTdbTreeWritePlan<T> Create()
    {
        var schema = IoTdbTreeSchema.FromType<T>();
        var measurements = schema.Measurements.Select(measurement => measurement.Name).ToList();
        var nativeTypes = schema.Measurements.Select(measurement => IoTdbValueConverter.ToNativeType(measurement.DataType)).ToList();
        var dataTypes = schema.Measurements.Select(measurement => measurement.DataType).ToArray();
        var getters = schema.Measurements.Select(measurement => CreateGetter(measurement.Property)).ToArray();
        return new IoTdbTreeWritePlan<T>(schema, measurements, nativeTypes, dataTypes, getters, CreateGetter(schema.TimestampProperty));
    }

    /// <summary>编译属性访问委托，避免批次循环调用反射。</summary>
    private static Func<T, object?> CreateGetter(System.Reflection.PropertyInfo property)
    {
        var parameter = System.Linq.Expressions.Expression.Parameter(typeof(T), "entity");
        var body = System.Linq.Expressions.Expression.Convert(System.Linq.Expressions.Expression.Property(parameter, property), typeof(object));
        return System.Linq.Expressions.Expression.Lambda<Func<T, object?>>(body, parameter).Compile();
    }
}
