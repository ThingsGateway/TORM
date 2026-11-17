using System.Data.Common;
using System.Text;

namespace TORM;

/// <summary>以数据库自身的类型和排序规则定位实体，按目录顺序只选择首张匹配分表。</summary>
internal static class SplitTableEntityRouter
{
    /// <summary>实体修改共用时间分组和真实目录，一次读取目录后在内存中筛选各时间桶。</summary>
    internal static async Task<Dictionary<string, List<T>>> RouteSplitAsync<T>(EntityInfo info, IDbProvider provider,
        AdoProvider ado, IReadOnlyList<T> entities, string baseName, SplitTableContext context,
        ISplitTableService? timeService, IRowCountSplitTableService? rowService, CancellationToken cancellationToken,
        IReadOnlyList<EntityColumnInfo>? keyColumns = null, bool requireExistingKey = false) where T : class
    {
        if (rowService == null && !context.EnableCrossTable)
            return timeService == null
                ? new Dictionary<string, List<T>> { [baseName] = entities.ToList() }
                : SplitTableHelper.GroupByTable(info, entities, timeService, baseName);
        var tables = await SplitTableResolver.GetSplitTableNamesAsync(baseName, context, timeService, rowService, ado, cancellationToken,
            ascendingRowTables: true).ConfigureAwait(false);
        if (rowService != null && !rowService.UsesNumericTableSuffix)
        {
            var ordered = tables.ToArray();
            Array.Sort(ordered, StringComparer.Ordinal);
            tables = ordered;
        }
        if (timeService == null)
            return await RouteAsync(info, provider, ado, entities, tables, cancellationToken, keyColumns).ConfigureAwait(false);
        var groups = SplitTableHelper.GroupByTable(info, entities, timeService, baseName);
        var result = new Dictionary<string, List<T>>(StringComparer.Ordinal);
        foreach (var group in groups)
        {
            if (rowService == null && !requireExistingKey)
            {
                if (tables.Any(table => string.Equals(table, group.Key, provider.SplitTableNameComparison)))
                    result.Add(group.Key, group.Value);
                continue;
            }
            var candidates = timeService == null ? tables : tables.Where(table => rowService == null
                ? string.Equals(table, group.Key, provider.SplitTableNameComparison)
                : table.StartsWith(group.Key + "_", provider.SplitTableNameComparison)).ToArray();
            var matches = await RouteAsync(info, provider, ado, group.Value, candidates, cancellationToken, keyColumns).ConfigureAwait(false);
            foreach (var match in matches)
                result.Add(match.Key, match.Value);
        }
        return result;
    }

    /// <summary>将输入序号和表序号一起读回，避免把数据库键转换为字符串后再次比较。</summary>
    public static async Task<Dictionary<string, List<T>>> RouteAsync<T>(
        EntityInfo entityInfo,
        IDbProvider dbProvider,
        AdoProvider ado,
        IReadOnlyList<T> entities,
        IReadOnlyList<string> tableNames,
        CancellationToken cancellationToken,
        IReadOnlyList<EntityColumnInfo>? keyColumns = null) where T : class
    {
        var result = new Dictionary<string, List<T>>(StringComparer.Ordinal);
        if (entities.Count == 0 || tableNames.Count == 0)
            return result;
        keyColumns ??= entityInfo.PrimaryKeys;
        if (keyColumns.Count == 0)
            throw new InvalidOperationException($"Entity {entityInfo.EntityType.Name} has no routing key defined.");

        var batchSize = Math.Max(1, Math.Min(900, dbProvider.MaxParametersPerCommand / keyColumns.Count));
        for (var offset = 0; offset < entities.Count; offset += batchSize)
        {
            var count = Math.Min(batchSize, entities.Count - offset);
            var matches = new int[count];
            Array.Fill(matches, -1);
            var parameters = new List<DbParameter>(count * keyColumns.Count);
            var inputs = BuildInputsSql(dbProvider, entities, keyColumns, offset, count, parameters);
            var tableBatchSize = Math.Max(1, Math.Min(dbProvider.MaxUnionAllTerms, 4096 / (count * keyColumns.Count)));
            for (var tableOffset = 0; tableOffset < tableNames.Count;)
            {
                var currentBudget = tableOffset == 0 && tableNames.Count >= 16 && count <= 4
                    ? Math.Max(1, Math.Min(tableBatchSize, dbProvider.InitialSplitLookupTables)) : tableBatchSize;
                var tableEnd = Math.Min(tableNames.Count, tableOffset + currentBudget);
                var sql = new StringBuilder(Math.Min(tableEnd - tableOffset, 100) * 192);
                for (var tableIndex = tableOffset; tableIndex < tableEnd; tableIndex++)
                {
                    if (tableIndex > tableOffset)
                        sql.Append(" UNION ALL ");
                    if (count == 1)
                        sql.Append("SELECT 0 AS route_ordinal, ").Append(tableIndex).Append(" AS route_table WHERE EXISTS (SELECT 1 FROM ");
                    else
                        sql.Append("SELECT i.route_ordinal, ").Append(tableIndex).Append(" AS route_table FROM (")
                            .Append(inputs).Append(") i WHERE EXISTS (SELECT 1 FROM ");
                    dbProvider.AppendQuotedName(sql, tableNames[tableIndex]);
                    sql.Append(" t WHERE ");
                    for (var columnIndex = 0; columnIndex < keyColumns.Count; columnIndex++)
                    {
                        if (columnIndex > 0)
                            sql.Append(" AND ");
                        if (keyColumns[columnIndex].IsNullable)
                        {
                            var left = "t." + dbProvider.QuoteName(keyColumns[columnIndex].ColumnName);
                            var right = count == 1 ? parameters[columnIndex].ParameterName : "i.route_key_" + columnIndex;
                            sql.Append(dbProvider.SqlBuilder.GetNullSafeEqualityExpression(left, right));
                            continue;
                        }
                        sql.Append("t.");
                        dbProvider.AppendQuotedName(sql, keyColumns[columnIndex].ColumnName);
                        sql.Append(" = ");
                        if (count == 1)
                            sql.Append(parameters[columnIndex].ParameterName);
                        else
                            sql.Append("i.route_key_").Append(columnIndex);
                    }
                    sql.Append(')');
                }
                using var reader = await ado.ExecuteReaderAsync(sql.ToString(), parameters.ToArray(), cancellationToken).ConfigureAwait(false);
                while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
                {
                    var ordinal = Convert.ToInt32(reader.GetValue(0));
                    var tableIndex = Convert.ToInt32(reader.GetValue(1));
                    if (matches[ordinal] < 0 || tableIndex < matches[ordinal])
                        matches[ordinal] = tableIndex;
                }
                if (Array.IndexOf(matches, -1) < 0)
                    break;
                tableOffset = tableEnd;
            }
            for (var index = 0; index < count; index++)
            {
                if (matches[index] < 0)
                    continue;
                var tableName = tableNames[matches[index]];
                if (!result.TryGetValue(tableName, out var group))
                    result.Add(tableName, group = new List<T>());
                group.Add(entities[offset + index]);
            }
        }
        return result;
    }

    /// <summary>每个输入只绑定一次参数，在有界的分表联合查询中复用输入关系。</summary>
    private static string BuildInputsSql<T>(IDbProvider provider, IReadOnlyList<T> entities,
        IReadOnlyList<EntityColumnInfo> columns, int offset, int count, List<DbParameter> parameters) where T : class
    {
        var branches = count == 1 ? null : new List<string>(count);
        for (var index = 0; index < count; index++)
        {
            var sql = count == 1 ? null : new StringBuilder();
            sql?.Append("SELECT ").Append(index).Append(" AS route_ordinal");
            for (var columnIndex = 0; columnIndex < columns.Count; columnIndex++)
            {
                var column = columns[columnIndex];
                var value = column.PropertyInfo.GetValueFast(entities[offset + index]);
                var name = $"{provider.ParameterPrefix}route_{index}_{columnIndex}";
                parameters.Add(provider.CreateParameter(name, provider.DbBind.ConvertParameterValue(value, column.PropertyType) ?? DBNull.Value, column));
                sql?.Append(", ").Append(name).Append(" AS route_key_").Append(columnIndex);
            }
            if (sql != null)
                branches!.Add(sql.ToString());
        }
        return branches == null ? string.Empty : SplitTableSqlBuilder.BuildUnion(provider, branches, static branch => branch);
    }
}
