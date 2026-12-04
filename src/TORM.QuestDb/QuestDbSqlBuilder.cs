using System.Globalization;
using System.Text;

namespace TORM.QuestDb;

/// <summary>QuestDB 原生 SQL 查询语法，共享查询基类但保留区间形式的 LIMIT。</summary>
public sealed class QuestDbSqlBuilder : SelectSqlBuilder
{
    /// <summary>无连接状态的原生查询构建器。</summary>
    public static QuestDbSqlBuilder Instance { get; } = new();

    /// <summary>QuestDB 的 LIMIT 第二项为不包含的结束偏移，不能使用 OFFSET。</summary>
    public override void AppendPagingSql(StringBuilder builder, string? take, string? skip, string? orderByClause, bool alreadyOrdered)
    {
        if (!string.IsNullOrEmpty(orderByClause)) builder.Append(" ORDER BY ").Append(orderByClause);
        if (take is null && skip is null) return;
        var start = long.Parse(skip ?? "0", CultureInfo.InvariantCulture);
        var end = take is null ? long.MaxValue : checked(start + long.Parse(take, CultureInfo.InvariantCulture));
        builder.Append(" LIMIT ").Append(start.ToString(CultureInfo.InvariantCulture)).Append(", ").Append(end.ToString(CultureInfo.InvariantCulture));
    }
}
