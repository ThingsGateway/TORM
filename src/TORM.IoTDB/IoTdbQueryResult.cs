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
        if (maxRows < 1)
            throw new ArgumentOutOfRangeException(nameof(maxRows), maxRows, "IoTDB materialized row limit must be positive.");
        var columns = dataSet.GetColumnNames().ToArray();
        var rows = new List<IReadOnlyDictionary<string, object?>>(Math.Min(maxRows, 1024));
        try
        {
            while (await dataSet.HasNextAsync().WaitAsync(cancellationToken).ConfigureAwait(false))
            {
                if (rows.Count == maxRows)
                    throw new InvalidOperationException($"IoTDB query returned more than the materialization limit of {maxRows} rows. Use ReadRowsAsync for streaming consumption.");
                var record = dataSet.Next();
                var row = new Dictionary<string, object?>(columns.Length, StringComparer.OrdinalIgnoreCase);
                var includesTimestamp = columns.Length == record.Values.Count + 1;
                for (var index = 0; index < columns.Length; index++)
                {
                    if (includesTimestamp && index == 0)
                    {
                        row[columns[index]] = DateTimeOffset.FromUnixTimeMilliseconds(record.Timestamps).UtcDateTime;
                        continue;
                    }
                    var valueIndex = includesTimestamp ? index - 1 : index;
                    row[columns[index]] = valueIndex >= 0 && valueIndex < record.Values.Count ? record.Values[valueIndex] : null;
                }
                rows.Add(row);
            }
        }
        finally
        {
            await dataSet.Close().ConfigureAwait(false);
        }
        return new IoTdbQueryResult(columns, rows);
    }

    /// <summary>
    /// 以异步枚举方式逐行读取 Native SessionDataSet，消费者提前退出时仍会关闭服务端游标。
    /// </summary>
    public static async IAsyncEnumerable<IReadOnlyDictionary<string, object?>> ReadRowsAsync(
        SessionDataSet dataSet,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(dataSet);
        var columns = dataSet.GetColumnNames().ToArray();
        try
        {
            while (await dataSet.HasNextAsync().WaitAsync(cancellationToken).ConfigureAwait(false))
            {
                var record = dataSet.Next();
                var row = new Dictionary<string, object?>(columns.Length, StringComparer.OrdinalIgnoreCase);
                var includesTimestamp = columns.Length == record.Values.Count + 1;
                for (var index = 0; index < columns.Length; index++)
                {
                    if (includesTimestamp && index == 0)
                    {
                        row[columns[index]] = DateTimeOffset.FromUnixTimeMilliseconds(record.Timestamps).UtcDateTime;
                        continue;
                    }
                    var valueIndex = includesTimestamp ? index - 1 : index;
                    row[columns[index]] = valueIndex >= 0 && valueIndex < record.Values.Count ? record.Values[valueIndex] : null;
                }
                yield return row;
            }
        }
        finally
        {
            await dataSet.Close().ConfigureAwait(false);
        }
    }
}
