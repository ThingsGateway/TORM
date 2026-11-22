using System.Data;
using System.Globalization;

namespace TORM;

/// <summary>向原生批量驱动提供前向实体流，只保存当前一行，列转换与普通参数写入共用数据库绑定器。</summary>
internal sealed class EntityBulkDataReader<T> : IDataReader where T : class
{
    /// <summary>输入只枚举一次，读取器负责释放枚举器。</summary>
    private readonly IEnumerator<T> _entities;
    /// <summary>本次写入的固定列顺序。</summary>
    private readonly IReadOnlyList<EntityColumnInfo> _columns;
    /// <summary>保留当前提供程序的枚举、标量和 JSON 转换。</summary>
    private readonly DbBindBase _dbBind;
    /// <summary>单行缓冲避免驱动重复取值时重复读取属性或序列化。</summary>
    private readonly object[] _values;
    /// <summary>固定的源列类型用于驱动建立一次性映射。</summary>
    private readonly Type[] _types;
    /// <summary>同步枚举输入时也响应异步批量操作的取消。</summary>
    private readonly CancellationToken _cancellationToken;
    /// <summary>已消费的源行数，仅在成功写入后供批量插入返回。</summary>
    private int _rowsRead;

    /// <summary>建立列计划，不预先物化输入，也不额外枚举输入来判断是否为空。</summary>
    internal EntityBulkDataReader(IEnumerable<T> entities, IReadOnlyList<EntityColumnInfo> columns, DbBindBase dbBind, CancellationToken cancellationToken)
    {
        _entities = entities.GetEnumerator();
        _columns = columns;
        _dbBind = dbBind;
        _cancellationToken = cancellationToken;
        _values = new object[columns.Count];
        _types = new Type[columns.Count];
        for (var i = 0; i < columns.Count; i++)
        {
            var column = columns[i];
            var type = Nullable.GetUnderlyingType(column.PropertyType) ?? column.PropertyType;
            _types[i] = column.IsJson || (type.IsEnum && dbBind.EnumAsString) ? typeof(string) : type.IsEnum ? typeof(int) : type;
        }
    }

    /// <summary>读取并转换一行，下一次读取前驱动可以重复访问同一列。</summary>
    public bool Read()
    {
        ObjectDisposedException.ThrowIf(IsClosed, this);
        _cancellationToken.ThrowIfCancellationRequested();
        if (!_entities.MoveNext()) return false;
        for (var i = 0; i < _columns.Count; i++)
        {
            var column = _columns[i];
            var value = column.PropertyInfo.GetValueFast(_entities.Current);
            var converted = column.IsJson ? _dbBind.SerializeJsonValue(value) : _dbBind.ConvertBulkCopyValue(value, column.PropertyType);
            _values[i] = converted ?? DBNull.Value;
        }
        _rowsRead++;
        return true;
    }

    /// <summary>源列总数不随行内容变化。</summary>
    public int FieldCount => _columns.Count;
    /// <summary>批量源不包含嵌套结果集。</summary>
    public int Depth => 0;
    /// <summary>已枚举源行数；它不代表服务器完成了这些行的提交。</summary>
    public int RecordsAffected => _rowsRead;
    /// <summary>释放后禁止继续读取输入。</summary>
    public bool IsClosed { get; private set; }
    /// <summary>按序号读取当前行缓冲。</summary>
    public object this[int i] => GetValue(i);
    /// <summary>按映射后的数据库列名读取当前行。</summary>
    public object this[string name] => GetValue(GetOrdinal(name));
    /// <summary>批量源只有一个结果集。</summary>
    public bool NextResult() => false;
    /// <summary>返回当前列的数据库名称，驱动可按序号建立目标映射。</summary>
    public string GetName(int i) => _columns[i].ColumnName;
    /// <summary>返回源列类型，JSON 和枚举使用实际传输类型。</summary>
    [return: DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicFields | DynamicallyAccessedMemberTypes.PublicProperties)]
    [UnconditionalSuppressMessage("Trimming", "IL2063", Justification = "源列类型来自保留全部成员的 EntityColumnInfo.PropertyType；JSON 和枚举使用固定标量类型。")]
    public Type GetFieldType(int i) => _types[i];
    /// <summary>源列的类型名称仅供驱动诊断使用。</summary>
    public string GetDataTypeName(int i) => _types[i].Name;
    /// <summary>当前行值已经完成列转换，重复访问不会重复序列化。</summary>
    public object GetValue(int i) => _values[i];
    /// <summary>按驱动提供的数组容量复制当前行，保持有效列数。</summary>
    public int GetValues(object[] values)
    {
        var count = Math.Min(values.Length, _values.Length);
        Array.Copy(_values, values, count);
        return count;
    }
    /// <summary>列名解析只供驱动建立映射，普通热路径直接使用序号。</summary>
    public int GetOrdinal(string name)
    {
        for (var i = 0; i < _columns.Count; i++)
            if (string.Equals(_columns[i].ColumnName, name, StringComparison.OrdinalIgnoreCase)) return i;
        throw new IndexOutOfRangeException($"Column '{name}' was not found.");
    }
    /// <summary>JSON 空值和普通空值统一使用数据库空值。</summary>
    public bool IsDBNull(int i) => _values[i] is DBNull;
    /// <summary>允许绑定器把布尔值转换为数据库整数。</summary>
    public bool GetBoolean(int i) => Convert.ToBoolean(GetValue(i), CultureInfo.InvariantCulture);
    /// <summary>按驱动请求读取字节标量。</summary>
    public byte GetByte(int i) => Convert.ToByte(GetValue(i), CultureInfo.InvariantCulture);
    /// <summary>按驱动请求读取字符标量。</summary>
    public char GetChar(int i) => Convert.ToChar(GetValue(i), CultureInfo.InvariantCulture);
    /// <summary>按驱动请求读取日期值。</summary>
    public DateTime GetDateTime(int i) => Convert.ToDateTime(GetValue(i), CultureInfo.InvariantCulture);
    /// <summary>按驱动请求读取十进制值。</summary>
    public decimal GetDecimal(int i) => Convert.ToDecimal(GetValue(i), CultureInfo.InvariantCulture);
    /// <summary>按驱动请求读取双精度值。</summary>
    public double GetDouble(int i) => Convert.ToDouble(GetValue(i), CultureInfo.InvariantCulture);
    /// <summary>按驱动请求读取单精度值。</summary>
    public float GetFloat(int i) => Convert.ToSingle(GetValue(i), CultureInfo.InvariantCulture);
    /// <summary>数据库绑定器可能把 GUID 转换为文本。</summary>
    public Guid GetGuid(int i) => GetValue(i) is Guid value ? value : Guid.Parse((string)GetValue(i));
    /// <summary>按驱动请求读取短整数。</summary>
    public short GetInt16(int i) => Convert.ToInt16(GetValue(i), CultureInfo.InvariantCulture);
    /// <summary>按驱动请求读取整数。</summary>
    public int GetInt32(int i) => Convert.ToInt32(GetValue(i), CultureInfo.InvariantCulture);
    /// <summary>按驱动请求读取长整数。</summary>
    public long GetInt64(int i) => Convert.ToInt64(GetValue(i), CultureInfo.InvariantCulture);
    /// <summary>文本和 JSON 均由绑定器提供字符串。</summary>
    public string GetString(int i) => (string)GetValue(i);

    /// <summary>二进制只在驱动要求分段读取时复制到驱动缓冲，不创建中间副本。</summary>
    public long GetBytes(int i, long fieldOffset, byte[]? buffer, int bufferOffset, int length)
    {
        var value = (byte[])GetValue(i);
        if (buffer == null) return value.Length;
        var source = value.AsSpan(checked((int)fieldOffset));
        var count = Math.Min(length, source.Length);
        source[..count].CopyTo(buffer.AsSpan(bufferOffset, count));
        return count;
    }

    /// <summary>长文本按驱动请求复制当前片段，不创建字符数组。</summary>
    public long GetChars(int i, long fieldOffset, char[]? buffer, int bufferOffset, int length)
    {
        var value = GetString(i);
        if (buffer == null) return value.Length;
        var source = value.AsSpan(checked((int)fieldOffset));
        var count = Math.Min(length, source.Length);
        source[..count].CopyTo(buffer.AsSpan(bufferOffset, count));
        return count;
    }

    /// <summary>批量传输仅支持标量列和显式 JSON 列。</summary>
    public IDataReader GetData(int i) => throw new NotSupportedException("Nested data readers are not supported.");
    /// <summary>原生批量驱动通过列名和类型建立映射，无额外表结构结果。</summary>
    public DataTable? GetSchemaTable() => null;
    /// <summary>驱动主动关闭与作用域释放采用同一资源所有权。</summary>
    public void Close() => Dispose();
    /// <summary>成功、失败和取消都释放输入枚举器，并解除当前行对大对象的引用。</summary>
    public void Dispose()
    {
        if (IsClosed) return;
        IsClosed = true;
        Array.Clear(_values);
        _entities.Dispose();
    }
}
