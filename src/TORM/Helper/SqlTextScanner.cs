namespace TORM;

/// <summary>定位 SQL 中不可替换的文本区间，不分配子串或参数集合。</summary>
internal static class SqlTextScanner
{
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
