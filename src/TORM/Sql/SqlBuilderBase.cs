

using System.Text;

namespace TORM;

/// <summary>
/// SQL构建器基类，提供通用SQL构建逻辑
/// </summary>
public abstract class SqlBuilderBase : SelectSqlBuilder
{
    /// <summary>获取 LIKE 模式使用的转义子句，由数据库方言覆盖。</summary>
    public virtual string LikeEscapeClause => " ESCAPE '\\'";

    /// <summary>转义 LIKE 的转义符与通配符，使参数中的文本保持字面匹配语义。</summary>
    public virtual string EscapeLikePattern(string value)
        => value.Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("%", "\\%", StringComparison.Ordinal)
            .Replace("_", "\\_", StringComparison.Ordinal);

    /// <summary>方言能否把单个 JSON 参数展开为数据库值集合，以避开大量标量参数。</summary>
    public virtual bool SupportsJsonValueSet => false;

    /// <summary>生成 JSON 数组的标量或元组行查询，供调用方构造 IN 等业务条件。</summary>
    public virtual string BuildJsonValueSetSql(string parameter, int width = 1)
        => throw new NotSupportedException("JSON value sets are not supported by this SQL dialect.");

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

    /// <summary>构建 INSERT 语句。</summary>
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

    /// <summary>构建 DELETE 语句。</summary>
    public virtual string BuildDelete(EntityInfo entityInfo, IReadOnlyList<EntityColumnInfo> whereColumns, string? paramPrefix)
    {
        var builder = new ValueStringBuilder(stackalloc char[256]);
        try
        {
            builder.Append("DELETE FROM ");
            builder.Append(DbProvider.QuoteName(entityInfo.TableName));
            if (whereColumns.Count > 0)
            {
                builder.Append(" WHERE ");
                AppendWhereClause(ref builder, whereColumns, paramPrefix);
            }
            return builder.ToString();
        }
        finally
        {
            builder.Dispose();
        }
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


    /// <summary>构建包含更新列和条件列的 UPDATE 语句。</summary>
    public virtual string BuildUpdate(EntityInfo entityInfo, IReadOnlyList<EntityColumnInfo> updateColumns, IReadOnlyList<EntityColumnInfo> whereColumns, string? paramPrefix)
    {
        var builder = new ValueStringBuilder(stackalloc char[256]);
        try
        {
            builder.Append(BuildUpdateSet(entityInfo, updateColumns, paramPrefix));
            if (whereColumns.Count > 0)
            {
                builder.Append(" WHERE ");
                AppendWhereClause(ref builder, whereColumns, paramPrefix);
            }
            return builder.ToString();
        }
        finally
        {
            builder.Dispose();
        }
    }


    /// <summary>构建不含 WHERE 的 UPDATE SET 子句，用于自定义筛选条件。</summary>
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

    /// <summary>SELECT 主体直接写入最终查询缓冲，不物化列名和主体的中间字符串。</summary>
    public virtual void AppendSelectSql(StringBuilder builder, EntityInfo entityInfo, IReadOnlyList<EntityColumnInfo>? selectColumns = null)
    {
        var columns = selectColumns ?? entityInfo.Columns;
        builder.Append("SELECT ");
        for (int i = 0; i < columns.Count; i++)
        {
            if (i > 0) builder.Append(", ");
            DbProvider.AppendQuotedName(builder, columns[i].ColumnName);
        }
        builder.Append(" FROM ");
        DbProvider.AppendQuotedName(builder, entityInfo.TableName);
    }

    /// <summary>保留现有整数分页入口，由具体方言的分页重写处理语法。</summary>
    public override void AppendPageSql(StringBuilder builder, int? take, int? skip, string? orderByClause)
        => base.AppendPageSql(builder, take, skip, orderByClause);

    /// <summary>将关系库查询包裹为派生表后追加参数化分页，已包裹的列查询直接分页。</summary>
    public virtual string BuildPagedQuery(string query, string takeParameter, string skipParameter, bool wrappedAndOrdered = false, string alias = "query_source")
    {
        var source = TrimQuery(query);
        var builder = new StringBuilder(wrappedAndOrdered ? source : $"SELECT * FROM ({source}) AS {alias}");
        AppendPagingSql(builder, takeParameter, skipParameter, null, wrappedAndOrdered);
        return builder.ToString();
    }

    /// <summary>在派生表外应用已验证的筛选和排序表达式，特殊查询结构由具体方言处理。</summary>
    public virtual string BuildColumnQuery(string query, string alias, string? predicate, string? orderBy)
        => $"SELECT * FROM ({TrimQuery(query)}) AS {alias}{(string.IsNullOrEmpty(predicate) ? string.Empty : $" WHERE {predicate}")}{(string.IsNullOrEmpty(orderBy) ? string.Empty : $" ORDER BY {orderBy}")}";

    /// <summary>获取插入后返回自增标识的 SQL 片段，不支持时返回空值。</summary>
    public abstract string? GetInsertReturnIdSql(string tableName, string idColumnName);

    /// <summary>返回自增标识的 SQL 是否内联到 INSERT，例如 PostgreSQL 的 RETURNING。</summary>
    public virtual bool IsInsertReturnIdInline { get; set; }

    /// <summary>构建多行 VALUES 的批量 INSERT，按行号生成参数前缀。</summary>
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


    /// <summary>向已有 SQL 缓冲追加条件键比较，可空列使用方言定义的空值等价判断。</summary>
    protected void AppendWhereClause(ref ValueStringBuilder builder, IReadOnlyList<EntityColumnInfo> whereColumns, string? paramPrefix)
    {
        for (int i = 0; i < whereColumns.Count; i++)
        {
            if (i > 0) builder.Append(" AND ");
            if (whereColumns[i].IsNullable)
            {
                var parameter = DbProvider.ParameterPrefix + "w_" + paramPrefix + whereColumns[i].ColumnName;
                builder.Append(GetNullSafeEqualityExpression(DbProvider.QuoteName(whereColumns[i].ColumnName), parameter));
                continue;
            }
            builder.Append(DbProvider.QuoteName(whereColumns[i].ColumnName));
            builder.Append(" = ");
            builder.Append(DbProvider.ParameterPrefix);
            builder.Append("w_");
            if (paramPrefix != null)
                builder.Append(paramPrefix);
            builder.Append(whereColumns[i].ColumnName);
        }
    }

    /// <summary>通用条件键比较保留数据库排序规则，并使两个空值匹配；非空主键仍沿用直接等号。</summary>
    public virtual string GetNullSafeEqualityExpression(string left, string right)
        => $"({left} = {right} OR ({left} IS NULL AND {right} IS NULL))";

    /// <summary>无物理表时仍按映射声明空列类型，防止强类型数据库把数值列推断为文本或未定类型。</summary>
    public virtual string GetEmptyColumnExpression(EntityColumnInfo column)
    {
        var type = column.ColumnDataType != null ? DbProvider.DbBind.ResolveColumnDataType(column.ColumnDataType)
            : column.IsJson ? DbProvider.DbBind.GetJsonDbTypeName() : DbProvider.DbBind.GetDbTypeName(column.PropertyType);
        return $"CAST(NULL AS {type})";
    }

    /// <summary>是否支持数据库原生 UPSERT 语法。</summary>
    public virtual bool SupportsUpsert => false;

    /// <summary>构建插入或更新 SQL，具体数据库负责冲突匹配和批量语法。</summary>
    /// <param name="entityInfo">实体信息。</param>
    /// <param name="insertColumns">插入列。</param>
    /// <param name="updateColumns">冲突时更新的列，空值表示所有非主键列。</param>
    /// <param name="conflictColumns">冲突检测列，空值表示主键。</param>
    /// <param name="batchCount">批量数量。</param>
    /// <returns>数据库方言对应的 UPSERT 语句。</returns>
    public virtual string BuildUpsert(EntityInfo entityInfo, IReadOnlyList<EntityColumnInfo> insertColumns, IReadOnlyList<EntityColumnInfo>? updateColumns, IReadOnlyList<EntityColumnInfo>? conflictColumns, int batchCount)
    {
        throw new NotSupportedException($"Database {DbProvider.DatabaseType} does not support native UPSERT syntax");
    }

    /// <summary>获取日期部分提取表达式。</summary>
    /// <param name="quotedColumnSql">已引用的列名 SQL。</param>
    /// <param name="datePart">日期部分：Date、Year、Month、Day、Hour、Minute 或 Second。</param>
    /// <returns>数据库方言对应的日期提取表达式。</returns>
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

    /// <summary>获取字符串长度表达式。</summary>
    /// <param name="quotedColumnSql">已引用的列名 SQL。</param>
    /// <returns>数据库方言对应的字符串长度表达式。</returns>
    public virtual string GetStringLengthExpression(string quotedColumnSql)
    {
        return $"LENGTH({quotedColumnSql})";
    }

    /// <summary>获取子字符串截取表达式。</summary>
    /// <param name="quotedColumnSql">已引用的列名 SQL。</param>
    /// <param name="startIndex">从 C# 零基转换后的 SQL 一基起点。</param>
    /// <param name="length">截取长度，负一表示不指定。</param>
    /// <returns>数据库方言对应的截取表达式。</returns>
    public virtual string GetSubstringExpression(string quotedColumnSql, int startIndex, int length)
    {
        var lengthPart = length >= 0 ? $", {length}" : "";
        return $"SUBSTR({quotedColumnSql}, {startIndex}{lengthPart})";
    }

    /// <summary>获取整数除法表达式。</summary>
    /// <param name="leftSql">左侧 SQL 表达式。</param>
    /// <param name="rightSql">右侧 SQL 表达式。</param>
    /// <returns>数据库方言对应的整数除法表达式。</returns>
    public virtual string GetIntegerDivideExpression(string leftSql, string rightSql)
    {
        return $"{leftSql} / {rightSql}";
    }

    /// <summary>按指定起点和毫秒宽度计算零基时间桶编号。</summary>
    /// <param name="quotedColumnSql">已引用的时间列。</param>
    /// <param name="originParameterSql">查询起点参数。</param>
    /// <param name="bucketMillisecondsParameterSql">桶宽毫秒参数。</param>
    /// <returns>数据库方言对应的整数桶编号表达式。</returns>
    public virtual string GetTimeBucketIndexExpression(string quotedColumnSql, string originParameterSql, string bucketMillisecondsParameterSql)
    {
        throw new NotSupportedException($"Database {DbProvider.DatabaseType} does not support time bucket queries");
    }

    /// <summary>获取把布尔列转换为零或一的表达式。</summary>
    /// <param name="quotedColumnSql">已引用的布尔列。</param>
    /// <returns>数据库方言对应的整数状态表达式。</returns>
    public virtual string GetBooleanToIntegerExpression(string quotedColumnSql)
    {
        return $"CASE WHEN {quotedColumnSql} = 1 THEN 1 ELSE 0 END";
    }
}
