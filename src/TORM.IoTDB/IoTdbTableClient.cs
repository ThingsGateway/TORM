using Apache.IoTDB;
using Apache.IoTDB.DataStructure;

using System.Diagnostics.CodeAnalysis;

namespace TORM.IoTDB;

/// <summary>
/// IoTDB 表模型 Native API 客户端，负责数据库、表模型 schema 和 Tablet 写入。
/// </summary>
public sealed class IoTdbTableClient : IAsyncDisposable, IDisposable
{
    /// <summary>表模型连接和数据库配置。</summary>
    private readonly IoTdbConnectionOptions _options;
    /// <summary>表方言的Apache Native SessionPool。</summary>
    private readonly IoTdbSessionPool _pool;
    /// <summary>串行化首次打开与关闭；保留门闩供已排队调用醒来检查释放状态。</summary>
    private readonly SemaphoreSlim _openGate = new(1, 1);
    /// <summary>覆盖查询结果集及所有写入操作的原生连接使用权。</summary>
    private readonly IoTdbOperationLifetime _operations = new();
    /// <summary>连接池已成功打开的原子状态。</summary>
    private int _opened;
    /// <summary>客户端已经释放的原子状态。</summary>
    private int _disposed;

    /// <summary>
    /// 使用表模型连接选项创建客户端。
    /// </summary>
    public IoTdbTableClient(IoTdbConnectionOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        options.Validate();
        if (options.Model != IoTdbModel.Table)
            throw new ArgumentException("Table client requires IoTDB table model options.", nameof(options));
        _options = options;
        _pool = IoTdbSessionPool.Create(options);
    }

    /// <summary>
    /// 打开表模型连接池。
    /// </summary>
    public async Task OpenAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed != 0, this);
        if (Volatile.Read(ref _opened) != 0)
            return;
        await _openGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            ObjectDisposedException.ThrowIf(_disposed != 0, this);
            if (Volatile.Read(ref _opened) == 0)
            {
                await IoTdbSessionPool.OpenAsync(_pool, cancellationToken).ConfigureAwait(false);
                Volatile.Write(ref _opened, 1);
            }
        }
        finally
        {
            _openGate.Release();
        }
    }

    /// <summary>
    /// 创建表模型数据库。
    /// </summary>
    public async Task InitDatabaseAsync(CancellationToken cancellationToken = default)
    {
        using var operation = _operations.Enter(this);
        await EnsureOpenAsync(cancellationToken).ConfigureAwait(false);
        if (!await DatabaseExistsAsync(_options.Database!, cancellationToken).ConfigureAwait(false))
            await ExecuteStatusAsync(() => _pool.ExecuteNonQueryStatementAsync($"CREATE DATABASE {_options.Database}"), "create table database").ConfigureAwait(false);
        await ExecuteStatusAsync(() => _pool.ExecuteNonQueryStatementAsync($"USE {_options.Database}"), "select table database").ConfigureAwait(false);
    }

    /// <summary>
    /// 根据实体属性创建表模型表和列类别。
    /// </summary>
    public async Task InitTableAsync<[System.Diagnostics.CodeAnalysis.DynamicallyAccessedMembers(System.Diagnostics.CodeAnalysis.DynamicallyAccessedMemberTypes.All)] T>(CancellationToken cancellationToken = default) where T : class
    {
        var schema = IoTdbTableSchema.FromType<T>();
        using var operation = _operations.Enter(this);
        await InitDatabaseAsync(cancellationToken).ConfigureAwait(false);
        var definitions = schema.Columns
            .Select(column => $"{IoTdbIdentifier.Quote(column.Name)} {IoTdbValueConverter.ToNativeType(column.DataType)} {ToNativeCategory(column.Category)}")
            .ToList();
        var sql = $"CREATE TABLE IF NOT EXISTS {IoTdbIdentifier.Quote(schema.TableName)} ({string.Join(", ", definitions)})";
        await ExecuteStatusAsync(() => _pool.ExecuteNonQueryStatementAsync(sql), "create table").ConfigureAwait(false);
    }

    /// <summary>
    /// 将一批表模型实体转换成 Tablet 并写入数据库。
    /// </summary>
    public async Task<int> InsertAsync<[System.Diagnostics.CodeAnalysis.DynamicallyAccessedMembers(System.Diagnostics.CodeAnalysis.DynamicallyAccessedMemberTypes.All)] T>(IEnumerable<T> entities, CancellationToken cancellationToken = default) where T : class
    {
        ArgumentNullException.ThrowIfNull(entities);
        var values = entities as IReadOnlyList<T> ?? entities.ToArray();
        if (values.Count == 0)
            return 0;
        var plan = TableWritePlan<T>.Value;
        var schema = plan.Schema;
        using var operation = _operations.Enter(this);
        await EnsureOpenAsync(cancellationToken).ConfigureAwait(false);
        var rowValues = new List<List<object?>>(values.Count);
        var timestamps = new List<long>(values.Count);
        for (var rowIndex = 0; rowIndex < values.Count; rowIndex++)
        {
            var entity = values[rowIndex];
            var row = new List<object?>(plan.Getters.Length);
            for (var columnIndex = 0; columnIndex < plan.Getters.Length; columnIndex++)
                row.Add(IoTdbValueConverter.ConvertValue(plan.Getters[columnIndex](entity), plan.DataTypes[columnIndex]));
            rowValues.Add(row);
            timestamps.Add(IoTdbValueConverter.ToUnixMilliseconds(plan.TimeGetter(entity)!));
        }
        var tablet = new Tablet(schema.TableName, plan.Columns, plan.Categories, plan.NativeTypes, rowValues, timestamps);
        await ExecuteStatusAsync(() => _pool.InsertTableAsync(tablet), "insert table tablet").ConfigureAwait(false);
        return values.Count;
    }

    /// <summary>
    /// 使用动态列定义写入表模型 Tablet，供 Gateway 宽表 writer 使用。
    /// </summary>
    public async Task<int> InsertAsync(string tableName, IReadOnlyList<string> columns, IReadOnlyList<IoTdbColumnCategory> categories, IReadOnlyList<IoTdbDataType> dataTypes, List<List<object?>> rows, List<long> timestamps, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tableName);
        if (columns.Count == 0 || columns.Count != categories.Count || columns.Count != dataTypes.Count || rows.Count != timestamps.Count)
            throw new ArgumentException("IoTDB dynamic Tablet columns and rows must have matching lengths.");
        IoTdbIdentifier.Validate(tableName, nameof(tableName));
        using var operation = _operations.Enter(this);
        await EnsureOpenAsync(cancellationToken).ConfigureAwait(false);
        var nativeCategories = categories.Select(category => category switch
        {
            IoTdbColumnCategory.Tag => ColumnCategory.TAG,
            IoTdbColumnCategory.Attribute => ColumnCategory.ATTRIBUTE,
            IoTdbColumnCategory.Field => ColumnCategory.FIELD,
            _ => throw new ArgumentException("IoTDB dynamic Tablet does not accept TIME in the column list.", nameof(categories))
        }).ToList();
        var nativeTypes = dataTypes.Select(IoTdbValueConverter.ToNativeType).ToList();
        for (var rowIndex = 0; rowIndex < rows.Count; rowIndex++)
        {
            if (rows[rowIndex].Count != columns.Count)
                throw new ArgumentException("IoTDB dynamic Tablet row width must match the column count.", nameof(rows));
        }
        var tablet = new Tablet(tableName, columns as List<string> ?? columns.ToList(), nativeCategories, nativeTypes, rows, timestamps);
        await ExecuteStatusAsync(() => _pool.InsertTableAsync(tablet), "insert dynamic table tablet").ConfigureAwait(false);
        return rows.Count;
    }

    /// <summary>
    /// 执行表模型查询并将 SessionDataSet 物化为字典行。
    /// </summary>
    public async Task<IoTdbQueryResult> ExecuteQueryAsync(string sql, CancellationToken cancellationToken = default, int maxRows = IoTdbQueryResult.DefaultMaxMaterializedRows)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sql);
        using var operation = _operations.Enter(this);
        await EnsureOpenAsync(cancellationToken).ConfigureAwait(false);
        var query = await _pool.QueryAsync(sql).ConfigureAwait(false);
        await using var queryLifetime = query.ConfigureAwait(false);
        var dataSet = query.DataSet;
        return await IoTdbQueryResult.ReadAsync(dataSet, cancellationToken, maxRows).ConfigureAwait(false);
    }

    /// <summary>
    /// 执行表模型查询并以异步枚举逐行消费结果，避免一次性物化全部行。
    /// </summary>
    public async IAsyncEnumerable<IReadOnlyDictionary<string, object?>> ExecuteQueryRowsAsync(
        string sql,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sql);
        using var operation = _operations.Enter(this);
        await EnsureOpenAsync(cancellationToken).ConfigureAwait(false);
        var query = await _pool.QueryAsync(sql).ConfigureAwait(false);
        await using var queryLifetime = query.ConfigureAwait(false);
        var dataSet = query.DataSet;
        await foreach (var row in IoTdbQueryResult.ReadRowsAsync(dataSet, cancellationToken).ConfigureAwait(false))
            yield return row;
    }

    /// <summary>
    /// 执行表模型查询并通过一次列计划直接映射目标记录，标准窄表查询不创建中间字典。
    /// </summary>
    public async Task<List<T>> ExecuteMappedQueryAsync<T>(string sql, Func<IReadOnlyList<string>, Func<IoTdbRowView, T>> mapperFactory, CancellationToken cancellationToken = default, int maxRows = IoTdbQueryResult.DefaultMaxMaterializedRows)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sql);
        ArgumentNullException.ThrowIfNull(mapperFactory);
        using var operation = _operations.Enter(this);
        await EnsureOpenAsync(cancellationToken).ConfigureAwait(false);
        var query = await _pool.QueryAsync(sql).ConfigureAwait(false);
        await using var queryLifetime = query.ConfigureAwait(false);
        var dataSet = query.DataSet;
        return await IoTdbQueryResult.ReadMappedAsync(dataSet, mapperFactory, cancellationToken, maxRows).ConfigureAwait(false);
    }

    /// <summary>
    /// 执行表模型非查询语句。
    /// </summary>
    public async Task<int> ExecuteNonQueryAsync(string sql, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sql);
        using var operation = _operations.Enter(this);
        await EnsureOpenAsync(cancellationToken).ConfigureAwait(false);
        return await ExecuteStatusAsync(() => _pool.ExecuteNonQueryStatementAsync(sql), "execute table statement").ConfigureAwait(false);
    }

    /// <summary>
    /// 关闭表模型连接池。
    /// </summary>
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
            return;
        _operations.StopAsync().GetAwaiter().GetResult();
        _openGate.Wait();
        try
        {
            IoTdbSessionPool.CloseAsync(_pool, disposePool: true).GetAwaiter().GetResult();
        }
        finally
        {
            _openGate.Release();
        }
    }

    /// <summary>
    /// 异步关闭表模型连接池。
    /// </summary>
    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
            return;
        await _operations.StopAsync().ConfigureAwait(false);
        await _openGate.WaitAsync().ConfigureAwait(false);
        try
        {
            await IoTdbSessionPool.CloseAsync(_pool, disposePool: true).ConfigureAwait(false);
        }
        finally
        {
            _openGate.Release();
        }
        GC.SuppressFinalize(this);
    }

    /// <summary>
    /// 确保连接池可执行当前操作。
    /// </summary>
    private async Task EnsureOpenAsync(CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_disposed != 0, this);
        await OpenAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// 查询表模型数据库列表，避免重复创建已存在的数据库。
    /// </summary>
    private async Task<bool> DatabaseExistsAsync(string database, CancellationToken cancellationToken)
    {
        var query = await _pool.QueryAsync("SHOW DATABASES").ConfigureAwait(false);
        await using var queryLifetime = query.ConfigureAwait(false);
        var dataSet = query.DataSet;
        try
        {
            while (await IoTdbQueryResult.MoveNextAsync(dataSet, cancellationToken).ConfigureAwait(false))
            {
                var values = dataSet.Next().Values;
                if (values.Any(value => string.Equals(value?.ToString(), database, StringComparison.Ordinal)))
                    return true;
            }
            return false;
        }
        finally
        {
            await dataSet.Close().ConfigureAwait(false);
        }
    }

    /// <summary>
    /// 将表模型列类别转换为 DDL 关键字。
    /// </summary>
    private static string ToNativeCategory(IoTdbColumnCategory category) => category switch
    {
        IoTdbColumnCategory.Tag => "TAG",
        IoTdbColumnCategory.Attribute => "ATTRIBUTE",
        IoTdbColumnCategory.Field => "FIELD",
        _ => "TIME"
    };

    /// <summary>
    /// 执行 Native 状态操作并把非零状态转为明确异常。
    /// </summary>
    private static async Task<int> ExecuteStatusAsync(Func<Task<int>> operation, string action)
    {
        var status = await operation().ConfigureAwait(false);
        if (status != 0)
            throw new IoTdbOperationException($"IoTDB {action} failed with status {status}.");
        return status;
    }
}

/// <summary>
/// 缓存表模型泛型实体的列元数据、类型列表和强类型 getter，避免每批重复反射。
/// </summary>
internal static class TableWritePlan<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T> where T : class
{
    /// <summary>当前实体类型共享的表模型写入计划。</summary>
    public static readonly IoTdbTableWritePlan<T> Value = IoTdbTableWritePlan<T>.Create();
}

