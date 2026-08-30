using System.Data.Common;
using System.Globalization;
using System.Text;

namespace TORM;

/// <summary>
/// 将带实体集合的更新或删除请求路由到真正包含实体的物理分表。
/// </summary>
internal static class SplitTableEntityRouter
{
    /// <summary>
    /// 按主键存在性将实体分配到分表，每个实体只会进入第一张匹配表。
    /// </summary>
    public static async Task<Dictionary<string, List<T>>> RouteAsync<T>(
        EntityInfo entityInfo,
        IDbProvider dbProvider,
        IAdo ado,
        IReadOnlyList<T> entities,
        IReadOnlyList<string> tableNames,
        CancellationToken cancellationToken) where T : class
    {
        var result = new Dictionary<string, List<T>>(StringComparer.OrdinalIgnoreCase);
        if (entities.Count == 0 || tableNames.Count == 0)
            return result;

        var keyColumns = entityInfo.PrimaryKeys;
        if (keyColumns.Count == 0)
            throw new InvalidOperationException($"Entity {entityInfo.EntityType.Name} has no primary key defined for split-table routing.");

        var unresolved = new List<(T Entity, string Key)>(entities.Count);
        for (var index = 0; index < entities.Count; index++)
            unresolved.Add((entities[index], KeyToken(entities[index], keyColumns)));

        foreach (var tableName in tableNames)
        {
            if (unresolved.Count == 0)
                break;

            var matched = await FindMatchesAsync(dbProvider, ado, unresolved, keyColumns, tableName, cancellationToken).ConfigureAwait(false);
            if (matched.Count == 0)
                continue;

            var group = new List<T>(matched.Count);
            var remaining = new List<(T Entity, string Key)>(unresolved.Count - matched.Count);
            for (var index = 0; index < unresolved.Count; index++)
            {
                var item = unresolved[index];
                if (!matched.Contains(item.Key))
                {
                    remaining.Add(item);
                    continue;
                }
                group.Add(item.Entity);
            }
            unresolved = remaining;
            if (group.Count > 0)
                result[tableName] = group;
        }

        return result;
    }

    /// <summary>
    /// 在单张物理表中批量查询未路由实体的主键，避免实体与分表数量相乘的往返次数。
    /// </summary>
    private static async Task<HashSet<string>> FindMatchesAsync<T>(
        IDbProvider dbProvider,
        IAdo ado,
        IReadOnlyList<(T Entity, string Key)> entities,
        IReadOnlyList<EntityColumnInfo> keyColumns,
        string tableName,
        CancellationToken cancellationToken) where T : class
    {
        const int maxParametersPerQuery = 900;
        var result = new HashSet<string>(StringComparer.Ordinal);
        var batchSize = Math.Max(1, maxParametersPerQuery / Math.Max(1, keyColumns.Count));
        for (var offset = 0; offset < entities.Count; offset += batchSize)
        {
            var count = Math.Min(batchSize, entities.Count - offset);
            var sql = new StringBuilder(64 + count * keyColumns.Count * 32);
            sql.Append("SELECT ");
            for (var columnIndex = 0; columnIndex < keyColumns.Count; columnIndex++)
            {
                if (columnIndex > 0)
                    sql.Append(", ");
                sql.Append(dbProvider.QuoteName(keyColumns[columnIndex].ColumnName));
            }
            sql.Append(" FROM ");
            sql.Append(dbProvider.QuoteName(tableName));
            sql.Append(" WHERE ");

            var parameters = new List<DbParameter>(count * keyColumns.Count);
            for (var entityIndex = 0; entityIndex < count; entityIndex++)
            {
                if (entityIndex > 0)
                    sql.Append(" OR ");
                sql.Append('(');
                var entity = entities[offset + entityIndex].Entity;
                for (var columnIndex = 0; columnIndex < keyColumns.Count; columnIndex++)
                {
                    if (columnIndex > 0)
                        sql.Append(" AND ");
                    var column = keyColumns[columnIndex];
                    var value = column.PropertyInfo.GetValueFast(entity);
                    sql.Append(dbProvider.QuoteName(column.ColumnName));
                    if (value == null || value == DBNull.Value)
                    {
                        sql.Append(" IS NULL");
                        continue;
                    }
                    var parameterName = $"{dbProvider.ParameterPrefix}route_{entityIndex}_{columnIndex}";
                    sql.Append(" = ").Append(parameterName);
                    parameters.Add(dbProvider.CreateParameter(parameterName, dbProvider.DbBind.ConvertParameterValue(value, column.PropertyType) ?? DBNull.Value));
                }
                sql.Append(')');
            }
            using var reader = await ado.ExecuteReaderAsync(sql.ToString(), parameters.ToArray(), cancellationToken).ConfigureAwait(false);
            while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
            {
                var values = new object?[keyColumns.Count];
                for (var columnIndex = 0; columnIndex < keyColumns.Count; columnIndex++)
                    values[columnIndex] = await reader.IsDBNullAsync(columnIndex, cancellationToken).ConfigureAwait(false) ? null : reader.GetValue(columnIndex);
                result.Add(KeyToken(values));
            }
        }
        return result;
    }

    /// <summary>
    /// 生成带长度边界的复合主键令牌，避免不同值组合发生字符串碰撞。
    /// </summary>
    private static string KeyToken<T>(T entity, IReadOnlyList<EntityColumnInfo> keyColumns) where T : class
    {
        var values = new object?[keyColumns.Count];
        for (var index = 0; index < keyColumns.Count; index++)
            values[index] = keyColumns[index].PropertyInfo.GetValueFast(entity);
        return KeyToken(values);
    }

    /// <summary>
    /// 将数据库返回的主键值规范化为路由匹配令牌。
    /// </summary>
    private static string KeyToken(IReadOnlyList<object?> values)
    {
        var builder = new StringBuilder(values.Count * 24);
        for (var index = 0; index < values.Count; index++)
        {
            var value = values[index];
            if (value == null || value == DBNull.Value)
            {
                builder.Append("-1:");
                continue;
            }
            var text = value switch
            {
                byte[] bytes => Convert.ToBase64String(bytes),
                DateTime dateTime => (dateTime.Kind == DateTimeKind.Unspecified ? DateTime.SpecifyKind(dateTime, DateTimeKind.Utc) : dateTime.ToUniversalTime()).Ticks.ToString(CultureInfo.InvariantCulture),
                DateTimeOffset dateTimeOffset => dateTimeOffset.UtcTicks.ToString(CultureInfo.InvariantCulture),
                _ => Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty
            };
            builder.Append(text.Length).Append(':').Append(text);
        }
        return builder.ToString();
    }
}
