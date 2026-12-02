using Apache.IoTDB.DataStructure;

namespace TORM.IoTDB;

/// <summary>
/// IoTDB 查询结果的列名和物化行集合。
/// </summary>
public sealed class IoTdbQueryResult
{
    /// <summary>物化查询默认允许的最大行数，防止无界结果进入长期存活堆。</summary>
    public const int DefaultMaxMaterializedRows = 100_000;

    /// <summary>
    /// 创建已经关闭服务端游标的物化查询结果。
    /// </summary>
    private IoTdbQueryResult(IReadOnlyList<string> columns, IReadOnlyList<IReadOnlyDictionary<string, object?>> rows)
    {
        Columns = columns;
        Rows = rows;
    }

    /// <summary>结果列名。</summary>
    public IReadOnlyList<string> Columns { get; }

    /// <summary>按查询顺序排列的结果行。</summary>
    public IReadOnlyList<IReadOnlyDictionary<string, object?>> Rows { get; }

    /// <summary>
    /// 从 Native SessionDataSet 异步读取结果并关闭服务端游标。
    /// </summary>
    public static async Task<IoTdbQueryResult> ReadAsync(SessionDataSet dataSet, CancellationToken cancellationToken = default, int maxRows = DefaultMaxMaterializedRows)
    {
        ArgumentNullException.ThrowIfNull(dataSet);
        try
        {
            if (maxRows < 1)
                throw new ArgumentOutOfRangeException(nameof(maxRows), maxRows, "IoTDB materialized row limit must be positive.");
            var columns = dataSet.GetColumnNames().ToArray();
            var columnTypes = dataSet.GetColumnTypes();
            bool? includesTimestamp = null;
            var rows = new List<IReadOnlyDictionary<string, object?>>(Math.Min(maxRows, 1024));
            while (await MoveNextAsync(dataSet, cancellationToken).ConfigureAwait(false))
            {
                if (rows.Count == maxRows)
                    throw new InvalidOperationException($"IoTDB query returned more than the materialization limit of {maxRows} rows. Use ReadRowsAsync for streaming consumption.");
                var view = ReadCurrentRow(dataSet, columns, columnTypes, ref includesTimestamp);
                var row = new Dictionary<string, object?>(columns.Length, StringComparer.OrdinalIgnoreCase);
                for (var index = 0; index < columns.Length; index++)
                    row[columns[index]] = view.GetValue(index);
                rows.Add(row);
            }
            return new IoTdbQueryResult(columns, rows);
        }
        finally
        {
            await dataSet.Close().ConfigureAwait(false);
        }
    }

    /// <summary>
    /// 以异步枚举方式逐行读取 Native SessionDataSet，消费者提前退出时仍会关闭服务端游标。
    /// </summary>
    public static async IAsyncEnumerable<IReadOnlyDictionary<string, object?>> ReadRowsAsync(
        SessionDataSet dataSet,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(dataSet);
        try
        {
            var columns = dataSet.GetColumnNames().ToArray();
            var columnTypes = dataSet.GetColumnTypes();
            bool? includesTimestamp = null;
            while (await MoveNextAsync(dataSet, cancellationToken).ConfigureAwait(false))
            {
                var view = ReadCurrentRow(dataSet, columns, columnTypes, ref includesTimestamp);
                var row = new Dictionary<string, object?>(columns.Length, StringComparer.OrdinalIgnoreCase);
                for (var index = 0; index < columns.Length; index++)
                    row[columns[index]] = view.GetValue(index);
                yield return row;
            }
        }
        finally
        {
            await dataSet.Close().ConfigureAwait(false);
        }
    }

    /// <summary>
    /// 按共享列计划把 Native 结果直接映射为目标类型，避免标准查询先创建字典行。
    /// </summary>
    public static async Task<List<T>> ReadMappedAsync<T>(SessionDataSet dataSet, Func<IReadOnlyList<string>, Func<IoTdbRowView, T>> mapperFactory, CancellationToken cancellationToken = default, int maxRows = DefaultMaxMaterializedRows)
    {
        ArgumentNullException.ThrowIfNull(dataSet);
        try
        {
            ArgumentNullException.ThrowIfNull(mapperFactory);
            if (maxRows < 1)
                throw new ArgumentOutOfRangeException(nameof(maxRows), maxRows, "IoTDB mapped row limit must be positive.");
            var columns = dataSet.GetColumnNames().ToArray();
            var columnTypes = dataSet.GetColumnTypes();
            bool? includesTimestamp = null;
            var mapper = mapperFactory(columns) ?? throw new InvalidOperationException("IoTDB mapped query factory returned no row mapper.");
            var rows = new List<T>(Math.Min(maxRows, 1024));
            while (await MoveNextAsync(dataSet, cancellationToken).ConfigureAwait(false))
            {
                if (rows.Count == maxRows)
                    throw new InvalidOperationException($"IoTDB query returned more than the mapped row limit of {maxRows} rows.");
                rows.Add(mapper(ReadCurrentRow(dataSet, columns, columnTypes, ref includesTimestamp)));
            }
            return rows;
        }
        finally
        {
            await dataSet.Close().ConfigureAwait(false);
        }
    }

    /// <summary>原生抓取不接受取消令牌；在抓取前后检查取消，等待在途抓取结束后才允许关闭和归还客户端。</summary>
    internal static async Task<bool> MoveNextAsync(SessionDataSet dataSet, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var hasNext = await dataSet.HasNextAsync().ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        return hasNext;
    }

    /// <summary>直接借用原生序号读取；独立时间列的元数据为 INT64、对象类型为 DateTime，只在首行判定一次。</summary>
    private static IoTdbRowView ReadCurrentRow(SessionDataSet dataSet, string[] columns, IReadOnlyList<string> columnTypes, ref bool? includesTimestamp)
    {
        includesTimestamp ??= columns.Length > 0 && columnTypes[0] == "INT64" && dataSet.GetObjectByIndex(1) is DateTime;
        return new IoTdbRowView(columns, columnTypes, dataSet, includesTimestamp.Value);
    }
}

/// <summary>
/// 提供 IoTDB 当前 Native 行的列序号读取视图，不拥有底层结果内存。
/// </summary>
public readonly struct IoTdbRowView
{
    /// <summary>查询共享列名。</summary>
    private readonly IReadOnlyList<string> _columns;
    /// <summary>查询共享的原生字段类型，普通 TIMESTAMP 字段仍以整数毫秒返回。</summary>
    private readonly IReadOnlyList<string> _columnTypes;
    /// <summary>仅在当前映射调用期间借用的原生游标，不转移关闭责任。</summary>
    private readonly SessionDataSet _dataSet;
    /// <summary>首列是否为原生独立时间，普通整数和时间类型字段不使用此转换。</summary>
    private readonly bool _includesTimestamp;

    /// <summary>创建仅在当前 mapper 调用期间有效的行视图。</summary>
    internal IoTdbRowView(IReadOnlyList<string> columns, IReadOnlyList<string> columnTypes, SessionDataSet dataSet, bool includesTimestamp)
    {
        _columns = columns;
        _columnTypes = columnTypes;
        _dataSet = dataSet;
        _includesTimestamp = includesTimestamp;
    }

    /// <summary>按结果列序号读取时间戳或字段值。</summary>
    public object? GetValue(int ordinal)
    {
        if ((uint)ordinal >= (uint)_columns.Count)
            throw new IndexOutOfRangeException($"IoTDB column ordinal {ordinal} is outside the current row.");
        var nativeOrdinal = ordinal + 1;
        if (_includesTimestamp && ordinal == 0)
            return DateTimeOffset.FromUnixTimeMilliseconds(_dataSet.GetLongByIndex(nativeOrdinal)).UtcDateTime;
        if (_dataSet.IsNullByIndex(nativeOrdinal))
            return null;
        return _columnTypes[ordinal] switch
        {
            "BOOLEAN" => _dataSet.GetBooleanByIndex(nativeOrdinal),
            "INT32" => _dataSet.GetIntByIndex(nativeOrdinal),
            "INT64" or "TIMESTAMP" => _dataSet.GetLongByIndex(nativeOrdinal),
            "FLOAT" => _dataSet.GetFloatByIndex(nativeOrdinal),
            "DOUBLE" => _dataSet.GetDoubleByIndex(nativeOrdinal),
            "TEXT" or "STRING" => _dataSet.GetStringByIndex(nativeOrdinal),
            "BLOB" => _dataSet.GetBlobByIndex(nativeOrdinal)?.Data,
            "DATE" => _dataSet.GetDateByIndex(nativeOrdinal),
            _ => throw new NotSupportedException($"IoTDB Native column type '{_columnTypes[ordinal]}' is not supported.")
        };
    }
}
