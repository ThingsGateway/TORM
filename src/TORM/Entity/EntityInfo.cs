//------------------------------------------------------------------------------
//  此代码版权声明为全文件覆盖，如有原作者特别声明，会在下方手动补充
//  此代码版权（除特别声明外的代码）归作者本人Diego所有
//  源代码使用协议遵循本仓库的开源协议及附加协议
//  Gitee源代码仓库：https://gitee.com/diego2098/ThingsGateway
//  Github源代码仓库：https://github.com/kimdiego2098/ThingsGateway
//  使用文档：https://runtime.thingsgateway.cn/
//  QQ群：605534569
//------------------------------------------------------------------------------

using System.Collections.Concurrent;
using System.Reflection;

using TUtility.StringExtension;

namespace TORM;

/// <summary>
/// 实体元数据信息
/// </summary>
public sealed class EntityInfo
{
    private EntityInfo()
    {

    }
    /// <summary>
    /// 实体类型
    /// </summary>
    public Type EntityType { get; init; } = null!;

    /// <summary>
    /// 数据库表名
    /// </summary>
    public string TableName { get; init; } = string.Empty;

    /// <summary>
    /// 列名到列信息的映射
    /// </summary>
    public Dictionary<string, EntityColumnInfo> ColumnNameKeys { get; init; } = new Dictionary<string, EntityColumnInfo>();

    /// <summary>
    /// 列信息列表
    /// </summary>
    public IReadOnlyList<EntityColumnInfo> Columns { get; init; } = [];

    /// <summary>
    /// 参数名到列信息的映射，同时支持数据库列名和实体属性名。
    /// </summary>
    public Dictionary<string, EntityColumnInfo> ParameterColumnKeys { get; init; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// 主键列
    /// </summary>
    public IReadOnlyList<EntityColumnInfo> PrimaryKeys { get; init; } = [];

    /// <summary>
    /// 非主键列（用于Insert/Update）
    /// </summary>
    public IReadOnlyList<EntityColumnInfo> NonPrimaryKeys { get; init; } = [];

    /// <summary>
    /// 分表类型
    /// </summary>
    public SplitTableType SplitType { get; init; } = SplitTableType.None;

    /// <summary>
    /// 分表依据列的属性名
    /// </summary>
    public string? SplitColumn { get; init; }

    /// <summary>
    /// 每个分表的最大记录数，0表示不限制
    /// 可与 SplitType 组合使用实现混合分表策略
    /// </summary>
    public int MaxRowCount { get; init; }

    /// <summary>
    /// 数据库连接配置标识，用于多库路由
    /// </summary>
    public string? ConfigId { get; init; }

    /// <summary>
    /// 索引信息列表
    /// </summary>
    public IReadOnlyList<EntityIndexInfo> Indexes { get; init; } = [];

    #region QuestDB特有属性

    /// <summary>
    /// QuestDB分区类型
    /// </summary>
    public QuestDbPartitionBy QuestDbPartitionBy { get; init; } = QuestDbPartitionBy.None;

    /// <summary>
    /// QuestDB分区列名
    /// </summary>
    public string? QuestDbPartitionColumn { get; init; }

    /// <summary>
    /// QuestDB TTL（数据保留时间）
    /// </summary>
    public string? QuestDbTtl { get; init; }

    /// <summary>
    /// QuestDB是否启用WAL
    /// </summary>
    public bool QuestDbEnableWal { get; init; }

    /// <summary>
    /// QuestDB Symbol索引是否启用
    /// </summary>
    public bool QuestDbSymbolIndex { get; init; } = true;

    /// <summary>
    /// QuestDB是否启用O3优化
    /// </summary>
    public bool QuestDbO3 { get; init; } = true;

    #endregion

    /// <summary>
    /// 创建一个使用指定表名的EntityInfo副本（用于分表场景）
    /// <para>优化：ColumnNameKeys 与原实例共享引用，避免重建字典。</para>
    /// </summary>
    public EntityInfo WithTableName(string? tableName)
    {
        if (tableName.IsNullOrEmpty()) return this;
        if (string.Equals(TableName, tableName, StringComparison.Ordinal))
            return this;

        return new EntityInfo
        {
            EntityType = EntityType,
            TableName = tableName,
            Columns = Columns,
            ColumnNameKeys = ColumnNameKeys, // 复用原实例的列映射字典，避免重建
            ParameterColumnKeys = ParameterColumnKeys,
            PrimaryKeys = PrimaryKeys,
            NonPrimaryKeys = NonPrimaryKeys,
            SplitType = SplitType,
            SplitColumn = SplitColumn,
            MaxRowCount = MaxRowCount,
            ConfigId = ConfigId,
            Indexes = Indexes,
            QuestDbPartitionBy = QuestDbPartitionBy,
            QuestDbPartitionColumn = QuestDbPartitionColumn,
            QuestDbTtl = QuestDbTtl,
            QuestDbEnableWal = QuestDbEnableWal,
            QuestDbSymbolIndex = QuestDbSymbolIndex,
            QuestDbO3 = QuestDbO3,
        };
    }
    /// <summary>
    /// 构建列名到实体列信息的字典，用于 O(1) 查找
    /// </summary>
    internal static Dictionary<string, EntityColumnInfo> BuildColumnMap(IReadOnlyList<EntityColumnInfo> columns)
    {
        var map = new Dictionary<string, EntityColumnInfo>(columns.Count, StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < columns.Count; i++)
            map.TryAdd(columns[i].ColumnName, columns[i]);
        return map;
    }

    /// <summary>
    /// 构建参数名到列信息的映射，避免批量参数转换时重复扫描全部列。
    /// </summary>
    internal static Dictionary<string, EntityColumnInfo> BuildParameterColumnMap(IReadOnlyList<EntityColumnInfo> columns)
    {
        var map = new Dictionary<string, EntityColumnInfo>(columns.Count * 2, StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < columns.Count; i++)
        {
            var column = columns[i];
            map.TryAdd(column.ColumnName, column);
            map.TryAdd(column.PropertyName, column);
        }
        return map;
    }
    private static readonly ConcurrentDictionary<Type, EntityInfo> s_cache = new();

    /// <summary>
    /// 获取或创建实体元数据
    /// </summary>
    public static EntityInfo GetEntityInfo<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>()
    {
        return GetEntityInfo(typeof(T));
    }

    /// <summary>
    /// 获取或创建实体元数据
    /// </summary>
    [UnconditionalSuppressMessage("Trimming", "IL2067", Justification = "<Pending>")]
    public static EntityInfo GetEntityInfo([DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] Type type)
    {
        return s_cache.GetOrAdd(type, static t => Build(t));
    }

    /// <summary>
    /// 清除所有已缓存的实体元数据（主要用于测试）
    /// </summary>
    public static void ClearCache()
    {
        s_cache.Clear();
    }

    [UnconditionalSuppressMessage("Trimming", "IL2072", Justification = "<Pending>")]
    private static EntityInfo Build([DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] Type type)
    {
        var tableAttr = type.GetCustomAttribute<OrmTableAttribute>();
        var questDbTableAttr = type.GetCustomAttribute<QuestDbTableAttribute>();
        var tableName = questDbTableAttr?.TableName ?? tableAttr?.TableName ?? type.Name;

        var properties = type.GetProperties(BindingFlags.Public | BindingFlags.Instance);
        var columns = new List<EntityColumnInfo>(properties.Length);
        var nullabilityContext = new NullabilityInfoContext();

        foreach (var prop in properties)
        {
            if (prop.GetCustomAttribute<OrmIgnoreAttribute>() != null)
                continue;

            if (!prop.CanRead || !prop.CanWrite)
                continue;

            var colAttr = prop.GetCustomAttribute<OrmColumnAttribute>();
            var questDbColAttr = prop.GetCustomAttribute<QuestDbColumnAttribute>();

            if (colAttr?.Ignore == true)
                continue;

            bool? isNullable = null;
            if (colAttr != null && colAttr.IsNullable != NullableState.NotSpecified)
            {
                isNullable = colAttr.IsNullable == NullableState.Nullable;
            }
            else
            {
                if (colAttr != null)
                {
                    if (colAttr.IsPrimaryKey) isNullable = false;
                    if (colAttr.IsIdentity) isNullable = false;
                    if (colAttr.IsJson) isNullable = true;
                }
                if (isNullable == null)
                {
                    var nullabilityInfo = nullabilityContext.Create(prop);
                    isNullable = nullabilityInfo.WriteState == NullabilityState.Nullable;
                }
            }


            columns.Add(new EntityColumnInfo
            {
                PropertyInfo = prop,
                PropertyName = prop.Name,
                ColumnName = colAttr?.ColumnName ?? prop.Name,
                IsPrimaryKey = colAttr?.IsPrimaryKey ?? false,
                IsIdentity = colAttr?.IsIdentity ?? false,
                IsNullable = isNullable ?? false,
                PropertyType = prop.PropertyType,
                ColumnDataType = colAttr?.ColumnDataType,
                ColumnDescription = colAttr?.ColumnDescription,
                IsJson = colAttr?.IsJson ?? false,
                Length = colAttr?.Length ?? 0,
                IsOnlyIgnoreUpdate = colAttr?.IsOnlyIgnoreUpdate ?? false,
                IsOnlyIgnoreInsert = colAttr?.IsOnlyIgnoreInsert ?? false,
                Ignore = colAttr?.Ignore ?? false,
                QuestDbIsSymbol = questDbColAttr?.IsSymbol ?? false,
                QuestDbSymbolIndex = questDbColAttr?.SymbolIndex ?? true,
                QuestDbIsTimestamp = questDbColAttr?.IsTimestamp ?? false,
                QuestDbCache = questDbColAttr?.Cache ?? true,
            });
        }

        var primaryKeys = columns.Where(c => c.IsPrimaryKey).ToList();
        var nonPrimaryKeys = columns.Where(c => !c.IsPrimaryKey).ToList();

        var indexes = BuildIndexes(type, tableName, columns);

        return new EntityInfo
        {
            EntityType = type,
            TableName = tableName,
            Columns = columns,
            ColumnNameKeys = BuildColumnMap(columns),
            ParameterColumnKeys = BuildParameterColumnMap(columns),
            PrimaryKeys = primaryKeys,
            NonPrimaryKeys = nonPrimaryKeys,
            SplitType = tableAttr?.SplitType ?? SplitTableType.None,
            SplitColumn = tableAttr?.SplitColumn,
            MaxRowCount = tableAttr?.MaxRowCount ?? 0,
            ConfigId = tableAttr?.ConfigId,
            Indexes = indexes,
            QuestDbPartitionBy = questDbTableAttr?.PartitionBy ?? QuestDbPartitionBy.None,
            QuestDbPartitionColumn = questDbTableAttr?.PartitionColumn,
            QuestDbTtl = questDbTableAttr?.Ttl,
            QuestDbEnableWal = questDbTableAttr?.EnableWal ?? false,
            QuestDbSymbolIndex = questDbTableAttr?.SymbolIndex ?? true,
            QuestDbO3 = questDbTableAttr?.O3 ?? true,
        };
    }

    /// <summary>
    /// 构建索引信息列表
    /// </summary>
    [UnconditionalSuppressMessage("Trimming", "IL2070", Justification = "<Pending>")]
    private static List<EntityIndexInfo> BuildIndexes([DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] Type type, string tableName, List<EntityColumnInfo> columns)
    {
        var indexes = new List<EntityIndexInfo>();
        var columnIndexMap = columns.ToDictionary(c => c.PropertyName, c => c.ColumnName, StringComparer.OrdinalIgnoreCase);

        var classIndexAttrs = type.GetCustomAttributes<OrmIndexAttribute>();
        foreach (var indexAttr in classIndexAttrs)
        {
            var indexColumns = new List<string>();
            foreach (var colName in indexAttr.Columns)
            {
                if (columnIndexMap.TryGetValue(colName, out var dbColumnName))
                {
                    indexColumns.Add(dbColumnName);
                }
                else
                {
                    throw new InvalidOperationException($"Index of entity {tableName} references non-existent column name '{colName}'");
                }
            }

            if (indexColumns.Count == 0)
                continue;

            var indexName = !string.IsNullOrEmpty(indexAttr.Name)
                ? indexAttr.Name
                : $"IX_{tableName}_{string.Join("_", indexColumns)}";

            var orderByTypes = new List<OrderByType>();
            if (indexAttr.OrderByTypes.Length > 0)
            {
                for (int i = 0; i < indexColumns.Count; i++)
                {
                    if (i < indexAttr.OrderByTypes.Length)
                        orderByTypes.Add(indexAttr.OrderByTypes[i]);
                    else
                        orderByTypes.Add(OrderByType.Asc);
                }
            }
            else
            {
                for (int i = 0; i < indexColumns.Count; i++)
                    orderByTypes.Add(OrderByType.Asc);
            }

            indexes.Add(new EntityIndexInfo
            {
                Name = indexName,
                Columns = indexColumns,
                IsUnique = indexAttr.IsUnique,
                OrderByTypes = orderByTypes,
            });
        }

        return indexes;
    }
}
