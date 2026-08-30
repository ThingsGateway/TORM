using System.Globalization;
using System.Text;
using System.Text.Json;

namespace TORM.TaosData;

/// <summary>
/// 为 TDengine 原生 SQL 编码值参数，并只替换引号外的精确参数标记。
/// </summary>
public static class TdengineSqlLiteralEncoder
{
    /// <summary>
    /// 将受控 CLR 值编码为 TDengine SQL 字面量。
    /// </summary>
    public static string Encode(object? value)
    {
        if (value == null || value == DBNull.Value) return "NULL";
        if (value is JsonElement element) return EncodeJsonElement(element);
        if (value is string text) return Quote(text);
        if (value is char character) return Quote(character.ToString());
        if (value is bool boolean) return boolean ? "TRUE" : "FALSE";
        if (value is DateTime dateTime) return Quote(NormalizeUtc(dateTime).ToString("O", CultureInfo.InvariantCulture));
        if (value is DateTimeOffset offset) return Quote(offset.UtcDateTime.ToString("O", CultureInfo.InvariantCulture));
        if (value is Guid or TimeSpan or Enum) return Quote(Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty);
        if (value is byte[] bytes) return Quote(Convert.ToBase64String(bytes));
        if (value is IFormattable formattable) return formattable.ToString(null, CultureInfo.InvariantCulture) ?? "NULL";
        return Quote(Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty);
    }

    /// <summary>
    /// 将命名参数渲染到 SQL；字符串、双引号标识符和反引号标识符内部不会参与替换。
    /// </summary>
    public static string Render(string sql, IEnumerable<(string Name, object? Value)> parameters)
    {
        ArgumentNullException.ThrowIfNull(sql);
        ArgumentNullException.ThrowIfNull(parameters);
        if (sql.Length == 0) return sql;
        var values = parameters.ToDictionary(parameter => NormalizeName(parameter.Name), parameter => parameter.Value, StringComparer.OrdinalIgnoreCase);
        if (values.Count == 0) return sql;
        var output = new StringBuilder(sql.Length + values.Count * 16);
        char quote = '\0';
        for (var index = 0; index < sql.Length; index++)
        {
            var current = sql[index];
            if (quote != '\0')
            {
                output.Append(current);
                if (current != quote) continue;
                if (index + 1 < sql.Length && sql[index + 1] == quote)
                {
                    output.Append(sql[++index]);
                    continue;
                }
                quote = '\0';
                continue;
            }
            if (current is '\'' or '"' or '`')
            {
                quote = current;
                output.Append(current);
                continue;
            }
            if (current != '@')
            {
                output.Append(current);
                continue;
            }
            var end = index + 1;
            while (end < sql.Length && (char.IsLetterOrDigit(sql[end]) || sql[end] == '_')) end++;
            if (end == index + 1)
            {
                output.Append(current);
                continue;
            }
            var name = sql[(index + 1)..end];
            if (!values.TryGetValue(name, out var value))
                throw new ArgumentException($"TDengine SQL parameter '@{name}' has no value.", nameof(parameters));
            output.Append(Encode(value));
            index = end - 1;
        }
        return output.ToString();
    }

    /// <summary>
    /// 去除参数前缀并校验参数名。
    /// </summary>
    private static string NormalizeName(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        var normalized = name.TrimStart('@', ':', '$');
        if (normalized.Length == 0 || normalized.Any(character => !char.IsLetterOrDigit(character) && character != '_'))
            throw new ArgumentException($"TDengine SQL parameter name '{name}' is invalid.", nameof(name));
        return normalized;
    }

    /// <summary>
    /// 编码 System.Text.Json 标量值。
    /// </summary>
    private static string EncodeJsonElement(JsonElement element) => element.ValueKind switch
    {
        JsonValueKind.Null or JsonValueKind.Undefined => "NULL",
        JsonValueKind.True => "TRUE",
        JsonValueKind.False => "FALSE",
        JsonValueKind.String => Quote(element.GetString() ?? string.Empty),
        JsonValueKind.Number => element.GetRawText(),
        _ => Quote(element.GetRawText())
    };

    /// <summary>
    /// 将未指定种类的业务时间按 UTC 解释。
    /// </summary>
    private static DateTime NormalizeUtc(DateTime value) => value.Kind switch
    {
        DateTimeKind.Utc => value,
        DateTimeKind.Local => value.ToUniversalTime(),
        _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
    };

    /// <summary>
    /// 转义 TDengine 字符串字面量中的反斜杠和单引号。
    /// </summary>
    private static string Quote(string value) => $"'{value.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("'", "''", StringComparison.Ordinal)}'";
}
