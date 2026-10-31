

using System.Text;

namespace TORM;

/// <summary>
/// MySql SQL构建器
/// </summary>
public sealed class MySqlSqlBuilder : SqlBuilderBase
{
    /// <summary>使用 MySQL 可空等值运算符，避免自定义条件键含空值时丢失匹配及普通索引能力。</summary>
    public override string GetNullSafeEqualityExpression(string left, string right) => $"{left} <=> {right}";

    /// <summary>MySQL 的空值可参与聚合，直接使用 NULL 避免把列定义类型误用为受限的 CAST 目标类型。</summary>
    public override string GetEmptyColumnExpression(EntityColumnInfo column) => "NULL";

    /// <inheritdoc/>
    public override string LikeEscapeClause => " ESCAPE '\\\\'";

    /// <summary>
    /// 构造函数
    /// </summary>
    /// <param name="dbProvider">数据库提供程序</param>
    public MySqlSqlBuilder(IDbProvider dbProvider) : base(dbProvider) { }

    /// <inheritdoc/>
    public override string? GetInsertReturnIdSql(string tableName, string idColumnName)
    {
        return "SELECT LAST_INSERT_ID();";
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

        var actualUpdateColumns = updateColumns ?? insertColumns.Where(c => !c.IsPrimaryKey).ToList();
        if (actualUpdateColumns.Count > 0)
        {
            sb.Append(" ON DUPLICATE KEY UPDATE ");
            for (int i = 0; i < actualUpdateColumns.Count; i++)
            {
                if (i > 0) sb.Append(", ");
                var col = actualUpdateColumns[i];
                sb.Append(DbProvider.QuoteName(col.ColumnName));
                sb.Append(" = VALUES(");
                sb.Append(DbProvider.QuoteName(col.ColumnName));
                sb.Append(')');
            }
        }

        return sb.ToString();
    }

    /// <inheritdoc/>
    public override string GetIntegerDivideExpression(string leftSql, string rightSql)
    {
        return $"{leftSql} DIV {rightSql}";
    }

    /// <inheritdoc/>
    public override string GetTimeBucketIndexExpression(string quotedColumnSql, string originParameterSql, string bucketMillisecondsParameterSql)
    {
        return $"TIMESTAMPDIFF(MICROSECOND, {originParameterSql}, {quotedColumnSql}) DIV ({bucketMillisecondsParameterSql} * 1000)";
    }
}
