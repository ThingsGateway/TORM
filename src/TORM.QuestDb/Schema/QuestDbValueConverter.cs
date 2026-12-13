using System.Globalization;
using System.Text.Json;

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
        var underlying = Nullable.GetUnderlyingType(type);
        var actual = underlying ?? type;
        if (kind == QuestDbColumnKind.Timestamp)
            return actual == typeof(DateTime) || actual == typeof(DateTimeOffset) ? "TIMESTAMP" : throw new InvalidOperationException("QuestDB designated timestamp must be DateTime or DateTimeOffset.");
        if (kind == QuestDbColumnKind.Symbol)
            return actual == typeof(string) || actual.IsEnum ? "SYMBOL" : "INVALID";
        if (actual == typeof(DateTime) || actual == typeof(DateTimeOffset)) return "TIMESTAMP";
        // BOOLEAN、BYTE和SHORT没有NULL表示；无符号整数还需要扩宽到可覆盖整个值域的列。
        if (actual == typeof(bool)) return underlying == null ? "BOOLEAN" : throw new NotSupportedException("QuestDB BOOLEAN cannot represent nullable Boolean values. Use a non-nullable Boolean or an explicit nullable scalar projection.");
        if (actual == typeof(byte)) return underlying == null ? "SHORT" : "INT";
        if (actual == typeof(sbyte)) return underlying == null ? "BYTE" : "INT";
        if (actual == typeof(short)) return underlying == null ? "SHORT" : "INT";
        if (actual == typeof(ushort) || actual == typeof(int)) return "INT";
        if (actual == typeof(uint)) return "LONG";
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
        if (value is int intValue) return FormatInt32(intValue);
        if (value is long longValue) return FormatInt64(longValue);
        if (value is ulong unsignedLongValue) return FormatUInt64(unsignedLongValue);
        if (value is string text) return EscapeCsvField(text);
        if (value is char or Guid or TimeSpan || value.GetType().IsPrimitive || value is Enum) return EscapeCsvField(Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty);
        return EscapeCsvField(JsonSerializer.Serialize(value, value.GetType()));
    }

    /// <summary>INT最小值在QuestDB中表示NULL，不能把非空CLR值静默写成空值。</summary>
    public static string FormatInt32(int value)
    {
        if (value == int.MinValue) throw new OverflowException("QuestDB INT reserves Int32.MinValue for NULL.");
        return value.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>LONG最小值在QuestDB中表示NULL，强类型与可空路径共用同一检查。</summary>
    public static string FormatInt64(long value)
    {
        if (value == long.MinValue) throw new OverflowException("QuestDB LONG reserves Int64.MinValue for NULL.");
        return value.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>保留UInt64可由LONG精确表示的值，越界时在当前批次发送前拒绝。</summary>
    public static string FormatUInt64(ulong value)
    {
        if (value > long.MaxValue) throw new OverflowException("QuestDB LONG cannot represent UInt64 values greater than Int64.MaxValue.");
        return value.ToString(CultureInfo.InvariantCulture);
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
