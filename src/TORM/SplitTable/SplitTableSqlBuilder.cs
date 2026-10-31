using System.Text;

namespace TORM;

/// <summary>为查询、计数和时间桶共用有界联合关系，保持全局排序、去重和聚合语义。</summary>
internal static class SplitTableSqlBuilder
{
    /// <summary>直接向同一个缓冲写入分支，计数等简单 SQL 不为每张表分配字符串和独立缓冲。</summary>
    public static void AppendUnion(StringBuilder sql, IDbProvider provider, IReadOnlyList<string> tables, Action<StringBuilder, string> appendBranch)
    {
        AppendUnion(sql, tables, 0, tables.Count, Math.Max(2, provider.MaxUnionAllTerms), appendBranch);
    }

    /// <summary>按分支预算递归追加连续区间，不创建中间分支列表，仍保持原始目录顺序。</summary>
    private static void AppendUnion(StringBuilder sql, IReadOnlyList<string> tables, int start, int count, int budget,
        Action<StringBuilder, string> appendBranch)
    {
        long groupSize = 1;
        while ((count + groupSize - 1) / groupSize > budget)
            groupSize *= budget;
        for (var offset = 0; offset < count; offset += (int)groupSize)
        {
            if (offset > 0)
                sql.Append(" UNION ALL ");
            if (groupSize == 1)
                appendBranch(sql, tables[start + offset]);
            else
            {
                sql.Append("SELECT * FROM (");
                AppendUnion(sql, tables, start + offset, Math.Min((int)groupSize, count - offset), budget, appendBranch);
                sql.Append(") AS _torm_union_group");
            }
        }
    }

    /// <summary>超过单层预算时嵌套派生表，不把全局运算拆成各分表的局部结果。</summary>
    public static string BuildUnion(IDbProvider provider, IReadOnlyList<string> tables, Func<string, string> buildBranch)
    {
        var branches = new List<string>(tables.Count);
        for (var index = 0; index < tables.Count; index++)
            branches.Add(buildBranch(tables[index]));
        var budget = Math.Max(2, provider.MaxUnionAllTerms);
        while (branches.Count > budget)
        {
            var groups = new List<string>((branches.Count + budget - 1) / budget);
            for (var offset = 0; offset < branches.Count; offset += budget)
            {
                var sql = new StringBuilder("SELECT * FROM (");
                var end = Math.Min(branches.Count, offset + budget);
                for (var index = offset; index < end; index++)
                {
                    if (index > offset)
                        sql.Append(" UNION ALL ");
                    sql.Append(branches[index]);
                }
                groups.Add(sql.Append(") AS _torm_union_group").ToString());
            }
            branches = groups;
        }
        return string.Join(" UNION ALL ", branches);
    }
}
