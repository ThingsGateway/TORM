//------------------------------------------------------------------------------
//  此代码版权声明为全文件覆盖，如有原作者特别声明，会在下方手动补充
//  此代码版权（除特别声明外的代码）归作者本人Diego所有
//  源代码使用协议遵循本仓库的开源协议及附加协议
//  Gitee源代码仓库：https://gitee.com/diego2098/ThingsGateway
//  Github源代码仓库：https://github.com/kimdiego2098/ThingsGateway
//  使用文档：https://thingsgateway.cn/
//  QQ群：605534569
//------------------------------------------------------------------------------

using System.Collections;
using System.Text;

namespace TORM
{
    /// <summary>
    /// SQL字符串帮助类
    /// </summary>
    public static class SqlStringHelper
    {
        /// <summary>
        /// 将带参数的 SQL 与参数集合渲染为最终可在日志中展示的 SQL 字符串
        /// </summary>
        public static string GetSqlString(
            string parameterPrefix,
            string sql,
            Dictionary<string, object?> parameters,
            IDbBind? dbBind = null)
        {
            if (parameters.Count == 0)
                return sql;

            var formattedValues = new Dictionary<string, string>(parameters.Count);
            foreach (var kvp in parameters)
                formattedValues[kvp.Key] = dbBind != null ? dbBind.FormatSqlValue(kvp.Value) : FormatValue(kvp.Value);

            using var sb = new ValueStringBuilder(sql.Length + parameters.Count * 8);

            for (int i = 0; i < sql.Length;)
            {
                if (sql[i] == parameterPrefix[0])
                {
                    int start = i;
                    i++;

                    while (i < sql.Length &&
                           (char.IsLetterOrDigit(sql[i]) || sql[i] == '_'))
                    {
                        i++;
                    }

                    var name = sql.Substring(start, i - start);

                    if (formattedValues.TryGetValue(name, out var value))
                    {
                        sb.Append(value);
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
            else if (val is DateTime dt)
            {
                return $"'{dt:yyyy-MM-dd HH:mm:ss.fff}'";
            }
            else if (val is DateTimeOffset dto)
            {
                return $"'{dto:yyyy-MM-dd HH:mm:ss.fff zzz}'";
            }
            else if (val is byte[] bytes)
            {
                return $"0x{Convert.ToHexString(bytes)}";
            }
            else if (val is Guid guid)
            {
                return $"'{guid}'";
            }
            else if (val is bool b)
            {
                return b ? "1" : "0";
            }
            else if (val is decimal dec)
            {
                return dec.ToString(System.Globalization.CultureInfo.InvariantCulture);
            }
            else if (val is float f)
            {
                return f.ToString(System.Globalization.CultureInfo.InvariantCulture);
            }
            else if (val is double d)
            {
                return d.ToString(System.Globalization.CultureInfo.InvariantCulture);
            }
            else if (val is IEnumerable enumerable && !(val is string))
            {
                if (depth >= 3)
                    return "(...)";
                return $"({string.Join(", ", enumerable.Cast<object>().Select(v => FormatValue(v, depth + 1)))})";
            }
            else if (val is char c)
            {
                var cStr = c.ToString();
                return $"'{(cStr == "'" ? "''" : cStr)}'";
            }
            else
                return val.ToString();
        }
    }
}