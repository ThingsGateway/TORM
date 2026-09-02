using System.Reflection;

using TORM.IoTDB.Attributes;

namespace TORM.IoTDB;

/// <summary>
/// 表模型实体的表名、TIME 列和非时间列元数据。
/// </summary>
public sealed class IoTdbTableSchema
{
    /// <summary>
    /// 创建已经完成约束校验的表模型元数据。
    /// </summary>
    private IoTdbTableSchema(Type entityType, string tableName, IoTdbTableColumn timeColumn, IReadOnlyList<IoTdbTableColumn> columns)
    {
        EntityType = entityType;
        TableName = tableName;
        TimeColumn = timeColumn;
        Columns = columns;
    }

    /// <summary>映射实体类型。</summary>
    public Type EntityType { get; }

    /// <summary>物理表名。</summary>
    public string TableName { get; }

    /// <summary>时间列映射。</summary>
    public IoTdbTableColumn TimeColumn { get; }

    /// <summary>按稳定反射顺序排列的 TAG、ATTRIBUTE、FIELD 列。</summary>
    public IReadOnlyList<IoTdbTableColumn> Columns { get; }

    /// <summary>Native Tablet 使用的非时间列。</summary>
    public IReadOnlyList<IoTdbTableColumn> TabletColumns => Columns;

    /// <summary>
    /// 从实体类型读取表模型元数据并验证列类别。
    /// </summary>
    public static IoTdbTableSchema FromType<[System.Diagnostics.CodeAnalysis.DynamicallyAccessedMembers(System.Diagnostics.CodeAnalysis.DynamicallyAccessedMemberTypes.All)] T>() where T : class => FromType(typeof(T));

    /// <summary>
    /// 从运行时类型读取表模型元数据并验证列类别。
    /// </summary>
    public static IoTdbTableSchema FromType([System.Diagnostics.CodeAnalysis.DynamicallyAccessedMembers(System.Diagnostics.CodeAnalysis.DynamicallyAccessedMemberTypes.PublicProperties)] Type entityType)
    {
        ArgumentNullException.ThrowIfNull(entityType);
        var table = entityType.GetCustomAttribute<IoTdbTableAttribute>() ?? throw new InvalidOperationException($"Entity {entityType.Name} requires IoTdbTableAttribute for table model.");
        var properties = entityType.GetProperties(BindingFlags.Instance | BindingFlags.Public).OrderBy(property => property.MetadataToken).ToArray();
        var columns = new List<IoTdbTableColumn>();
        foreach (var property in properties)
        {
            var declaration = property.GetCustomAttribute<IoTdbColumnAttribute>(true);
            if (declaration == null)
                continue;
            var name = declaration.Name ?? property.Name;
            IoTdbIdentifier.Validate(name, property.Name);
            var dataType = declaration.DataType == IoTdbDataType.Auto ? IoTdbValueConverter.InferDataType(property.PropertyType) : declaration.DataType;
            columns.Add(new IoTdbTableColumn(name, property, declaration.Category, dataType));
        }
        var timeColumns = columns.Where(column => column.Category == IoTdbColumnCategory.Time).ToArray();
        if (timeColumns.Length != 1 || (timeColumns[0].Property.PropertyType != typeof(DateTime) && timeColumns[0].Property.PropertyType != typeof(DateTimeOffset)))
            throw new InvalidOperationException($"Entity {entityType.Name} requires exactly one DateTime or DateTimeOffset TIME column.");
        var tabletColumns = columns.Where(column => column.Category != IoTdbColumnCategory.Time).ToArray();
        if (tabletColumns.Length == 0)
            throw new InvalidOperationException($"Entity {entityType.Name} requires at least one TAG, ATTRIBUTE or FIELD column.");
        if (tabletColumns.Any(column => column.Category == IoTdbColumnCategory.Tag && column.DataType != IoTdbDataType.String))
            throw new InvalidOperationException($"IoTDB 2.0 TAG columns only support STRING data type; convert tag properties to string explicitly.");
        if (columns.GroupBy(item => item.Name, StringComparer.OrdinalIgnoreCase).Any(group => group.Count() > 1))
            throw new InvalidOperationException($"Entity {entityType.Name} contains duplicate IoTDB column names.");
        return new IoTdbTableSchema(entityType, table.TableName, timeColumns[0], tabletColumns);
    }
}

/// <summary>
/// 表模型单个列的属性映射。
/// </summary>
public sealed record IoTdbTableColumn(string Name, PropertyInfo Property, IoTdbColumnCategory Category, IoTdbDataType DataType);
