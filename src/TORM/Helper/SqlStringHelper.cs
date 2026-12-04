

using System.Collections;
using System.Data.Common;
using System.Text;

namespace TORM
{
    /// <summary>
    /// SQL字符串帮助类
    /// </summary>
    public static class SqlStringHelper
    {
        /// <summary>
        /// 展开可执行位置的参数；诊断和关闭参数化的执行入口共用方言字面值编码。
        /// </summary>
        public static string GetSqlString(
            string parameterPrefix,
            string sql,
            Dictionary<string, object?> parameters,
            DbBindBase? dbBind = null)
            => RenderSql(parameterPrefix, sql, parameters, null, dbBind);

        /// <summary>直接读取 ADO 参数数组，重复参数名采用最后一个值，不构造中间字典。</summary>
        public static string GetSqlString(
            string parameterPrefix,
            string sql,
            DbParameter[]? parameters,
            DbBindBase? dbBind = null)
            => RenderSql(parameterPrefix, sql, null, parameters, dbBind);

        /// <summary>用原生驱动的字面量编码器绑定参数，复用引用和注释扫描；允许参数名不带前缀。</summary>
        public static string BindParameters(string parameterPrefix, string sql, Dictionary<string, object?> parameters, Func<object?, string> encode)
            => RenderSql(parameterPrefix, sql, parameters, null, null, encode);

        /// <summary>普通字符先排除前缀首字符；实际引用延迟格式化并复用，流式参数在一次渲染内只消费一次。</summary>
        private static string RenderSql(string parameterPrefix, string sql, Dictionary<string, object?>? values, DbParameter[]? parameters, DbBindBase? dbBind, Func<object?, string>? encode = null)
        {
            var count = values?.Count ?? parameters?.Length ?? 0;
            if (count == 0 || string.IsNullOrEmpty(parameterPrefix))
                return sql;

            using var sb = new ValueStringBuilder(sql.Length + count * 8);
            Dictionary<string, string>? formattedValues = null;

            for (int i = 0; i < sql.Length;)
            {
                var skipped = dbBind?.GetSqlLiteralOrCommentEnd(sql, i) ?? SqlTextScanner.SkipLiteralOrComment(sql, i);
                if (skipped > i)
                {
                    sb.Append(sql.AsSpan(i, skipped - i));
                    i = skipped;
                    continue;
                }
                if (sql[i] == parameterPrefix[0] && sql.AsSpan(i).StartsWith(parameterPrefix, StringComparison.Ordinal) &&
                    (i == 0 || (!SqlTextScanner.IsIdentifierCharacter(sql[i - 1]) && sql[i - 1] != parameterPrefix[0])))
                {
                    int start = i;
                    i += parameterPrefix.Length;

                    while (i < sql.Length &&
                           SqlTextScanner.IsIdentifierCharacter(sql[i]))
                    {
                        i++;
                    }

                    var name = sql.AsSpan(start, i - start);

                    if (formattedValues != null && TryGetDictionaryValue(name, formattedValues, out var formatted))
                    {
                        sb.Append(formatted);
                        continue;
                    }

                    if (TryGetValue(name, values, parameters, out var value)
                        || encode != null && values != null && TryGetDictionaryValue<object?>(name[parameterPrefix.Length..], values, out value))
                    {
                        var rendered = encode != null ? encode(value) : dbBind != null ? dbBind.FormatSqlValue(value) : FormatValue(value);
                        formattedValues ??= new Dictionary<string, string>(values?.Comparer ?? StringComparer.Ordinal);
                        formattedValues.Add(name.ToString(), rendered);
                        sb.Append(rendered);
                        continue;
                    }

                    sb.Append(name);
                }
                else
                {
                    sb.Append(sql[i]);
                    i++;
                }
            }

            return sb.ToString();
        }

        /// <summary>字典保留自身比较规则，ADO 数组按精确名称从后向前查找。</summary>
        private static bool TryGetValue(ReadOnlySpan<char> name, Dictionary<string, object?>? values, DbParameter[]? parameters, out object? value)
        {
            if (values != null)
                return TryGetDictionaryValue<object?>(name, values, out value);
            for (var index = parameters!.Length - 1; index >= 0; index--)
            {
                if (!name.SequenceEqual(parameters[index].ParameterName)) continue;
                value = parameters[index].Value;
                return true;
            }
            value = null;
            return false;
        }

        /// <summary>原值及格式化缓存使用各自的比较规则，支持切片的比较器不为查找创建字符串。</summary>
        private static bool TryGetDictionaryValue<TValue>(ReadOnlySpan<char> name, Dictionary<string, TValue> values, out TValue? value)
        {
            if (values.TryGetAlternateLookup<ReadOnlySpan<char>>(out var lookup))
                return lookup.TryGetValue(name, out value);
            return values.TryGetValue(name.ToString(), out value);
        }

        /// <summary>按标量及集合类型输出 SQL 字面值，递归集合具有固定深度上限。</summary>
        private static string FormatValue(object? val, int depth = 0)
        {
            if (val == null || val == DBNull.Value)
            {
                return "null";
            }
            else if (val is string str)
            {
                return $"'{str.Replace("'", "''")}'";
            }
            else if (val is DateTime dateTimeValue)
            {
                return $"'{dateTimeValue:yyyy-MM-dd HH:mm:ss.fff}'";
            }
            else if (val is DateTimeOffset dateTimeOffsetValue)
            {
                return $"'{dateTimeOffsetValue:yyyy-MM-dd HH:mm:ss.fff zzz}'";
            }
            else if (val is byte[] bytes)
            {
                return $"0x{Convert.ToHexString(bytes)}";
            }
            else if (val is Guid guid)
            {
                return $"'{guid}'";
            }
            else if (val is bool boolValue)
            {
                return boolValue ? "1" : "0";
            }
            else if (val is decimal decimalValue)
            {
                return decimalValue.ToString(System.Globalization.CultureInfo.InvariantCulture);
            }
            else if (val is float floatValue)
            {
                return floatValue.ToString(System.Globalization.CultureInfo.InvariantCulture);
            }
            else if (val is double doubleValue)
            {
                return doubleValue.ToString(System.Globalization.CultureInfo.InvariantCulture);
            }
            else if (val is IEnumerable enumerable && !(val is string))
            {
                if (depth >= 3)
                    return "(...)";
                return $"({string.Join(", ", enumerable.Cast<object>().Select(element => FormatValue(element, depth + 1)))})";
            }
            else if (val is char charValue)
            {
                var charStr = charValue.ToString();
                return $"'{(charStr == "'" ? "''" : charStr)}'";
            }
            else
                return val.ToString();
        }
    }
}
