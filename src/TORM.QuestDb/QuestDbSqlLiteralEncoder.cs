using System.Globalization;

namespace TORM.QuestDb;

/// <summary>
/// 为 QuestDB REST SQL 生成受控值字面量。
/// </summary>
public static class QuestDbSqlLiteralEncoder
{
    /// <summary>
    /// 编码空值、布尔、数值、UTC 时间和字符串。
    /// </summary>
    public static string Encode(object? value)
    {
        if (value == null) return "NULL";
        if (value is bool boolean) return boolean ? "TRUE" : "FALSE";
        if (value is DateTime dateTime)
        {
            var utc = dateTime.Kind == DateTimeKind.Unspecified ? DateTime.SpecifyKind(dateTime, DateTimeKind.Utc) : dateTime.ToUniversalTime();
            return $"'{utc:yyyy-MM-ddTHH:mm:ss.ffffffZ}'";
        }
        if (value is DateTimeOffset offset) return $"'{offset.UtcDateTime:yyyy-MM-ddTHH:mm:ss.ffffffZ}'";
        if (value is sbyte or byte or short or ushort or int or uint or long or ulong or float or double or decimal)
            return Convert.ToString(value, CultureInfo.InvariantCulture) ?? "0";
        return $"'{value.ToString()?.Replace("'", "''", StringComparison.Ordinal)}'";
    }
}
