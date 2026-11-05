using Apache.IoTDB;
using Apache.IoTDB.DataStructure;

using System.Diagnostics.CodeAnalysis;

namespace TORM.IoTDB;

/// <summary>
/// 表模型 Native Tablet 的静态写入计划。
/// </summary>
internal sealed class IoTdbTableWritePlan<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T> where T : class
{
    /// <summary>创建固定列顺序和 getter 的表模型写入计划。</summary>
    private IoTdbTableWritePlan(IoTdbTableSchema schema, List<string> columns, List<ColumnCategory> categories, List<TSDataType> nativeTypes, IoTdbDataType[] dataTypes, Func<T, object?>[] getters, Func<T, object?> timeGetter)
    {
        Schema = schema;
        Columns = columns;
        Categories = categories;
        NativeTypes = nativeTypes;
        DataTypes = dataTypes;
        Getters = getters;
        TimeGetter = timeGetter;
    }

    /// <summary>实体表模型 schema。</summary>
    public IoTdbTableSchema Schema { get; }
    /// <summary>Native Tablet 列名。</summary>
    public List<string> Columns { get; }
    /// <summary>Native Tablet 列类别。</summary>
    public List<ColumnCategory> Categories { get; }
    /// <summary>Native Tablet 列类型。</summary>
    public List<TSDataType> NativeTypes { get; }
    /// <summary>TORM 列类型。</summary>
    public IoTdbDataType[] DataTypes { get; }
    /// <summary>非时间列 getter。</summary>
    public Func<T, object?>[] Getters { get; }
    /// <summary>时间列 getter。</summary>
    public Func<T, object?> TimeGetter { get; }

    /// <summary>从实体 schema 创建共享写入计划。</summary>
    public static IoTdbTableWritePlan<T> Create()
    {
        var schema = IoTdbTableSchema.FromType<T>();
        var columns = schema.Columns.Select(column => column.Name).ToList();
        var categories = schema.Columns.Select(column => column.Category switch
        {
            IoTdbColumnCategory.Tag => ColumnCategory.TAG,
            IoTdbColumnCategory.Attribute => ColumnCategory.ATTRIBUTE,
            IoTdbColumnCategory.Field => ColumnCategory.FIELD,
            _ => throw new InvalidOperationException("IoTDB Tablet columns cannot contain TIME category.")
        }).ToList();
        var nativeTypes = schema.Columns.Select(column => IoTdbValueConverter.ToNativeType(column.DataType)).ToList();
        var dataTypes = schema.Columns.Select(column => column.DataType).ToArray();
        var getters = schema.Columns.Select(column => CreateGetter(column.Property)).ToArray();
        return new IoTdbTableWritePlan<T>(schema, columns, categories, nativeTypes, dataTypes, getters, CreateGetter(schema.TimeColumn.Property));
    }

    /// <summary>编译属性访问委托，避免批次循环调用反射。</summary>
    private static Func<T, object?> CreateGetter(System.Reflection.PropertyInfo property)
    {
        var parameter = System.Linq.Expressions.Expression.Parameter(typeof(T), "entity");
        var body = System.Linq.Expressions.Expression.Convert(System.Linq.Expressions.Expression.Property(parameter, property), typeof(object));
        return System.Linq.Expressions.Expression.Lambda<Func<T, object?>>(body, parameter).Compile();
    }
}
