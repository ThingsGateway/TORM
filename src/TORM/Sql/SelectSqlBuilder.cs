using System.Globalization;
using System.Text;

namespace TORM;

/// <summary>关系型与原生 SQL 共用的查询分页语法，不依赖连接或实体映射。</summary>
public class SelectSqlBuilder
{
    /// <summary>共享无状态的标准 LIMIT/OFFSET 查询语法。</summary>
    public static SelectSqlBuilder Default { get; } = new();

    /// <summary>向查询追加排序及分页，保留既有 ORM 的整数分页入口。</summary>
    public virtual void AppendPageSql(StringBuilder builder, int? take, int? skip, string? orderByClause)
        => AppendPagingSql(builder, take?.ToString(CultureInfo.InvariantCulture), skip?.ToString(CultureInfo.InvariantCulture), orderByClause, false);

    /// <summary>追加参数或数字表达式组成的分页，已排序的查询不重复添加排序。</summary>
    public virtual void AppendPagingSql(StringBuilder builder, string? take, string? skip, string? orderByClause, bool alreadyOrdered)
    {
        if (!string.IsNullOrEmpty(orderByClause))
            builder.Append(" ORDER BY ").Append(orderByClause);
        if (take is not null)
            builder.Append(" LIMIT ").Append(take);
        else if (skip is not null)
            builder.Append(" LIMIT ").Append(int.MaxValue);
        if (skip is not null)
            builder.Append(" OFFSET ").Append(skip);
    }

    /// <summary>对原生查询追加有界分页，偏移使用长整数避免后页溢出。</summary>
    public virtual string BuildPagedQuery(string query, long take, long skip)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(take);
        ArgumentOutOfRangeException.ThrowIfNegative(skip);
        var builder = new StringBuilder(TrimQuery(query));
        AppendPagingSql(builder, take.ToString(CultureInfo.InvariantCulture), skip.ToString(CultureInfo.InvariantCulture), null, true);
        return builder.ToString();
    }

    /// <summary>删除末尾语句终止符，避免分页被追加到下一条语句。</summary>
    protected static string TrimQuery(string query) => query.Trim().TrimEnd(';').TrimEnd();
}
