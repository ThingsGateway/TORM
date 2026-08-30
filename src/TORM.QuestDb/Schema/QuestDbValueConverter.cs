using System.Globalization;
using System.Text.Json;
using System.Diagnostics.CodeAnalysis;

namespace TORM.QuestDb;

/// <summary>
/// QuestDB 原生类型和 CSV 值转换器。
/// </summary>
internal static class QuestDbValueConverter
{
    /// <summary>QuestDB CSV UTC 微秒时间文本格式。</summary>
    public const string TimestampTextFormat = "yyyy-MM-ddTHH:mm:ss.ffffff'Z'";
    /// <summary>QuestDB `/imp` UTC 微秒时间解析模式。</summary>
    public const string TimestampPattern = "yyyy-MM-ddTHH:mm:ss.SSSUUUz";

    /// <summary>
    /// 根据 CLR 类型和列类别返回 QuestDB 类型名。
    /// </summary>
    public static string GetColumnType(Type type, QuestDbColumnKind kind)
    {
        var actual = Nullable.GetUnderlyingType(type) ?? type;
        if (kind == QuestDbColumnKind.Timestamp)
            return actual == typeof(DateTime) || actual == typeof(DateTimeOffset) ? "TIMESTAMP" : throw new InvalidOperationException("QuestDB designated timestamp must be DateTime or DateTimeOffset.");
        if (kind == QuestDbColumnKind.Symbol)
            return actual == typeof(string) || actual.IsEnum ? "SYMBOL" : "INVALID";
        if (actual == typeof(DateTime) || actual == typeof(DateTimeOffset)) return "TIMESTAMP";
        if (actual == typeof(bool)) return "BOOLEAN";
        if (actual == typeof(byte) || actual == typeof(sbyte)) return "BYTE";
        if (actual == typeof(short) || actual == typeof(ushort)) return "SHORT";
        if (actual == typeof(int) || actual == typeof(uint)) return "INT";
        if (actual == typeof(long) || actual == typeof(ulong)) return "LONG";
        if (actual == typeof(float)) return "FLOAT";
        if (actual == typeof(double) || actual == typeof(decimal)) return "DOUBLE";
        if (actual == typeof(byte[])) return "BINARY";
        return "STRING";
    }

    /// <summary>
    /// 将属性值转换为可写入临时 CSV 的字段文本。
    /// </summary>
    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = "复杂字段按冻结契约序列化为 CSV 字符串。")]
    [UnconditionalSuppressMessage("AOT", "IL3050", Justification = "复杂字段按冻结契约序列化为 CSV 字符串。")]
    public static string FormatCsvValue(object? value, QuestDbColumnDefinition column)
    {
        if (value == null || value == DBNull.Value)
            return string.Empty;
        if (column.DataType == "TIMESTAMP")
        {
            var utc = value switch
            {
                DateTimeOffset offset => offset.UtcDateTime,
                DateTime dateTime => dateTime.Kind == DateTimeKind.Unspecified ? DateTime.SpecifyKind(dateTime, DateTimeKind.Utc) : dateTime.ToUniversalTime(),
                _ => throw new InvalidCastException("QuestDB timestamp must be DateTime or DateTimeOffset.")
            };
            return utc.ToString(TimestampTextFormat, CultureInfo.InvariantCulture);
        }
        if (value is bool boolean) return boolean ? "true" : "false";
        if (value is float or double) return Convert.ToDouble(value, CultureInfo.InvariantCulture).ToString("G17", CultureInfo.InvariantCulture);
        if (value is decimal decimalValue) return decimalValue.ToString("G29", CultureInfo.InvariantCulture);
        if (value is string text) return EscapeCsvField(text);
        if (value is char or Guid or TimeSpan || value.GetType().IsPrimitive || value is Enum) return EscapeCsvField(Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty);
        return EscapeCsvField(JsonSerializer.Serialize(value, value.GetType()));
    }

    /// <summary>
    /// 按 RFC 4180 规则转义 CSV 字段。
    /// </summary>
    public static string EscapeCsvField(string field)
    {
        if (string.IsNullOrEmpty(field)) return string.Empty;
        return field.IndexOfAny([',', '"', '\n', '\r']) >= 0 ? $"\"{field.Replace("\"", "\"\"", StringComparison.Ordinal)}\"" : field;
    }
}
