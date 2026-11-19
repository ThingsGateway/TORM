using Microsoft.Data.Sqlite;

using SQLitePCL;

using System.Globalization;
using System.Text;

namespace TORM;

/// <summary>按照当前 SQLite 驱动的值合同直接绑定序号；小文本和日期在栈上编码，不逐参数创建绑定器。</summary>
internal static class SqliteNativeValueBinder
{
    /// <summary>保留类型、精度、显式长度与空值行为，SQLite 自行应用目标列的类型亲和性。</summary>
    internal static void Bind(sqlite3_stmt statement, sqlite3 handle, int index, SqliteNativeParameter parameter)
    {
        var value = parameter.Value ?? throw new InvalidOperationException("Parameter Value must be set.");
        var size = parameter.ExplicitSize;
        var type = parameter.SqliteType;
        var result = value switch
        {
            DBNull => raw.sqlite3_bind_null(statement, index),
            bool item => raw.sqlite3_bind_int64(statement, index, item ? 1 : 0),
            byte item => raw.sqlite3_bind_int64(statement, index, item),
            sbyte item => raw.sqlite3_bind_int64(statement, index, item),
            short item => raw.sqlite3_bind_int64(statement, index, item),
            ushort item => raw.sqlite3_bind_int64(statement, index, item),
            int item => raw.sqlite3_bind_int64(statement, index, item),
            uint item => raw.sqlite3_bind_int64(statement, index, item),
            long item => raw.sqlite3_bind_int64(statement, index, item),
            ulong item => raw.sqlite3_bind_int64(statement, index, unchecked((long)item)),
            double item => BindDouble(statement, index, item),
            float item => BindDouble(statement, index, item),
            Half item => BindDouble(statement, index, (double)item),
            string item => BindText(statement, index, item, size),
            byte[] item => BindBlob(statement, index, item, size),
            Memory<byte> item => BindBlob(statement, index, item.Span, size),
            ReadOnlyMemory<byte> item => BindBlob(statement, index, item.Span, size),
            char item when type == SqliteType.Integer => raw.sqlite3_bind_int64(statement, index, item),
            char item => BindText(statement, index, stackalloc char[] { item }, size),
            decimal item => BindFormatted(statement, index, item, "0.0###########################", size),
            DateTime item when type == SqliteType.Real => BindDouble(statement, index, JulianDate(item)),
            DateTime item => BindFormatted(statement, index, item, "yyyy-MM-dd HH:mm:ss.FFFFFFF", size),
            DateTimeOffset item when type == SqliteType.Real => BindDouble(statement, index, JulianDate(item.UtcDateTime)),
            DateTimeOffset item => BindFormatted(statement, index, item, "yyyy-MM-dd HH:mm:ss.FFFFFFFzzz", size),
            DateOnly item when type == SqliteType.Real => BindDouble(statement, index, JulianDate(item.ToDateTime(TimeOnly.MinValue))),
            DateOnly item => BindFormatted(statement, index, item, "yyyy-MM-dd", size),
            TimeOnly item when type == SqliteType.Real => BindDouble(statement, index, TimeOnlyDays(item)),
            TimeOnly item => BindFormatted(statement, index, item, item.Ticks % TimeSpan.TicksPerSecond == 0 ? "HH:mm:ss" : "HH:mm:ss.fffffff", size),
            TimeSpan item when type == SqliteType.Real => BindDouble(statement, index, item.TotalDays),
            TimeSpan item => BindFormatted(statement, index, item, "c", size),
            Guid item when type == SqliteType.Blob => BindGuidBlob(statement, index, item, size),
            Guid item => BindGuidText(statement, index, item, size),
            UInt128 item => BindFormatted(statement, index, item, "D39", size),
            Enum item => raw.sqlite3_bind_int64(statement, index, Type.GetTypeCode(item.GetType()) == TypeCode.UInt64 ? unchecked((long)Convert.ToUInt64(item, CultureInfo.InvariantCulture)) : Convert.ToInt64(item, CultureInfo.InvariantCulture)),
            _ => throw new InvalidOperationException($"The parameter type {value.GetType()} is not supported by SQLite.")
        };
        SqliteException.ThrowExceptionForRC(result, handle);
    }

    /// <summary>驱动拒绝 NaN，但允许无穷值由 SQLite 按 REAL 保存。</summary>
    private static int BindDouble(sqlite3_stmt statement, int index, double value)
    {
        if (double.IsNaN(value)) throw new InvalidOperationException("Cannot store NaN values.");
        return raw.sqlite3_bind_double(statement, index, value);
    }

    /// <summary>按 UTF-16 截断；每个字符最多三个 UTF-8 字节，栈缓冲足够时直接编码一次，较长文本先计算长度并按需租用缓冲。</summary>
    private static int BindText(sqlite3_stmt statement, int index, ReadOnlySpan<char> value, int? size)
    {
        if (size is >= 0 && value.Length > size.Value) value = value[..size.Value];
        var byteCount = value.Length <= 512 / 3 ? 512 : Encoding.UTF8.GetByteCount(value);
        byte[]? rented = null;
        Span<byte> bytes = byteCount <= 512 ? stackalloc byte[512] : (rented = System.Buffers.ArrayPool<byte>.Shared.Rent(byteCount));
        try
        {
            var written = Encoding.UTF8.GetBytes(value, bytes);
            return raw.sqlite3_bind_text(statement, index, bytes[..written]);
        }
        finally
        {
            if (rented != null) System.Buffers.ArrayPool<byte>.Shared.Return(rented);
        }
    }

    /// <summary>SQLite 在绑定调用内复制数据，空二进制使用零长 BLOB，避免被识别为 NULL。</summary>
    private static int BindBlob(sqlite3_stmt statement, int index, ReadOnlySpan<byte> value, int? size)
    {
        if (size is >= 0 && value.Length > size.Value) value = value[..size.Value];
        return value.IsEmpty ? raw.sqlite3_bind_zeroblob(statement, index, 0) : raw.sqlite3_bind_blob(statement, index, value);
    }

    /// <summary>小型标量使用驱动相同格式，省去中间字符串；格式缓冲区不越过绑定调用。</summary>
    private static int BindFormatted<T>(sqlite3_stmt statement, int index, T value, string format, int? size) where T : ISpanFormattable
    {
        Span<char> text = stackalloc char[128];
        if (!value.TryFormat(text, out var written, format, CultureInfo.InvariantCulture))
            throw new FormatException("The parameter could not be formatted for SQLite.");
        return BindText(statement, index, text[..written], size);
    }

    /// <summary>驱动的 GUID 文本使用大写标准格式，与 ORM 已提前转换成字符串的值分别处理。</summary>
    private static int BindGuidText(sqlite3_stmt statement, int index, Guid value, int? size)
    {
        Span<char> text = stackalloc char[36];
        value.TryFormat(text, out var written, "D");
        for (var offset = 0; offset < written; offset++)
            if (text[offset] is >= 'a' and <= 'f') text[offset] -= (char)32;
        return BindText(statement, index, text[..written], size);
    }

    /// <summary>保持 Guid.ToByteArray 的字节布局，同时不创建临时数组。</summary>
    private static int BindGuidBlob(sqlite3_stmt statement, int index, Guid value, int? size)
    {
        Span<byte> bytes = stackalloc byte[16];
        value.TryWriteBytes(bytes);
        return BindBlob(statement, index, bytes, size);
    }

    /// <summary>SQLite 驱动的儒略日转换以毫秒为精度，不引入更高精度造成持久化差异。</summary>
    private static double JulianDate(DateTime value)
    {
        var year = value.Year;
        var month = value.Month;
        if (month <= 2) { year--; month += 12; }
        var century = year / 100;
        var days = 36525 * (year + 4716) / 100 + 306001 * (month + 1) / 10000 + value.Day + 2 - century + century / 4 - 1524.5;
        var milliseconds = (long)(days * 86400000) + value.Hour * 3600000 + value.Minute * 60000 + (long)((value.Second + value.Millisecond / 1000.0) * 1000);
        return milliseconds / 86400000.0;
    }

    /// <summary>使用驱动的毫秒截断及整数运算顺序，保持 REAL 时间值逐位一致。</summary>
    private static double TimeOnlyDays(TimeOnly value)
    {
        var milliseconds = value.Hour * 3600000 + value.Minute * 60000 + (long)((value.Second + value.Millisecond / 1000.0) * 1000);
        return milliseconds / 86400000.0;
    }
}
