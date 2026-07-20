//------------------------------------------------------------------------------
//  此代码版权声明为全文件覆盖，如有原作者特别声明，会在下方手动补充
//  此代码版权（除特别声明外的代码）归作者本人Diego所有
//  源代码使用协议遵循本仓库的开源协议及附加协议
//  Gitee源代码仓库：https://gitee.com/diego2098/ThingsGateway
//  Github源代码仓库：https://github.com/kimdiego2098/ThingsGateway
//  使用文档：https://runtime.thingsgateway.cn/
//  QQ群：605534569
//------------------------------------------------------------------------------

using System.Text;

namespace TORM;

/// <summary>
/// SqlServer SQL构建器
/// </summary>
public sealed class SqlServerSqlBuilder : SqlBuilderBase
{
    /// <summary>
    /// 构造函数
    /// </summary>
    /// <param name="dbProvider">数据库提供程序</param>
    public SqlServerSqlBuilder(IDbProvider dbProvider) : base(dbProvider)
    {
        IsInsertReturnIdInline = true;
    }

    /// <inheritdoc/>
    public override void AppendPageSql(StringBuilder sb, int? take, int? skip, string? orderByClause)
    {
        if (string.IsNullOrEmpty(orderByClause))
        {
            sb.Append(" ORDER BY (SELECT NULL)");
        }
        else
        {
            sb.Append(" ORDER BY ");
            sb.Append(orderByClause);
        }
        sb.Append($" OFFSET {skip ?? 0} ROWS");
        if (take.HasValue)
        {
            sb.Append($" FETCH NEXT {take.Value} ROWS ONLY");
        }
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
