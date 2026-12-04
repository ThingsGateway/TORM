using System.Globalization;
using System.Text;

namespace TORM;

/// <summary>
/// SqlServer SQL构建器
/// </summary>
public sealed class SqlServerSqlBuilder : SqlBuilderBase
{
    /// <summary>SQL Server 的左方括号也会开启通配字符集，必须按字面量转义。</summary>
    public override string EscapeLikePattern(string value)
        => base.EscapeLikePattern(value).Replace("[", "\\[", StringComparison.Ordinal);

    /// <summary>
    /// 构造函数
    /// </summary>
    /// <param name="dbProvider">数据库提供程序</param>
    public SqlServerSqlBuilder(IDbProvider dbProvider) : base(dbProvider)
    {
        IsInsertReturnIdInline = true;
    }

    /// <inheritdoc/>
    public override void AppendPageSql(StringBuilder builder, int? take, int? skip, string? orderByClause)
        => base.AppendPageSql(builder, take, skip, orderByClause);

    /// <inheritdoc/>
    public override void AppendPagingSql(StringBuilder sb, string? take, string? skip, string? orderByClause, bool alreadyOrdered)
    {
        if (!alreadyOrdered && string.IsNullOrEmpty(orderByClause))
        {
            sb.Append(" ORDER BY (SELECT NULL)");
        }
        else if (!string.IsNullOrEmpty(orderByClause))
        {
            sb.Append(" ORDER BY ");
            sb.Append(orderByClause);
        }
        sb.Append($" OFFSET {skip ?? "0"} ROWS");
        if (take is not null)
        {
            sb.Append($" FETCH NEXT {take} ROWS ONLY");
        }
    }

    /// <summary>数值分页复用参数分页的结构处理，不能绕过排序、CTE 与 TOP 的方言约束。</summary>
    public override string BuildPagedQuery(string query, long take, long skip)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(take);
        ArgumentOutOfRangeException.ThrowIfNegative(skip);
        return BuildPagedQuery(query, take.ToString(CultureInfo.InvariantCulture), skip.ToString(CultureInfo.InvariantCulture));
    }

    /// <summary>顶层排序或 CTE 直接分页；TOP 保留在内层，避免与同层 OFFSET 冲突。</summary>
    public override string BuildPagedQuery(string query, string takeParameter, string skipParameter, bool wrappedAndOrdered = false, string alias = "query_source")
    {
        var source = TrimQuery(query);
        if (!wrappedAndOrdered && SqlTextScanner.FindTopLevelToken(source, "TOP", DbProvider.DbBind.GetSqlLiteralOrCommentEnd) >= 0)
            source = BuildColumnQuery(source, alias, null, null);
        var ordered = wrappedAndOrdered || SqlTextScanner.HasTopLevelOrderBy(source, DbProvider.DbBind.GetSqlLiteralOrCommentEnd);
        var with = SqlTextScanner.FindTopLevelToken(source, "WITH", DbProvider.DbBind.GetSqlLiteralOrCommentEnd);
        var select = SqlTextScanner.FindTopLevelToken(source, "SELECT", DbProvider.DbBind.GetSqlLiteralOrCommentEnd);
        var direct = ordered || with >= 0 && with < select;
        var builder = new StringBuilder(direct ? source : $"SELECT * FROM ({source}) AS {alias}");
        AppendPagingSql(builder, takeParameter, skipParameter, ordered ? null : "(SELECT 1)", ordered);
        return builder.ToString();
    }

    /// <summary>把 CTE 留在最外层，原排序进入派生表时按需补充 OFFSET，避免改变筛选前的 TOP 语义。</summary>
    public override string BuildColumnQuery(string query, string alias, string? predicate, string? orderBy)
    {
        var source = TrimQuery(query);
        var select = SqlTextScanner.FindTopLevelToken(source, "SELECT", DbProvider.DbBind.GetSqlLiteralOrCommentEnd);
        if (select < 0)
            throw new ArgumentException("SQL Server query must contain a top-level SELECT.", nameof(query));
        var prefix = source[..select];
        source = source[select..];
        if (SqlTextScanner.HasTopLevelOrderBy(source, DbProvider.DbBind.GetSqlLiteralOrCommentEnd)
            && SqlTextScanner.FindTopLevelToken(source, "OFFSET", DbProvider.DbBind.GetSqlLiteralOrCommentEnd) < 0
            && SqlTextScanner.FindTopLevelToken(source, "TOP", DbProvider.DbBind.GetSqlLiteralOrCommentEnd) < 0)
            source += " OFFSET 0 ROWS";
        return $"{prefix}SELECT * FROM ({source}) AS {alias}{(string.IsNullOrEmpty(predicate) ? string.Empty : $" WHERE {predicate}")} ORDER BY {(string.IsNullOrEmpty(orderBy) ? "(SELECT 1)" : orderBy)}";
    }

    /// <inheritdoc/>
    public override string? GetInsertReturnIdSql(string tableName, string idColumnName)
    {
        return "SELECT SCOPE_IDENTITY();";
    }

    /// <inheritdoc/>
    public override bool SupportsUpsert => true;

    /// <inheritdoc/>
    public override string BuildUpsert(EntityInfo entityInfo, IReadOnlyList<EntityColumnInfo> insertColumns, IReadOnlyList<EntityColumnInfo>? updateColumns, IReadOnlyList<EntityColumnInfo>? conflictColumns, int batchCount)
    {
        var sb = new StringBuilder(batchCount * insertColumns.Count * 128);
        var conflictCols = conflictColumns ?? entityInfo.PrimaryKeys;

        sb.Append("MERGE INTO ");
        sb.Append(DbProvider.QuoteName(entityInfo.TableName));
        sb.Append(" AS target USING (VALUES ");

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

        sb.Append(") AS source (");
        for (int i = 0; i < insertColumns.Count; i++)
        {
            if (i > 0) sb.Append(", ");
            sb.Append(DbProvider.QuoteName(insertColumns[i].ColumnName));
        }
        sb.Append(") ON ");

        for (int i = 0; i < conflictCols.Count; i++)
        {
            if (i > 0) sb.Append(" AND ");
            sb.Append("target.");
            sb.Append(DbProvider.QuoteName(conflictCols[i].ColumnName));
            sb.Append(" = source.");
            sb.Append(DbProvider.QuoteName(conflictCols[i].ColumnName));
        }

        var actualUpdateColumns = updateColumns ?? insertColumns.Where(c => !c.IsPrimaryKey).ToList();
        if (actualUpdateColumns.Count > 0)
        {
            sb.Append(" WHEN MATCHED THEN UPDATE SET ");
            for (int i = 0; i < actualUpdateColumns.Count; i++)
            {
                if (i > 0) sb.Append(", ");
                var col = actualUpdateColumns[i];
                sb.Append("target.");
                sb.Append(DbProvider.QuoteName(col.ColumnName));
                sb.Append(" = source.");
                sb.Append(DbProvider.QuoteName(col.ColumnName));
            }
        }

        sb.Append(" WHEN NOT MATCHED THEN INSERT (");
        for (int i = 0; i < insertColumns.Count; i++)
        {
            if (i > 0) sb.Append(", ");
            sb.Append(DbProvider.QuoteName(insertColumns[i].ColumnName));
        }
        sb.Append(") VALUES (");
        for (int i = 0; i < insertColumns.Count; i++)
        {
            if (i > 0) sb.Append(", ");
            sb.Append("source.");
            sb.Append(DbProvider.QuoteName(insertColumns[i].ColumnName));
        }
        sb.Append(");");

        return sb.ToString();
    }

    /// <inheritdoc/>
    public override string GetDateExtractExpression(string quotedColumnSql, string datePart)
    {
        return datePart switch
        {
            "Date" => $"CAST({quotedColumnSql} AS DATE)",
            "Year" => $"DATEPART(YEAR, {quotedColumnSql})",
            "Month" => $"DATEPART(MONTH, {quotedColumnSql})",
            "Day" => $"DATEPART(DAY, {quotedColumnSql})",
            "Hour" => $"DATEPART(HOUR, {quotedColumnSql})",
            "Minute" => $"DATEPART(MINUTE, {quotedColumnSql})",
            "Second" => $"DATEPART(SECOND, {quotedColumnSql})",
            _ => throw new NotSupportedException($"Unsupported DateTime property: {datePart}")
        };
    }

    /// <inheritdoc/>
    public override string GetStringLengthExpression(string quotedColumnSql)
    {
        return $"LEN({quotedColumnSql})";
    }

    /// <inheritdoc/>
    public override string GetSubstringExpression(string quotedColumnSql, int startIndex, int length)
    {
        var lengthPart = length >= 0 ? $", {length}" : "";
        return $"SUBSTRING({quotedColumnSql}, {startIndex}{lengthPart})";
    }

    /// <inheritdoc/>
    public override string GetTimeBucketIndexExpression(string quotedColumnSql, string originParameterSql, string bucketMillisecondsParameterSql)
    {
        return $"DATEDIFF_BIG(MILLISECOND, {originParameterSql}, {quotedColumnSql}) / {bucketMillisecondsParameterSql}";
    }
}
