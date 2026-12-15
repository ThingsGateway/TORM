using System.Text;

using TDengine.Driver;
using TDengine.Driver.Client.Websocket;

namespace TORM.TaosData;

/// <summary>
/// 直接拥有 TDengine Native/WebSocket result 的非 ADO 行 reader。
/// </summary>
public sealed class TdengineRowReader : IDisposable, IAsyncDisposable
{
    private readonly IReadOnlyDictionary<string, int> _ordinals;
    private IRows? _rows;

    /// <summary>
    /// 使用底层 result 创建行 reader。
    /// </summary>
    internal TdengineRowReader(IRows rows)
    {
        _rows = rows ?? throw new ArgumentNullException(nameof(rows));
        Columns = Enumerable.Range(0, rows.FieldCount).Select(index => new TdengineColumn(rows.GetName(index), rows.GetDataTypeName(index), rows.GetFieldType(index), index)).ToArray();
        _ordinals = Columns.ToDictionary(column => column.Name, column => column.Ordinal, StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>共享列元数据。</summary>
    public IReadOnlyList<TdengineColumn> Columns { get; }
    /// <summary>reader 是否已释放。</summary>
    public bool IsClosed => _rows == null;

    /// <summary>
    /// 读取下一行。
    /// </summary>
    public bool Read() => (_rows ?? throw new ObjectDisposedException(nameof(TdengineRowReader))).Read();

    /// <summary>读取下一行，只在 WebSocket 缓冲块耗尽时等待网络响应。</summary>
    public ValueTask<bool> ReadAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var rows = _rows ?? throw new ObjectDisposedException(nameof(TdengineRowReader));
        return rows is WSRows webSocket
            ? webSocket.ReadAsync(cancellationToken)
            : ValueTask.FromResult(rows.Read());
    }

    /// <summary>
    /// 读取当前行指定列值。
    /// </summary>
    public object? GetValue(int ordinal)
    {
        var rows = _rows ?? throw new ObjectDisposedException(nameof(TdengineRowReader));
        if (rows.IsDBNull(ordinal)) return null;
        var value = rows.GetValue(ordinal);
        if (value is not byte[] bytes) return value;
        var dataType = Columns[ordinal].DataTypeName;
        if (dataType is not ("BINARY" or "NCHAR" or "VARCHAR" or "JSON"))
            return value;
        var length = bytes.Length;
        while (length > 0 && bytes[length - 1] == 0)
            length--;
        return Encoding.UTF8.GetString(bytes.AsSpan(0, length));
    }

    /// <summary>
    /// 按不区分大小写的列名读取当前行值。
    /// </summary>
    public object? GetValue(string name) => GetValue(GetOrdinal(name));

    /// <summary>
    /// 解析共享列元数据中的列序号。
    /// </summary>
    public int GetOrdinal(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        return _ordinals.TryGetValue(name, out var ordinal) ? ordinal : throw new IndexOutOfRangeException($"TDengine column '{name}' was not found.");
    }

    /// <summary>
    /// 释放底层 Native pointer 或 WebSocket result id。
    /// </summary>
    public void Dispose()
    {
        Interlocked.Exchange(ref _rows, null)?.Dispose();
        GC.SuppressFinalize(this);
    }

    /// <summary>转移并释放结果所有权，等待 WebSocket 释放帧发送完毕。</summary>
    public ValueTask DisposeAsync()
    {
        var rows = Interlocked.Exchange(ref _rows, null);
        GC.SuppressFinalize(this);
        return rows == null ? ValueTask.CompletedTask : ReleaseRowsAsync(rows);
    }

    /// <summary>供 reader 及未成功构造 reader 的调用释放所拥有的驱动结果。</summary>
    internal static ValueTask ReleaseRowsAsync(IRows rows)
    {
        if (rows is WSRows webSocket)
            return new ValueTask(webSocket.DisposeAsync());
        rows.Dispose();
        return ValueTask.CompletedTask;
    }
}

/// <summary>
/// TDengine 查询列元数据。
/// </summary>
public sealed record TdengineColumn(string Name, string DataTypeName, Type ClrType, int Ordinal);
