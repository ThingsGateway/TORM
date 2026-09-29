

using System.Text;

namespace TORM;

/// <summary>
/// PostgreSql SQL构建器
/// </summary>
public sealed class PostgreSqlSqlBuilder : SqlBuilderBase
{
    /// <summary>
    /// 构造函数
    /// </summary>
    /// <param name="dbProvider">数据库提供程序</param>
    public PostgreSqlSqlBuilder(IDbProvider dbProvider) : base(dbProvider)
    {
        IsInsertReturnIdInline = true;
    }

    /// <inheritdoc/>
    public override string? GetInsertReturnIdSql(string tableName, string idColumnName)
    {
        return $"RETURNING \"{idColumnName}\"";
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
                sb.Append(" = EXCLUDED.");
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
            "Year" => $"EXTRACT(YEAR FROM {quotedColumnSql})",
            "Month" => $"EXTRACT(MONTH FROM {quotedColumnSql})",
            "Day" => $"EXTRACT(DAY FROM {quotedColumnSql})",
            "Hour" => $"EXTRACT(HOUR FROM {quotedColumnSql})",
            "Minute" => $"EXTRACT(MINUTE FROM {quotedColumnSql})",
            "Second" => $"EXTRACT(SECOND FROM {quotedColumnSql})",
            _ => throw new NotSupportedException($"Unsupported DateTime property: {datePart}")
        };
    }

    /// <inheritdoc/>
    public override string GetTimeBucketIndexExpression(string quotedColumnSql, string originParameterSql, string bucketMillisecondsParameterSql)
    {
        return $"FLOOR(EXTRACT(EPOCH FROM ({quotedColumnSql} - {originParameterSql})) * 1000 / {bucketMillisecondsParameterSql})::bigint";
    }

    /// <inheritdoc/>
    public override string GetBooleanToIntegerExpression(string quotedColumnSql)
    {
        return $"CASE WHEN {quotedColumnSql} THEN 1 ELSE 0 END";
    }
}
