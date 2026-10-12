using Apache.IoTDB;
using Apache.IoTDB.DataStructure;

using System.Diagnostics.CodeAnalysis;

namespace TORM.IoTDB;

/// <summary>
/// IoTDB 树模型 Native API 客户端，负责设备路径、measurement schema 和 Tablet/Record 写入。
/// </summary>
public sealed class IoTdbTreeClient : IAsyncDisposable, IDisposable
{
    /// <summary>树模型连接和根路径配置。</summary>
    private readonly IoTdbConnectionOptions _options;
    /// <summary>Apache Native SessionPool。</summary>
    private readonly SessionPool _pool;
    /// <summary>串行化首次连接池打开操作。</summary>
    private readonly SemaphoreSlim _openGate = new(1, 1);
    /// <summary>连接池已成功打开的原子状态。</summary>
    private int _opened;
    /// <summary>客户端已经释放的原子状态。</summary>
    private int _disposed;

    /// <summary>
    /// 使用树模型连接选项创建客户端。
    /// </summary>
    public IoTdbTreeClient(IoTdbConnectionOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        options.Validate();
        if (options.Model != IoTdbModel.Tree)
            throw new ArgumentException("Tree client requires IoTDB tree model options.", nameof(options));
        _options = options;
        var builder = new SessionPool.Builder()
            .SetHost(options.DataSource)
            .SetPort(options.Port)
            .SetUsername(options.Username)
            .SetPassword(options.Password)
            .SetPoolSize(options.PoolSize)
            .SetFetchSize(options.FetchSize)
            .SetConnectionTimeoutInMs(options.ConnectionTimeoutInMs)
            .SetPoolWaitTimeoutInMs(options.PoolWaitTimeoutInMs)
            .SetEnableRpcCompression(options.Compression)
            .SetZoneId(options.ZoneId)
            .SetUseSsl(options.UseSsl);
        if (!string.IsNullOrWhiteSpace(options.CertificatePath))
            builder.SetCertificatePath(options.CertificatePath);
        if (options.NodeUrls.Count > 0)
            builder.SetNodeUrl(options.NodeUrls.ToList());
        _pool = builder.Build();
    }

    /// <summary>
    /// 当前连接池可用客户端数。
    /// </summary>
    public int AvailableClients => _pool.AvailableClients;

    /// <summary>
    /// 打开树模型连接池。
    /// </summary>
    public async Task OpenAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed != 0, this);
        if (Volatile.Read(ref _opened) != 0)
            return;
        await _openGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (Volatile.Read(ref _opened) == 0)
            {
                await _pool.Open(cancellationToken).ConfigureAwait(false);
                Volatile.Write(ref _opened, 1);
            }
        }
        finally
        {
            _openGate.Release();
        }
    }

    /// <summary>
    /// 创建树模型根数据库。
    /// </summary>
    public async Task InitDatabaseAsync(CancellationToken cancellationToken = default)
    {
        await OpenAsync(cancellationToken).ConfigureAwait(false);
        if (!await DatabaseExistsAsync(_options.RootPath!, cancellationToken).ConfigureAwait(false))
            await ExecuteStatusAsync(() => _pool.CreateDatabase(_options.RootPath!), "create tree database").ConfigureAwait(false);
    }

    /// <summary>
    /// 根据实体属性创建设备路径下的 measurement schema。
    /// </summary>
    public async Task InitDeviceSchemaAsync<[System.Diagnostics.CodeAnalysis.DynamicallyAccessedMembers(System.Diagnostics.CodeAnalysis.DynamicallyAccessedMemberTypes.All)] T>(string devicePath, CancellationToken cancellationToken = default) where T : class
    {
        var schema = IoTdbTreeSchema.FromType<T>();
        var path = IoTdbIdentifier.ResolveDevicePath(_options.RootPath!, devicePath);
        await InitDatabaseAsync(cancellationToken).ConfigureAwait(false);
        var paths = schema.Measurements.Select(measurement => $"{path}.{measurement.Name}").ToList();
        var types = schema.Measurements.Select(measurement => IoTdbValueConverter.ToNativeType(measurement.DataType)).ToList();
        var encodings = schema.Measurements.Select(_ => TSEncoding.PLAIN).ToList();
        var compressors = schema.Measurements.Select(_ => Compressor.UNCOMPRESSED).ToList();
        await ExecuteStatusAsync(() => _pool.CreateMultiTimeSeriesAsync(paths, types, encodings, compressors), "create tree measurements").ConfigureAwait(false);
    }

    /// <summary>
    /// 将同一设备的一批实体作为树模型 Tablet 写入。
    /// </summary>
    public async Task<int> InsertTabletAsync<[System.Diagnostics.CodeAnalysis.DynamicallyAccessedMembers(System.Diagnostics.CodeAnalysis.DynamicallyAccessedMemberTypes.All)] T>(string devicePath, IEnumerable<T> entities, CancellationToken cancellationToken = default) where T : class
    {
        ArgumentNullException.ThrowIfNull(entities);
        var values = entities as IReadOnlyList<T> ?? entities.ToArray();
        if (values.Count == 0)
            return 0;
        var plan = TreeWritePlan<T>.Value;
        var schema = plan.Schema;
        var path = IoTdbIdentifier.ResolveDevicePath(_options.RootPath!, devicePath);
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
            timestamps.Add(IoTdbValueConverter.ToUnixMilliseconds(plan.TimestampGetter(entity)!));
        }
        var tablet = new Tablet(path, plan.Measurements, plan.NativeTypes, rowValues, timestamps);
        await ExecuteStatusAsync(() => _pool.InsertTabletAsync(tablet), "insert tree tablet").ConfigureAwait(false);
        return values.Count;
    }

    /// <summary>
    /// 将已经按固定 measurement 计划组织的动态行直接写入树模型 Tablet，不复制调用方拥有的行容器。
    /// </summary>
    public async Task<int> InsertTabletAsync(string devicePath, IReadOnlyList<string> measurements, IReadOnlyList<IoTdbDataType> dataTypes, List<List<object?>> rows, List<long> timestamps, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(devicePath);
        ArgumentNullException.ThrowIfNull(measurements);
        ArgumentNullException.ThrowIfNull(dataTypes);
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(timestamps);
        if (measurements.Count == 0 || measurements.Count != dataTypes.Count || rows.Count != timestamps.Count)
            throw new ArgumentException("IoTDB dynamic tree Tablet measurements, types, rows and timestamps must have matching lengths.");
        for (var index = 0; index < measurements.Count; index++)
            IoTdbIdentifier.Validate(measurements[index], nameof(measurements));
        for (var index = 0; index < rows.Count; index++)
        {
            if (rows[index].Count != measurements.Count)
                throw new ArgumentException("IoTDB dynamic tree Tablet row width must match the measurement count.", nameof(rows));
            for (var columnIndex = 0; columnIndex < measurements.Count; columnIndex++)
                rows[index][columnIndex] = IoTdbValueConverter.ConvertValue(rows[index][columnIndex], dataTypes[columnIndex]);
        }
        if (rows.Count == 0)
            return 0;
        var path = IoTdbIdentifier.ResolveDevicePath(_options.RootPath!, devicePath);
        var nativeTypes = new List<TSDataType>(dataTypes.Count);
        for (var index = 0; index < dataTypes.Count; index++)
            nativeTypes.Add(IoTdbValueConverter.ToNativeType(dataTypes[index]));
        var nativeMeasurements = measurements as List<string> ?? measurements.ToList();
        await EnsureOpenAsync(cancellationToken).ConfigureAwait(false);
        var tablet = new Tablet(path, nativeMeasurements, nativeTypes, rows, timestamps);
        await ExecuteStatusAsync(() => _pool.InsertTabletAsync(tablet), "insert dynamic tree tablet").ConfigureAwait(false);
        return rows.Count;
    }

    /// <summary>
    /// 将单条实体作为树模型 Record 写入。
    /// </summary>
    public async Task<int> InsertRecordAsync<[System.Diagnostics.CodeAnalysis.DynamicallyAccessedMembers(System.Diagnostics.CodeAnalysis.DynamicallyAccessedMemberTypes.All)] T>(string devicePath, T entity, CancellationToken cancellationToken = default) where T : class
    {
        ArgumentNullException.ThrowIfNull(entity);
        var plan = TreeWritePlan<T>.Value;
        var path = IoTdbIdentifier.ResolveDevicePath(_options.RootPath!, devicePath);
        await EnsureOpenAsync(cancellationToken).ConfigureAwait(false);
        var timestamp = IoTdbValueConverter.ToUnixMilliseconds(plan.TimestampGetter(entity)!);
        var values = new List<object?>(plan.Getters.Length);
        for (var index = 0; index < plan.Getters.Length; index++)
            values.Add(IoTdbValueConverter.ConvertValue(plan.Getters[index](entity), plan.DataTypes[index]));
        await ExecuteStatusAsync(() => _pool.InsertRecordAsync(path, new RowRecord(timestamp, values, plan.Measurements, plan.NativeTypes)), "insert tree record").ConfigureAwait(false);
        return 1;
    }

    /// <summary>
    /// 确保动态设备 measurement 已创建，已存在时保持幂等。
    /// </summary>
    public async Task EnsureTimeSeriesAsync(string devicePath, string measurement, IoTdbDataType dataType, CancellationToken cancellationToken = default)
    {
        var path = IoTdbIdentifier.ResolveDevicePath(_options.RootPath!, devicePath);
        IoTdbIdentifier.Validate(measurement, nameof(measurement));
        await EnsureOpenAsync(cancellationToken).ConfigureAwait(false);
        var fullPath = $"{path}.{measurement}";
        if (!await _pool.CheckTimeSeriesExistsAsync(fullPath).ConfigureAwait(false))
            await ExecuteStatusAsync(() => _pool.CreateTimeSeries(fullPath, IoTdbValueConverter.ToNativeType(dataType), TSEncoding.PLAIN, Compressor.UNCOMPRESSED), "create tree measurement").ConfigureAwait(false);
    }

    /// <summary>
    /// 将单个动态 measurement 的原始值写入树模型。
    /// </summary>
    public async Task<int> InsertRecordAsync(string devicePath, long timestamp, string measurement, object? value, IoTdbDataType dataType, CancellationToken cancellationToken = default)
    {
        var path = IoTdbIdentifier.ResolveDevicePath(_options.RootPath!, devicePath);
        IoTdbIdentifier.Validate(measurement, nameof(measurement));
        await EnsureOpenAsync(cancellationToken).ConfigureAwait(false);
        var record = new RowRecord(timestamp, [IoTdbValueConverter.ConvertValue(value, dataType)!], [measurement], [IoTdbValueConverter.ToNativeType(dataType)]);
        await ExecuteStatusAsync(() => _pool.InsertRecordAsync(path, record), "insert tree record").ConfigureAwait(false);
        return 1;
    }

    /// <summary>
    /// 执行树模型查询并将 SessionDataSet 物化为字典行。
    /// </summary>
    public async Task<IoTdbQueryResult> ExecuteQueryAsync(string sql, CancellationToken cancellationToken = default, int maxRows = IoTdbQueryResult.DefaultMaxMaterializedRows)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sql);
        await EnsureOpenAsync(cancellationToken).ConfigureAwait(false);
        using var dataSet = await _pool.ExecuteQueryStatementAsync(sql).ConfigureAwait(false);
        return await IoTdbQueryResult.ReadAsync(dataSet, cancellationToken, maxRows).ConfigureAwait(false);
    }

    /// <summary>
    /// 执行树模型查询并以异步枚举逐行消费结果，避免一次性物化全部行。
    /// </summary>
    public async IAsyncEnumerable<IReadOnlyDictionary<string, object?>> ExecuteQueryRowsAsync(
        string sql,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sql);
        await EnsureOpenAsync(cancellationToken).ConfigureAwait(false);
        using var dataSet = await _pool.ExecuteQueryStatementAsync(sql).ConfigureAwait(false);
        await foreach (var row in IoTdbQueryResult.ReadRowsAsync(dataSet, cancellationToken).ConfigureAwait(false))
            yield return row;
    }

    /// <summary>
    /// 执行树模型非查询语句。
    /// </summary>
    public async Task<int> ExecuteNonQueryAsync(string sql, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sql);
        await EnsureOpenAsync(cancellationToken).ConfigureAwait(false);
        return await ExecuteStatusAsync(() => _pool.ExecuteNonQueryStatementAsync(sql), "execute tree statement").ConfigureAwait(false);
    }

    /// <summary>
    /// 关闭树模型连接池。
    /// </summary>
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 0 && Volatile.Read(ref _opened) != 0)
            _pool.Dispose();
        _openGate.Dispose();
    }

    /// <summary>
    /// 异步关闭树模型连接池。
    /// </summary>
    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 0 && Volatile.Read(ref _opened) != 0)
            await _pool.Close().ConfigureAwait(false);
        _openGate.Dispose();
        GC.SuppressFinalize(this);
    }

    /// <summary>
    /// 确保连接池可执行当前操作。
    /// </summary>
    private async Task EnsureOpenAsync(CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_disposed != 0, this);
        if (Volatile.Read(ref _opened) == 0 || !_pool.IsOpen())
            await OpenAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// 查询树模型数据库列表，避免重复创建已存在的根数据库。
    /// </summary>
    private async Task<bool> DatabaseExistsAsync(string database, CancellationToken cancellationToken)
    {
        using var dataSet = await _pool.ExecuteQueryStatementAsync("SHOW DATABASES").ConfigureAwait(false);
        try
        {
            while (await dataSet.HasNextAsync().WaitAsync(cancellationToken).ConfigureAwait(false))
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
/// 缓存树模型泛型实体的 measurement 元数据、类型列表和强类型 getter。
/// </summary>
internal static class TreeWritePlan<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T> where T : class
{
    /// <summary>当前实体类型共享的树模型写入计划。</summary>
    public static readonly IoTdbTreeWritePlan<T> Value = IoTdbTreeWritePlan<T>.Create();
}

/// <summary>
/// 树模型 Native Tablet 的静态写入计划。
/// </summary>
internal sealed class IoTdbTreeWritePlan<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T> where T : class
{
    /// <summary>创建固定 measurement 顺序和 getter 的树模型写入计划。</summary>
    private IoTdbTreeWritePlan(IoTdbTreeSchema schema, List<string> measurements, List<TSDataType> nativeTypes, IoTdbDataType[] dataTypes, Func<T, object?>[] getters, Func<T, object?> timestampGetter)
    {
        Schema = schema;
        Measurements = measurements;
        NativeTypes = nativeTypes;
        DataTypes = dataTypes;
        Getters = getters;
        TimestampGetter = timestampGetter;
    }

    /// <summary>实体树模型 schema。</summary>
    public IoTdbTreeSchema Schema { get; }
    /// <summary>Native Tablet measurement 名称。</summary>
    public List<string> Measurements { get; }
    /// <summary>Native Tablet measurement 类型。</summary>
    public List<TSDataType> NativeTypes { get; }
    /// <summary>TORM measurement 类型。</summary>
    public IoTdbDataType[] DataTypes { get; }
    /// <summary>measurement getter。</summary>
    public Func<T, object?>[] Getters { get; }
    /// <summary>时间戳 getter。</summary>
    public Func<T, object?> TimestampGetter { get; }

    /// <summary>从实体 schema 创建共享写入计划。</summary>
    public static IoTdbTreeWritePlan<T> Create()
    {
        var schema = IoTdbTreeSchema.FromType<T>();
        var measurements = schema.Measurements.Select(measurement => measurement.Name).ToList();
        var nativeTypes = schema.Measurements.Select(measurement => IoTdbValueConverter.ToNativeType(measurement.DataType)).ToList();
        var dataTypes = schema.Measurements.Select(measurement => measurement.DataType).ToArray();
        var getters = schema.Measurements.Select(measurement => CreateGetter(measurement.Property)).ToArray();
        return new IoTdbTreeWritePlan<T>(schema, measurements, nativeTypes, dataTypes, getters, CreateGetter(schema.TimestampProperty));
    }

    /// <summary>编译属性访问委托，避免批次循环调用反射。</summary>
    private static Func<T, object?> CreateGetter(System.Reflection.PropertyInfo property)
    {
        var parameter = System.Linq.Expressions.Expression.Parameter(typeof(T), "entity");
        var body = System.Linq.Expressions.Expression.Convert(System.Linq.Expressions.Expression.Property(parameter, property), typeof(object));
        return System.Linq.Expressions.Expression.Lambda<Func<T, object?>>(body, parameter).Compile();
    }
}
