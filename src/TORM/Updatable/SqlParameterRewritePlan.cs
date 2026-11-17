using System.Text;

namespace TORM
{
    /// <summary>
    /// 一次扫描 SQL 后缓存字面片段和参数 token，批量更新时只替换参数名。
    /// </summary>
    internal sealed class SqlParameterRewritePlan
    {
        /// <summary>原始 SQL 文本。</summary>
        private readonly string _original;
        /// <summary>一次扫描得到的字面片段和参数 token。</summary>
        private readonly (string Text, string? ParameterName)[] _tokens;
        /// <summary>指示 SQL 是否包含可改写参数。</summary>
        private readonly bool _hasParameters;
        /// <summary>创建计划时使用的参数顺序。</summary>
        private readonly string[] _parameterNames;

        /// <summary>保存一次扫描得到的 SQL 片段、参数 token 和参数顺序。</summary>
        private SqlParameterRewritePlan(string original, (string Text, string? ParameterName)[] tokens, bool hasParameters, string[] parameterNames)
        {
            _original = original;
            _tokens = tokens;
            _hasParameters = hasParameters;
            _parameterNames = parameterNames;
        }

        /// <summary>扫描 SQL 并记录可替换参数 token 与不可执行字面片段。</summary>
        public static SqlParameterRewritePlan Create(string sql, IReadOnlyList<(string Name, object? Value)> parameters, DbBindBase dbBind)
        {
            var tokens = new List<(string Text, string? ParameterName)>();
            var literalStart = 0;
            var hasParameters = false;
            for (var index = 0; index < sql.Length;)
            {
                var skipped = dbBind.GetSqlLiteralOrCommentEnd(sql, index);
                if (skipped > index)
                {
                    index = skipped;
                    continue;
                }
                var matchedName = FindParameterAt(sql, index, parameters);
                if (matchedName == null)
                {
                    index++;
                    continue;
                }
                if (index > literalStart)
                    tokens.Add((sql[literalStart..index], null));
                tokens.Add((string.Empty, matchedName));
                hasParameters = true;
                index += matchedName.Length;
                literalStart = index;
            }
            if (literalStart < sql.Length)
                tokens.Add((sql[literalStart..], null));
            return new SqlParameterRewritePlan(sql, [.. tokens], hasParameters, parameters.Select(parameter => parameter.Name).ToArray());
        }

        /// <summary>确认缓存计划对应当前 SQL 参数名称集合。</summary>
        public bool MatchesParameters(IReadOnlyList<(string Name, object? Value)> parameters)
        {
            if (_parameterNames.Length != parameters.Count)
                return false;
            for (var index = 0; index < _parameterNames.Length; index++)
            {
                if (!string.Equals(_parameterNames[index], parameters[index].Name, StringComparison.Ordinal))
                    return false;
            }
            return true;
        }

        /// <summary>按当前行号生成带作用域参数名的 SQL。</summary>
        public string Rewrite(int row)
        {
            if (!_hasParameters)
                return _original;
            var builder = new StringBuilder(_original.Length + _tokens.Length * 8);
            AppendTo(builder, row);
            return builder.ToString();
        }

        /// <summary>
        /// 将已缓存的 token 计划直接追加到目标 SQL builder，避免每个表达式先生成完整字符串。
        /// </summary>
        public void AppendTo(StringBuilder builder, int row)
        {
            foreach (var token in _tokens)
                builder.Append(token.ParameterName == null ? token.Text : $"{token.ParameterName}_{row}");
        }

        /// <summary>在指定偏移查找最长且边界完整的参数 token。</summary>
        private static string? FindParameterAt(string sql, int index, IReadOnlyList<(string Name, object? Value)> parameters)
        {
            string? match = null;
            for (var parameterIndex = 0; parameterIndex < parameters.Count; parameterIndex++)
            {
                var name = parameters[parameterIndex].Name;
                if (name.Length == 0 || (match != null && name.Length <= match.Length) || index + name.Length > sql.Length || !sql.AsSpan(index, name.Length).SequenceEqual(name.AsSpan()))
                    continue;
                var end = index + name.Length;
                if ((index > 0 && (SqlTextScanner.IsIdentifierCharacter(sql[index - 1]) || sql[index - 1] == name[0])) || (end < sql.Length && SqlTextScanner.IsIdentifierCharacter(sql[end])))
                    continue;
                match = name;
            }
            return match;
        }

    }

}
