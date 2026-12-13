using QuestDbDriver;

using System.Reflection;
using System.Text.Json;

namespace TORM.QuestDb;

/// <summary>
/// QuestDB 原生实体映射和缓存入口。
/// </summary>
public sealed class QuestDbSchema
{
    private QuestDbSchema(Type entityType, QuestDbTableDefinition table, IReadOnlyList<QuestDbColumnDefinition> columns, QuestDbColumnDefinition timestamp)
    {
        EntityType = entityType;
        Table = table;
        Columns = columns;
        Timestamp = timestamp;
    }

    /// <summary>实体类型。</summary>
    public Type EntityType { get; }
    /// <summary>QuestDB 表定义。</summary>
    public QuestDbTableDefinition Table { get; }
    /// <summary>稳定列顺序。</summary>
    public IReadOnlyList<QuestDbColumnDefinition> Columns { get; }
    /// <summary>designated timestamp 列。</summary>
    public QuestDbColumnDefinition Timestamp { get; }

    /// <summary>
    /// 从强类型实体构建独立 QuestDB schema。
    /// </summary>
    public static QuestDbSchema FromType<[System.Diagnostics.CodeAnalysis.DynamicallyAccessedMembers(System.Diagnostics.CodeAnalysis.DynamicallyAccessedMemberTypes.All)] T>() where T : class => FromType(typeof(T));

    /// <summary>
    /// 从运行时类型构建独立 QuestDB schema。
    /// </summary>
    /// <remarks>标记忽略的展示或计算属性在列校验前排除；无符号与可空小整数按值域扩宽列类型，可空Boolean因QuestDB BOOLEAN不能保存NULL而明确拒绝。</remarks>
    public static QuestDbSchema FromType([System.Diagnostics.CodeAnalysis.DynamicallyAccessedMembers(System.Diagnostics.CodeAnalysis.DynamicallyAccessedMemberTypes.PublicProperties)] Type type)
    {
        ArgumentNullException.ThrowIfNull(type);
        var tableAttribute = type.GetCustomAttribute<QuestDbTableAttribute>() ?? throw new InvalidOperationException($"Entity {type.Name} requires QuestDbTableAttribute.");
        var columns = new List<QuestDbColumnDefinition>();
        foreach (var property in type.GetProperties(BindingFlags.Instance | BindingFlags.Public).OrderBy(property => property.MetadataToken))
        {
            var attribute = property.GetCustomAttribute<QuestDbColumnAttribute>(true);
            if (attribute?.Ignore == true)
                continue;
            var name = attribute?.Name ?? property.Name;
            QuestDbIdentifier.Validate(name, property.Name);
            var kind = attribute?.Kind ?? QuestDbColumnKind.Field;
            var dataType = QuestDbValueConverter.GetColumnType(property.PropertyType, kind);
            if (kind == QuestDbColumnKind.Symbol && dataType != "SYMBOL")
                throw new InvalidOperationException($"QuestDB Symbol column {name} must map from string or enum.");
            columns.Add(new QuestDbColumnDefinition(name, property, kind, dataType, attribute?.Indexed ?? true, attribute?.Cached ?? true));
        }
        var timestamps = columns.Where(column => column.Kind == QuestDbColumnKind.Timestamp).ToArray();
        if (timestamps.Length != 1)
            throw new InvalidOperationException($"Entity {type.Name} requires exactly one designated timestamp column.");
        if (columns.Count == 1)
            throw new InvalidOperationException($"Entity {type.Name} requires at least one data column.");
        if (columns.GroupBy(column => column.Name, StringComparer.OrdinalIgnoreCase).Any(group => group.Count() > 1))
            throw new InvalidOperationException($"Entity {type.Name} contains duplicate QuestDB column names.");
        var table = new QuestDbTableDefinition(tableAttribute.TableName, tableAttribute.PartitionBy, tableAttribute.Ttl, tableAttribute.Wal, tableAttribute.O3);
        return new QuestDbSchema(type, table, columns, timestamps[0]);
    }

    /// <summary>
    /// 构建 QuestDB `/imp` 使用的 schema JSON。
    /// </summary>
    public string BuildImportSchema()
    {
        var items = Columns.Select(column => new SchemaItem
        {
            Name = column.Name,
            Type = column.DataType == "SYMBOL" ? "STRING" : column.DataType,
            Pattern = column.DataType == "TIMESTAMP" ? QuestDbValueConverter.TimestampPattern : null
        }).ToList();
        return JsonSerializer.Serialize(items, QuestDbJsonSerializerContext.Default.ListSchemaItem);
    }
}

/// <summary>
/// QuestDB 原生表级定义。
/// </summary>
public sealed record QuestDbTableDefinition(string TableName, QuestDbPartitionBy PartitionBy, string? Ttl, bool Wal, bool O3);

/// <summary>
/// QuestDB 原生列定义和已缓存属性访问入口。
/// </summary>
public sealed record QuestDbColumnDefinition(string Name, PropertyInfo Property, QuestDbColumnKind Kind, string DataType, bool Indexed, bool Cached);
