using TDengine.Driver;

namespace TGateway.Test.OrmTest;

/// <summary>
/// 最小 TDengine IRows 假实现，用于验证 RowReader 的文本和生命周期边界。
/// </summary>
internal sealed class FakeRows : IRows
{
    private readonly string[] _names;
    private readonly string[] _types;
    private readonly Type[] _clrTypes;
    private readonly object?[] _values;
    private bool _read;

    /// <summary>创建固定单行结果。</summary>
    public FakeRows(string[] names, string[] types, Type[] clrTypes, object?[] values)
    {
        _names = names;
        _types = types;
        _clrTypes = clrTypes;
        _values = values;
    }

    /// <summary>指示结果包含行。</summary>
    public bool HasRows => true;
    /// <summary>返回更新影响行数。</summary>
    public int AffectRows => -1;
    /// <summary>返回列数。</summary>
    public int FieldCount => _names.Length;
    /// <summary>复制字节值。</summary>
    public long GetBytes(int ordinal, long dataOffset, byte[] buffer, int bufferOffset, int length) => throw new NotSupportedException();
    /// <summary>读取字符值。</summary>
    public char GetChar(int ordinal) => Convert.ToChar(_values[ordinal], System.Globalization.CultureInfo.InvariantCulture);
    /// <summary>复制字符值。</summary>
    public long GetChars(int ordinal, long dataOffset, char[] buffer, int bufferOffset, int length) => throw new NotSupportedException();
    /// <summary>返回数据库类型名。</summary>
    public string GetDataTypeName(int ordinal) => _types[ordinal];
    /// <summary>返回当前列值。</summary>
    public object? GetValue(int ordinal) => _values[ordinal];
    /// <summary>返回 CLR 列类型。</summary>
    public Type GetFieldType(int ordinal) => _clrTypes[ordinal];
    /// <summary>返回字段大小。</summary>
    public int GetFieldSize(int ordinal) => 0;
    /// <summary>返回列名。</summary>
    public string GetName(int ordinal) => _names[ordinal];
    /// <summary>返回字段精度。</summary>
    public int GetFieldPrecision(int ordinal) => 0;
    /// <summary>返回字段小数位数。</summary>
    public int GetFieldScale(int ordinal) => 0;
    /// <summary>按名称返回列序号。</summary>
    public int GetOrdinal(string name) => Array.FindIndex(_names, item => string.Equals(item, name, StringComparison.OrdinalIgnoreCase));
    /// <summary>读取单行结果。</summary>
    public bool Read() => !_read && (_read = true);
    /// <summary>判断当前列是否为空。</summary>
    public bool IsDBNull(int ordinal) => _values[ordinal] == null;
    /// <summary>读取字节值。</summary>
    public byte GetByte(int ordinal) => Convert.ToByte(_values[ordinal], System.Globalization.CultureInfo.InvariantCulture);
    /// <summary>读取 Int16 值。</summary>
    public short GetInt16(int ordinal) => Convert.ToInt16(_values[ordinal], System.Globalization.CultureInfo.InvariantCulture);
    /// <summary>读取 Int32 值。</summary>
    public int GetInt32(int ordinal) => Convert.ToInt32(_values[ordinal], System.Globalization.CultureInfo.InvariantCulture);
    /// <summary>读取 Int64 值。</summary>
    public long GetInt64(int ordinal) => Convert.ToInt64(_values[ordinal], System.Globalization.CultureInfo.InvariantCulture);
    /// <summary>读取布尔值。</summary>
    public bool GetBoolean(int ordinal) => Convert.ToBoolean(_values[ordinal], System.Globalization.CultureInfo.InvariantCulture);
    /// <summary>读取时间值。</summary>
    public DateTime GetDateTime(int ordinal) => Convert.ToDateTime(_values[ordinal], System.Globalization.CultureInfo.InvariantCulture);
    /// <summary>读取小数值。</summary>
    public decimal GetDecimal(int ordinal) => Convert.ToDecimal(_values[ordinal], System.Globalization.CultureInfo.InvariantCulture);
    /// <summary>读取双精度值。</summary>
    public double GetDouble(int ordinal) => Convert.ToDouble(_values[ordinal], System.Globalization.CultureInfo.InvariantCulture);
    /// <summary>读取单精度值。</summary>
    public float GetFloat(int ordinal) => Convert.ToSingle(_values[ordinal], System.Globalization.CultureInfo.InvariantCulture);
    /// <summary>读取字符串值。</summary>
    public string GetString(int ordinal) => Convert.ToString(_values[ordinal], System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty;
    /// <summary>复制所有列值。</summary>
    public int GetValues(object[] values)
    {
        Array.Copy(_values, values, Math.Min(values.Length, _values.Length));
        return Math.Min(values.Length, _values.Length);
    }
    /// <summary>读取时间偏移值。</summary>
    public DateTimeOffset GetDateTimeOffset(int ordinal) => new(GetDateTime(ordinal));
    /// <summary>释放假结果。</summary>
    public void Dispose()
    {
    }
}
