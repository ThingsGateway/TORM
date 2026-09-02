using Apache.IoTDB;

using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text.Json;

namespace TORM.IoTDB;

/// <summary>
/// 在 CLR 值、IoTDB 类型和事件时间之间执行显式边界转换。
/// </summary>
internal static class IoTdbValueConverter
{
    /// <summary>
    /// 根据 CLR 类型推导 IoTDB 数据类型。
    /// </summary>
    public static IoTdbDataType InferDataType(Type type)
    {
        var actualType = Nullable.GetUnderlyingType(type) ?? type;
        if (actualType == typeof(bool)) return IoTdbDataType.Boolean;
        if (actualType == typeof(byte) || actualType == typeof(sbyte) || actualType == typeof(short) || actualType == typeof(ushort) || actualType == typeof(int) || actualType == typeof(uint)) return IoTdbDataType.Int32;
        if (actualType == typeof(long) || actualType == typeof(ulong)) return IoTdbDataType.Int64;
        if (actualType == typeof(float)) return IoTdbDataType.Float;
        if (actualType == typeof(double) || actualType == typeof(decimal)) return IoTdbDataType.Double;
        if (actualType == typeof(byte[])) return IoTdbDataType.Blob;
        if (actualType == typeof(DateOnly)) return IoTdbDataType.Date;
        return IoTdbDataType.String;
    }

    /// <summary>
    /// 将 TORM 类型转换为 Apache Native API 类型。
    /// </summary>
    public static TSDataType ToNativeType(IoTdbDataType type) => type switch
    {
        IoTdbDataType.Boolean => TSDataType.BOOLEAN,
        IoTdbDataType.Int32 => TSDataType.INT32,
        IoTdbDataType.Int64 => TSDataType.INT64,
        IoTdbDataType.Float => TSDataType.FLOAT,
        IoTdbDataType.Double => TSDataType.DOUBLE,
        IoTdbDataType.Blob => TSDataType.BLOB,
        IoTdbDataType.Date => TSDataType.DATE,
        IoTdbDataType.String => TSDataType.STRING,
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, "IoTDB data type cannot be Auto at write time.")
    };

    /// <summary>
    /// 将 CLR 值转换为 Native API 接受的列值。
    /// </summary>
    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = "复杂对象在 Native API 边界统一序列化为字符串。")]
    [UnconditionalSuppressMessage("AOT", "IL3050", Justification = "复杂对象在 Native API 边界统一序列化为字符串。")]
    public static object? ConvertValue(object? value, IoTdbDataType type)
    {
        if (value == null)
            return null;
        if (value is JsonElement element)
            value = element.ValueKind == JsonValueKind.String ? element.GetString() : element.ToString();
        var actualType = Nullable.GetUnderlyingType(value.GetType()) ?? value.GetType();
        if (type == IoTdbDataType.String)
            return value is string text ? text : value is Enum ? value.ToString() : value is IFormattable formattable ? formattable.ToString(null, CultureInfo.InvariantCulture) : JsonSerializer.Serialize(value);
        if (type == IoTdbDataType.Int32)
            return Convert.ToInt32(value, CultureInfo.InvariantCulture);
        if (type == IoTdbDataType.Int64)
            return Convert.ToInt64(value, CultureInfo.InvariantCulture);
        if (type == IoTdbDataType.Float)
            return Convert.ToSingle(value, CultureInfo.InvariantCulture);
        if (type == IoTdbDataType.Double)
            return Convert.ToDouble(value, CultureInfo.InvariantCulture);
        if (type == IoTdbDataType.Boolean)
            return Convert.ToBoolean(value, CultureInfo.InvariantCulture);
        if (type == IoTdbDataType.Blob)
            return value is byte[] bytes ? bytes : throw new InvalidCastException($"IoTDB BLOB value must be byte[], actual {actualType.Name}.");
        if (type == IoTdbDataType.Date)
            return value is DateOnly date ? date : DateOnly.FromDateTime(Convert.ToDateTime(value, CultureInfo.InvariantCulture));
        throw new ArgumentOutOfRangeException(nameof(type), type, "IoTDB value type is not supported.");
    }

    /// <summary>
    /// 将 DateTime 或 DateTimeOffset 统一转换为 UTC 毫秒时间戳。
    /// </summary>
    public static long ToUnixMilliseconds(object value)
    {
        var utc = value switch
        {
            DateTimeOffset offset => offset.ToUniversalTime(),
            DateTime dateTime => new DateTimeOffset(dateTime.Kind == DateTimeKind.Unspecified ? DateTime.SpecifyKind(dateTime, DateTimeKind.Utc) : dateTime.ToUniversalTime()),
            _ => throw new InvalidCastException("IoTDB timestamp must be DateTime or DateTimeOffset.")
        };
        return utc.ToUnixTimeMilliseconds();
    }
}
