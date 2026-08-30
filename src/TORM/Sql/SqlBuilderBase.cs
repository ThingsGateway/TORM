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
/// SQL构建器基类，提供通用SQL构建逻辑
/// </summary>
public abstract class SqlBuilderBase : ISqlBuilder
{
    /// <inheritdoc/>
    public virtual string LikeEscapeClause => " ESCAPE '\\'";

    /// <summary>
    /// 数据库提供程序
    /// </summary>
    protected IDbProvider DbProvider { get; }

    /// <summary>
    /// 构造函数
    /// </summary>
    /// <param name="dbProvider">数据库提供程序</param>
    protected SqlBuilderBase(IDbProvider dbProvider)
    {
        DbProvider = dbProvider;
    }

    /// <inheritdoc/>
    public virtual string BuildInsert(EntityInfo entityInfo, IReadOnlyList<EntityColumnInfo> insertColumns, bool? isInline = null)
    {
        var useInline = isInline ?? IsInsertReturnIdInline;
        using var builder = new ValueStringBuilder();
        builder.Append("INSERT INTO ");
        builder.Append(DbProvider.QuoteName(entityInfo.TableName));
        builder.Append(" (");
        for (int i = 0; i < insertColumns.Count; i++)
        {
            if (i > 0) builder.Append(", ");
            builder.Append(DbProvider.QuoteName(insertColumns[i].ColumnName));
        }
        builder.Append(") VALUES (");
        for (int i = 0; i < insertColumns.Count; i++)
        {
            if (i > 0) builder.Append(", ");
            builder.Append(DbProvider.ParameterPrefix);
            builder.Append(insertColumns[i].ColumnName);
        }
        builder.Append(") ");
        if (useInline)
        {
            var identityColumn = entityInfo.Columns.FirstOrDefault(c => c.IsIdentity);
            if (identityColumn != null)
            {
                builder.Append(GetInsertReturnIdSql(entityInfo.TableName, identityColumn.ColumnName));
            }
        }
        return builder.ToString();
    }

    /// <inheritdoc/>
    public virtual string BuildDelete(EntityInfo entityInfo, IReadOnlyList<EntityColumnInfo> whereColumns, string? paramPrefix)
    {
        var builder = new StringBuilder(1024);
        builder.Append("DELETE FROM ");
        builder.Append(DbProvider.QuoteName(entityInfo.TableName));
        if (whereColumns.Count > 0)
        {
            builder.Append(" WHERE ");
            AppendWhereClause(builder, whereColumns, paramPrefix);
        }
        return builder.ToString();
    }
    /// <summary>
    /// 构建批量删除 SQL(IN/AND)
    /// </summary>
    public virtual string BuildbBulkDelete(EntityInfo entityInfo, IReadOnlyList<EntityColumnInfo> primaryKeys, int entityCount)
    {

        if (primaryKeys.Count == 0)
            throw new InvalidOperationException($"Entity {entityInfo.EntityType.Name} has no primary key defined");

        var builder = new StringBuilder(64 * entityCount);
        builder.Append("DELETE FROM ");
        builder.Append(DbProvider.QuoteName(entityInfo.TableName));
        builder.Append(" WHERE ");

        if (primaryKeys.Count == 1)
        {
            var pk = primaryKeys[0];
            builder.Append(DbProvider.QuoteName(pk.ColumnName));
            builder.Append(" IN (");
            for (int i = 0; i < entityCount; i++)
            {
                if (i > 0) builder.Append(", ");
                builder.Append(DbProvider.ParameterPrefix);
                builder.Append(pk.ColumnName);
                builder.Append('_');
                builder.Append(i);
            }
            builder.Append(')');
        }
        else
        {
            for (int i = 0; i < entityCount; i++)
            {
                if (i > 0) builder.Append(" OR ");
                builder.Append('(');
                for (int j = 0; j < primaryKeys.Count; j++)
                {
                    if (j > 0) builder.Append(" AND ");
                    var pk = primaryKeys[j];
                    builder.Append(DbProvider.QuoteName(pk.ColumnName));
                    builder.Append('=');
                    builder.Append(DbProvider.ParameterPrefix);
                    builder.Append(pk.ColumnName);
                    builder.Append('_');
                    builder.Append(i);
                }
                builder.Append(')');
            }
        }

        return builder.ToString();
    }


    /// <inheritdoc/>
    public virtual string BuildUpdate(EntityInfo entityInfo, IReadOnlyList<EntityColumnInfo> updateColumns, IReadOnlyList<EntityColumnInfo> whereColumns, string? paramPrefix)
    {
        var builder = new StringBuilder(updateColumns.Count * Math.Max(whereColumns.Count, 1) * 64);
        builder.Append(BuildUpdateSet(entityInfo, updateColumns, paramPrefix));
        if (whereColumns.Count > 0)
        {
            builder.Append(" WHERE ");
            AppendWhereClause(builder, whereColumns, paramPrefix);
        }
        return builder.ToString();
    }


    /// <inheritdoc/>
    public virtual string BuildUpdateSet(EntityInfo entityInfo, IReadOnlyList<EntityColumnInfo> updateColumns, string? paramPrefix)
    {
        using var builder = new ValueStringBuilder();
        builder.Append("UPDATE ");
        builder.Append(DbProvider.QuoteName(entityInfo.TableName));
        builder.Append(" SET ");
        for (int i = 0; i < updateColumns.Count; i++)
        {
            if (i > 0) builder.Append(", ");
            builder.Append(DbProvider.QuoteName(updateColumns[i].ColumnName));
            builder.Append(" = ");
            builder.Append(DbProvider.ParameterPrefix);
            if (paramPrefix != null)
                builder.Append(paramPrefix);
            builder.Append(updateColumns[i].ColumnName);
        }
        return builder.ToString();
    }

    /// <inheritdoc/>
    public virtual string BuildSelect(EntityInfo entityInfo, IReadOnlyList<EntityColumnInfo>? selectColumns = null)
    {
        var columns = selectColumns ?? entityInfo.Columns;
        using var builder = new ValueStringBuilder();
        builder.Append("SELECT ");
        for (int i = 0; i < columns.Count; i++)
        {
            if (i > 0) builder.Append(", ");
            builder.Append(DbProvider.QuoteName(columns[i].ColumnName));
        }
        builder.Append(" FROM ");
        builder.Append(DbProvider.QuoteName(entityInfo.TableName));
        return builder.ToString();
    }

    /// <inheritdoc/>
    public virtual void AppendPageSql(StringBuilder builder, int? take, int? skip, string? orderByClause)
    {
        if (!string.IsNullOrEmpty(orderByClause))
        {
            builder.Append(" ORDER BY ");
            builder.Append(orderByClause);
        }
        if (take.HasValue)
        {
            builder.Append($" LIMIT {take.Value}");
        }
        else if (skip.HasValue)
        {
            builder.Append($" LIMIT {int.MaxValue}");
        }
        if (skip.HasValue)
        {
            builder.Append($" OFFSET {skip.Value}");
        }
    }

    /// <inheritdoc/>
    public abstract string? GetInsertReturnIdSql(string tableName, string idColumnName);

    /// <inheritdoc/>
    public virtual bool IsInsertReturnIdInline { get; set; }

    /// <inheritdoc/>
    public virtual string BuildBulkInsert(EntityInfo entityInfo, IReadOnlyList<EntityColumnInfo> insertColumns, int batchCount, bool? isInline = null)
    {
        var useInline = isInline ?? IsInsertReturnIdInline;
        var builder = new StringBuilder(batchCount * insertColumns.Count * 64);
        builder.Append("INSERT INTO ");
        builder.Append(DbProvider.QuoteName(entityInfo.TableName));
        builder.Append(" (");
        for (int i = 0; i < insertColumns.Count; i++)
        {
            if (i > 0) builder.Append(", ");
            builder.Append(DbProvider.QuoteName(insertColumns[i].ColumnName));
        }
        builder.Append(") VALUES ");
        for (int row = 0; row < batchCount; row++)
        {
            if (row > 0) builder.Append(", ");
            builder.Append('(');
            for (int i = 0; i < insertColumns.Count; i++)
            {
                if (i > 0) builder.Append(", ");
                builder.Append(DbProvider.ParameterPrefix);
                builder.Append(insertColumns[i].ColumnName);
                builder.Append('_');
                builder.Append(row);
            }
            builder.Append(") ");
        }

        if (useInline)
        {
            var identityColumn = entityInfo.Columns.FirstOrDefault(c => c.IsIdentity);
            if (identityColumn != null)
            {
                builder.Append(GetInsertReturnIdSql(entityInfo.TableName, identityColumn.ColumnName));
            }
        }
        return builder.ToString();
    }


    /// <inheritdoc/>
    protected void AppendWhereClause(StringBuilder builder, IReadOnlyList<EntityColumnInfo> whereColumns, string? paramPrefix)
    {
        for (int i = 0; i < whereColumns.Count; i++)
        {
            if (i > 0) builder.Append(" AND ");
            builder.Append(DbProvider.QuoteName(whereColumns[i].ColumnName));
            builder.Append(" = ");
            builder.Append(DbProvider.ParameterPrefix);
            builder.Append("w_");
            if (paramPrefix != null)
                builder.Append(paramPrefix);
            builder.Append(whereColumns[i].ColumnName);
        }
    }

    /// <inheritdoc/>
    public virtual bool SupportsUpsert => false;

    /// <inheritdoc/>
    public virtual string BuildUpsert(EntityInfo entityInfo, IReadOnlyList<EntityColumnInfo> insertColumns, IReadOnlyList<EntityColumnInfo>? updateColumns, IReadOnlyList<EntityColumnInfo>? conflictColumns, int batchCount)
    {
        throw new NotSupportedException($"Database {DbProvider.DatabaseType} does not support native UPSERT syntax");
    }

    /// <inheritdoc/>
    public virtual string GetDateExtractExpression(string quotedColumnSql, string datePart)
    {
        return datePart switch
        {
            "Date" => $"DATE({quotedColumnSql})",
            "Year" => $"YEAR({quotedColumnSql})",
            "Month" => $"MONTH({quotedColumnSql})",
            "Day" => $"DAY({quotedColumnSql})",
            "Hour" => $"HOUR({quotedColumnSql})",
            "Minute" => $"MINUTE({quotedColumnSql})",
            "Second" => $"SECOND({quotedColumnSql})",
            _ => throw new NotSupportedException($"Unsupported DateTime property: {datePart}")
        };
    }

    /// <inheritdoc/>
    public virtual string GetStringLengthExpression(string quotedColumnSql)
    {
        return $"LENGTH({quotedColumnSql})";
    }

    /// <inheritdoc/>
    public virtual string GetSubstringExpression(string quotedColumnSql, int startIndex, int length)
    {
        var lengthPart = length >= 0 ? $", {length}" : "";
        return $"SUBSTR({quotedColumnSql}, {startIndex}{lengthPart})";
    }

    /// <inheritdoc/>
    public virtual string GetIntegerDivideExpression(string leftSql, string rightSql)
    {
        return $"{leftSql} / {rightSql}";
    }

    /// <inheritdoc/>
    public virtual string GetTimeBucketIndexExpression(string quotedColumnSql, string originParameterSql, string bucketMillisecondsParameterSql)
    {
        throw new NotSupportedException($"Database {DbProvider.DatabaseType} does not support time bucket queries");
    }

    /// <inheritdoc/>
    public virtual string GetBooleanToIntegerExpression(string quotedColumnSql)
    {
        return $"CASE WHEN {quotedColumnSql} = 1 THEN 1 ELSE 0 END";
    }
}
