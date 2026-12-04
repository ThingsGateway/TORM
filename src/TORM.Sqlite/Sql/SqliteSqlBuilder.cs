

using System.Text;

namespace TORM;

/// <summary>
/// Sqlite SQL构建器
/// </summary>
public sealed class SqliteSqlBuilder : SqlBuilderBase
{
    /// <inheritdoc/>
    public override bool SupportsJsonValueSet => true;

    /// <summary>SQLite 以 json_each 展开数组，元组每一项保持独立列以避免跨来源匹配。</summary>
    public override string BuildJsonValueSetSql(string parameter, int width = 1)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(parameter);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        var columns = width == 1 ? "value" : string.Join(", ", Enumerable.Range(0, width)
            .Select(index => $"json_extract(value, '$[{index.ToString(System.Globalization.CultureInfo.InvariantCulture)}]')"));
        return $"SELECT {columns} FROM json_each({parameter})";
    }

    /// <summary>SQLite 的 IS 保留列排序规则和索引比较，同时把两个空值视为相同条件键。</summary>
    public override string GetNullSafeEqualityExpression(string left, string right) => $"{left} IS {right}";

    /// <summary>
    /// 构造函数
    /// </summary>
    /// <param name="dbProvider">数据库提供程序</param>
    public SqliteSqlBuilder(IDbProvider dbProvider) : base(dbProvider) { }

    /// <inheritdoc/>
    public override string? GetInsertReturnIdSql(string tableName, string idColumnName)
    {
        return "SELECT last_insert_rowid();";
    }

    /// <inheritdoc/>
    public override bool SupportsUpsert => true;

    /// <inheritdoc/>
    public override string BuildUpsert(EntityInfo entityInfo, IReadOnlyList<EntityColumnInfo> insertColumns, IReadOnlyList<EntityColumnInfo>? updateColumns, IReadOnlyList<EntityColumnInfo>? conflictColumns, int batchCount)
    {
        var sb = new StringBuilder(batchCount * insertColumns.Count * 64);

        sb.Append("INSERT INTO ");
        sb.Append(DbProvider.QuoteName(entityInfo.TableName));
        sb.Append(" (");
        for (int i = 0; i < insertColumns.Count; i++)
        {
            if (i > 0) sb.Append(", ");
            sb.Append(DbProvider.QuoteName(insertColumns[i].ColumnName));
        }
        sb.Append(") VALUES ");

        for (int row = 0; row < batchCount; row++)
        {
            if (row > 0) sb.Append(", ");
            sb.Append('(');
            for (int i = 0; i < insertColumns.Count; i++)
            {
                if (i > 0) sb.Append(", ");
                sb.Append(DbProvider.ParameterPrefix);
                sb.Append(insertColumns[i].ColumnName);
                sb.Append('_');
                sb.Append(row);
            }
            sb.Append(')');
        }

        var conflictCols = conflictColumns ?? entityInfo.PrimaryKeys;
        if (conflictCols.Count > 0)
        {
            sb.Append(" ON CONFLICT (");
            for (int i = 0; i < conflictCols.Count; i++)
            {
                if (i > 0) sb.Append(", ");
                sb.Append(DbProvider.QuoteName(conflictCols[i].ColumnName));
            }
            sb.Append(") DO UPDATE SET ");

            var actualUpdateColumns = updateColumns ?? insertColumns.Where(c => !c.IsPrimaryKey).ToList();
            for (int i = 0; i < actualUpdateColumns.Count; i++)
            {
                if (i > 0) sb.Append(", ");
                var col = actualUpdateColumns[i];
                sb.Append(DbProvider.QuoteName(col.ColumnName));
                sb.Append(" = excluded.");
                sb.Append(DbProvider.QuoteName(col.ColumnName));
            }
        }

        return sb.ToString();
    }

    /// <inheritdoc/>
    public override string GetDateExtractExpression(string quotedColumnSql, string datePart)
    {
        return datePart switch
        {
            "Date" => $"DATE({quotedColumnSql})",
            "Year" => $"CAST(STRFTIME('%Y', {quotedColumnSql}) AS INTEGER)",
            "Month" => $"CAST(STRFTIME('%m', {quotedColumnSql}) AS INTEGER)",
            "Day" => $"CAST(STRFTIME('%d', {quotedColumnSql}) AS INTEGER)",
            "Hour" => $"CAST(STRFTIME('%H', {quotedColumnSql}) AS INTEGER)",
            "Minute" => $"CAST(STRFTIME('%M', {quotedColumnSql}) AS INTEGER)",
            "Second" => $"CAST(STRFTIME('%S', {quotedColumnSql}) AS INTEGER)",
            _ => throw new NotSupportedException($"Unsupported DateTime property: {datePart}")
        };
    }

    /// <inheritdoc/>
    public override string GetTimeBucketIndexExpression(string quotedColumnSql, string originParameterSql, string bucketMillisecondsParameterSql)
    {
        return $"CAST((((CAST(strftime('%s', {quotedColumnSql}) AS INTEGER) - CAST(strftime('%s', {originParameterSql}) AS INTEGER)) * 1000) + CAST(substr(strftime('%f', {quotedColumnSql}), 4, 3) AS INTEGER) - CAST(substr(strftime('%f', {originParameterSql}), 4, 3) AS INTEGER)) / {bucketMillisecondsParameterSql} AS INTEGER)";
    }
}
