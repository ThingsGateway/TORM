using System.Globalization;

namespace TORM.IoTDB;

/// <summary>
/// 为 IoTDB 表模型自定义 SQL 生成受控字面量，不接受用户输入作为标识符或原始 SQL 片段。
/// </summary>
public static class IoTdbSqlLiteralEncoder
{
    /// <summary>
    /// 将运行时值编码为 IoTDB SQL 字面量。
    /// </summary>
    public static string Encode(object? value)
    {
        if (value == null)
            return "NULL";
        if (value is bool boolean)
            return boolean ? "TRUE" : "FALSE";
        if (value is DateTime dateTime)
            return IoTdbValueConverter.ToUnixMilliseconds(dateTime).ToString(CultureInfo.InvariantCulture);
        if (value is DateTimeOffset dateTimeOffset)
            return IoTdbValueConverter.ToUnixMilliseconds(dateTimeOffset).ToString(CultureInfo.InvariantCulture);
        if (value is byte[] bytes)
            return $"X'{Convert.ToHexString(bytes)}'";
        if (value is sbyte or byte or short or ushort or int or uint or long or ulong or float or double or decimal)
            return Convert.ToString(value, CultureInfo.InvariantCulture) ?? "0";
        if (value is Enum)
            return Encode(value.ToString());
        return $"'{value.ToString()?.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("'", "''", StringComparison.Ordinal)}'";
    }
}
