namespace TORM;

/// <summary>定位 SQL 中不可替换的文本区间，不分配子串或参数集合。</summary>
public static class SqlTextScanner
{
    /// <summary>识别顶层完整 ORDER BY，跳过引号、注释和子查询，名称及参数不会冒充关键字。</summary>
    public static bool HasTopLevelOrderBy(string sql, Func<string, int, int>? skipLiteral = null)
    {
        var depth = 0;
        var previousWasOrder = false;
        for (var index = 0; index < sql.Length;)
        {
            var skipped = skipLiteral?.Invoke(sql, index) ?? SkipLiteralOrComment(sql, index);
            if (skipped > index)
            {
                if (sql[index] is '\'' or '"' or '[' or '`') previousWasOrder = false;
                index = skipped;
                continue;
            }
            var character = sql[index];
            if (char.IsWhiteSpace(character)) { index++; continue; }
            if (IsTokenCharacter(character))
            {
                var start = index++;
                while (index < sql.Length && IsTokenCharacter(sql[index])) index++;
                if (depth == 0)
                {
                    var word = sql.AsSpan(start, index - start);
                    if (previousWasOrder && word.Equals("BY", StringComparison.OrdinalIgnoreCase)) return true;
                    previousWasOrder = word.Equals("ORDER", StringComparison.OrdinalIgnoreCase);
                }
                continue;
            }
            if (character == '(') depth++;
            else if (character == ')') depth = Math.Max(0, depth - 1);
            previousWasOrder = false;
            index++;
        }
        return false;
    }

    /// <summary>定位顶层关键字的偏移，供方言保留 CTE、TOP 及已有分页结构。</summary>
    public static int FindTopLevelToken(string sql, string token, Func<string, int, int>? skipLiteral = null)
    {
        var depth = 0;
        for (var index = 0; index < sql.Length;)
        {
            var skipped = skipLiteral?.Invoke(sql, index) ?? SkipLiteralOrComment(sql, index);
            if (skipped > index) { index = skipped; continue; }
            var character = sql[index];
            if (character == '(') depth++;
            else if (character == ')') depth = Math.Max(0, depth - 1);
            if (!IsTokenCharacter(character)) { index++; continue; }
            var start = index++;
            while (index < sql.Length && IsTokenCharacter(sql[index])) index++;
            if (depth == 0 && sql.AsSpan(start, index - start).Equals(token, StringComparison.OrdinalIgnoreCase)) return start;
        }
        return -1;
    }

    /// <summary>参数前缀、美元符号及临时表前缀属于完整词，不能拆成 SQL 关键字。</summary>
    private static bool IsTokenCharacter(char value) => char.IsLetterOrDigit(value) || value is '_' or '$' or '@' or '#';

    /// <summary>标识符内的字母、数字和下划线不能作为参数边界。</summary>
    internal static bool IsIdentifierCharacter(char value) => char.IsLetterOrDigit(value) || value == '_';

    /// <summary>跳过通用引号、成对转义及注释；普通可执行字符返回原偏移。</summary>
    internal static int SkipLiteralOrComment(string sql, int index)
    {
        var current = sql[index];
        if (current == '-' && index + 1 < sql.Length && sql[index + 1] == '-')
        {
            index += 2;
            while (index < sql.Length && sql[index] is not ('\r' or '\n')) index++;
            return index;
        }
        if (current == '/' && index + 1 < sql.Length && sql[index + 1] == '*')
            return SkipBlockComment(sql, index, true);
        return current is '\'' or '"' or '`' or '[' ? SkipQuotedText(sql, index, false) : index;
    }

    /// <summary>块注释是否嵌套由实际方言选择，扫描只推进偏移，不创建子串。</summary>
    internal static int SkipBlockComment(string sql, int index, bool nested)
    {
        var depth = 1;
        index += 2;
        while (index + 1 < sql.Length)
        {
            if (nested && sql[index] == '/' && sql[index + 1] == '*') { depth++; index += 2; }
            else if (sql[index] == '*' && sql[index + 1] == '/')
            {
                index += 2;
                if (--depth == 0) return index;
            }
            else index++;
        }
        return sql.Length;
    }

    /// <summary>按成对结束符跳过引用文本，可由方言显式启用反斜杠转义。</summary>
    internal static int SkipQuotedText(string sql, int index, bool backslashEscapes)
    {
        var closing = sql[index] == '[' ? ']' : sql[index];
        index++;
        while (index < sql.Length)
        {
            if (backslashEscapes && sql[index] == '\\') { index = Math.Min(sql.Length, index + 2); continue; }
            if (sql[index++] != closing) continue;
            if (index < sql.Length && sql[index] == closing) { index++; continue; }
            break;
        }
        return index;
    }
}
