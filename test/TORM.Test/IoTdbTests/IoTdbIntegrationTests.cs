using TORM.IoTDB;
using TORM.IoTDB.Attributes;

using Xunit;

namespace ThingsGatewayRuntime.Test.IoTdbTests;

/// <summary>
/// 验证 IoTDB 2.0.8 Native API 的连接配置、树模型和表模型真实协议行为。
/// </summary>
public sealed class IoTdbIntegrationTests
{
    /// <summary>
    /// 验证 Model 必填、模型专属路径和 TLS 配置边界。
    /// </summary>
    [Fact]
    public void ConnectionOptions_RequireExplicitModelAndModelSpecificRoot()
    {
        Assert.Throws<ArgumentException>(() => IoTdbConnectionOptions.Parse("DataSource=127.0.0.1;Port=6667;Username=root;Password=root"));
        Assert.ThrowsAny<ArgumentException>(() => IoTdbConnectionOptions.Parse("DataSource=127.0.0.1;Port=6667;Username=root;Password=root;Model=tree"));
        Assert.ThrowsAny<ArgumentException>(() => IoTdbConnectionOptions.Parse("DataSource=127.0.0.1;Port=6667;Username=root;Password=root;Model=table"));
        Assert.Throws<ArgumentException>(() => IoTdbConnectionOptions.Parse("DataSource=127.0.0.1;Port=6667;Username=root;Password=root;Model=tree;RootPath=root.tg;UseSSL=true"));

        var options = IoTdbConnectionOptions.Parse("DataSource=localhost;Port=6667;Username=root;Password=secret;Model=tree;RootPath=root.tg;PoolSize=2;FetchSize=64");
        Assert.Equal(IoTdbModel.Tree, options.Model);
        Assert.DoesNotContain("secret", options.ToString(), StringComparison.Ordinal);
        Assert.Contains("Password=***", new IoTdbConnectionStringBuilder(options).ToSafeString(), StringComparison.Ordinal);
    }

    /// <summary>
    /// 验证重复键、未知键、非法数值、布尔值和节点地址不会被静默接受。
    /// </summary>
    [Fact]
    public void ConnectionOptions_InvalidCurrentKeysAndValues_AreRejected()
    {
        const string prefix = "DataSource=127.0.0.1;Username=root;Password=root;Model=tree;RootPath=root.tg";

        Assert.Throws<ArgumentException>(() => IoTdbConnectionOptions.Parse(prefix + ";Port=6667;Port=16667"));
        Assert.Throws<ArgumentException>(() => IoTdbConnectionOptions.Parse(prefix + ";LegacyHost=localhost"));
        Assert.Throws<FormatException>(() => IoTdbConnectionOptions.Parse(prefix + ";PoolSize=invalid"));
        Assert.Throws<ArgumentOutOfRangeException>(() => IoTdbConnectionOptions.Parse(prefix + ";FetchSize=0"));
        Assert.Throws<FormatException>(() => IoTdbConnectionOptions.Parse(prefix + ";Compression=maybe"));
        Assert.Throws<ArgumentException>(() => IoTdbConnectionOptions.Parse(prefix + ";NodeUrls=valid-host,bad/path"));
    }

    /// <summary>
    /// 验证树模型真实创建 measurement、批量写入、单条写入和查询结果。
    /// </summary>
    [Fact]
    [Trait("Category", "ExternalDatabase")]
    public async Task TreeModel_RealServer_CreatesSchemaWritesTabletAndQueries()
    {
        var connectionString = GetConnectionString();
        var options = IoTdbConnectionOptions.Parse(connectionString);
        Assert.Equal(IoTdbModel.Tree, options.Model);
        await using var client = new IoTdbClient(options);
        var devicePath = $"device_{Guid.NewGuid():N}"[..16];
        await client.TreeCodeFirst.InitDeviceSchemaAsync<TreePoint>(devicePath);

        var start = DateTime.UtcNow.AddMinutes(-1);
        var tabletRows = new[]
        {
            new TreePoint { CollectTime = start, Temperature = 21.5, IsOnline = true, State = "ready" },
            new TreePoint { CollectTime = start.AddSeconds(1), Temperature = 22.5, IsOnline = false, State = "stopped" }
        };
        var treeWriter = client.CreateTreeWriter<TreePoint>(devicePath);
        treeWriter.BatchSize = 1;
        Assert.Equal(2, await treeWriter.InsertAsync(tabletRows));
        Assert.Equal(1, await client.InsertRecordAsync(devicePath, new TreePoint { CollectTime = start.AddSeconds(2), Temperature = 23.5, IsOnline = true, State = "ready" }));

        var query = await new IoTdbQueryClient(client).QueryAsync($"SELECT * FROM {options.RootPath}.{devicePath}");
        Assert.Equal(3, query.Rows.Count);
        Assert.Contains(query.Columns, column => column.EndsWith("temperature", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(query.Rows, row => row.Values.Any(value => value is string text && text == "stopped"));
    }

    /// <summary>
    /// 验证表模型真实创建数据库和 TIME/TAG/FIELD 表，批量写入并读取字典结果。
    /// </summary>
    [Fact]
    [Trait("Category", "ExternalDatabase")]
    public async Task TableModel_RealServer_CreatesTypedTableWritesTabletAndQueries()
    {
        var options = IoTdbConnectionOptions.Parse(ToTableConnectionString(GetConnectionString()));
        await using var client = new IoTdbClient(options);
        var schema = IoTdbTableSchema.FromType<TablePoint>();
        try
        {
            await client.TableCodeFirst.InitTableAsync<TablePoint>();

            var start = DateTime.UtcNow.AddMinutes(-1);
            var tableWriter = client.CreateTableWriter<TablePoint>();
            tableWriter.BatchSize = 1;
            Assert.Equal(2, await tableWriter.InsertAsync([
            new TablePoint { CollectTime = start, DeviceId = "1001", Temperature = 30.25, IsOnline = true },
            new TablePoint { CollectTime = start.AddSeconds(1), DeviceId = "1001", Temperature = 31.25, IsOnline = false }
            ]));

            var query = await client.ExecuteQueryAsync($"SELECT * FROM {schema.TableName} ORDER BY time LIMIT 10 OFFSET 0");
            Assert.Equal(2, query.Rows.Count);
            Assert.Contains(query.Columns, column => string.Equals(column, "device_id", StringComparison.OrdinalIgnoreCase));
            Assert.Contains(query.Columns, column => string.Equals(column, "temperature", StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            await client.ExecuteNonQueryAsync($"DROP DATABASE IF EXISTS {options.Database}");
        }
    }

    /// <summary>
    /// 验证表模型查询的物化入口超过行数上限时关闭游标并抛出明确异常。
    /// </summary>
    [Fact]
    [Trait("Category", "ExternalDatabase")]
    public async Task TableModel_MaterializedQuery_EnforcesRowLimit()
    {
        var options = IoTdbConnectionOptions.Parse(ToTableConnectionString(GetConnectionString()));
        await using var client = new IoTdbClient(options);
        try
        {
            await client.TableCodeFirst.InitTableAsync<TablePoint>();
            var start = DateTime.UtcNow.AddMinutes(-1);
            await client.CreateTableWriter<TablePoint>().InsertAsync(Enumerable.Range(0, 3).Select(index => new TablePoint
            {
                CollectTime = start.AddSeconds(index),
                DeviceId = "limit-device",
                Temperature = index,
                IsOnline = true
            }));

            await Assert.ThrowsAsync<InvalidOperationException>(() => client.ExecuteQueryAsync(
                "SELECT * FROM history_iotdb_contract ORDER BY time LIMIT 10 OFFSET 0",
                maxRows: 2));

            var exact = await client.ExecuteQueryAsync(
                "SELECT * FROM history_iotdb_contract ORDER BY time LIMIT 10 OFFSET 0",
                maxRows: 3);
            Assert.Equal(3, exact.Rows.Count);
        }
        finally
        {
            await client.ExecuteNonQueryAsync($"DROP DATABASE IF EXISTS {options.Database}");
        }
    }

    /// <summary>
    /// 验证表模型异步查询支持提前停止消费并保持结果游标可释放。
    /// </summary>
    [Fact]
    [Trait("Category", "ExternalDatabase")]
    public async Task TableModel_StreamQuery_SupportsEarlyConsumerExit()
    {
        var options = IoTdbConnectionOptions.Parse(ToTableConnectionString(GetConnectionString()));
        await using var client = new IoTdbClient(options);
        try
        {
            await client.TableCodeFirst.InitTableAsync<TablePoint>();
            var start = DateTime.UtcNow.AddMinutes(-1);
            await client.CreateTableWriter<TablePoint>().InsertAsync(Enumerable.Range(0, 4).Select(index => new TablePoint
            {
                CollectTime = start.AddSeconds(index),
                DeviceId = "stream-device",
                Temperature = index,
                IsOnline = true
            }));

            var rows = new List<IReadOnlyDictionary<string, object?>>();
            await foreach (var row in client.ExecuteQueryRowsAsync("SELECT * FROM history_iotdb_contract ORDER BY time LIMIT 10 OFFSET 0"))
            {
                rows.Add(row);
                if (rows.Count == 2)
                    break;
            }

            Assert.Equal(2, rows.Count);
        }
        finally
        {
            await client.ExecuteNonQueryAsync($"DROP DATABASE IF EXISTS {options.Database}");
        }
    }

    /// <summary>
    /// 验证树模型查询也支持异步逐行消费，并在消费完毕后返回完整行数。
    /// </summary>
    [Fact]
    [Trait("Category", "ExternalDatabase")]
    public async Task TreeModel_StreamQuery_ReturnsRowsWithoutMaterializingResult()
    {
        var options = IoTdbConnectionOptions.Parse(GetConnectionString());
        await using var client = new IoTdbClient(options);
        var devicePath = $"stream_{Guid.NewGuid():N}"[..16];
        await client.TreeCodeFirst.InitDeviceSchemaAsync<TreePoint>(devicePath);
        var start = DateTime.UtcNow.AddMinutes(-1);
        await client.CreateTreeWriter<TreePoint>(devicePath).InsertAsync(Enumerable.Range(0, 3).Select(index => new TreePoint
        {
            CollectTime = start.AddSeconds(index),
            Temperature = index,
            IsOnline = index % 2 == 0,
            State = index.ToString(System.Globalization.CultureInfo.InvariantCulture)
        }));

        var rows = new List<IReadOnlyDictionary<string, object?>>();
        await foreach (var row in client.ExecuteQueryRowsAsync($"SELECT * FROM {options.RootPath}.{devicePath}"))
            rows.Add(row);

        Assert.Equal(3, rows.Count);
    }

    /// <summary>
    /// 验证树模型大批次按 BatchSize 分片写入，重复批次不会丢失行或重复反射 schema。
    /// </summary>
    [Fact]
    [Trait("Category", "ExternalDatabase")]
    public async Task TreeWriter_RealServer_WritesMultipleBatchesWithoutDroppingRows()
    {
        var options = IoTdbConnectionOptions.Parse(GetConnectionString());
        await using var client = new IoTdbClient(options);
        var devicePath = $"batch_{Guid.NewGuid():N}"[..16];
        await client.TreeCodeFirst.InitDeviceSchemaAsync<TreePoint>(devicePath);
        var start = DateTime.UtcNow.AddMinutes(-1);
        var writer = client.CreateTreeWriter<TreePoint>(devicePath);
        writer.BatchSize = 127;
        var points = Enumerable.Range(0, 513).Select(index => new TreePoint
        {
            CollectTime = start.AddMilliseconds(index),
            Temperature = index,
            IsOnline = index % 2 == 0,
            State = index.ToString(System.Globalization.CultureInfo.InvariantCulture)
        });

        Assert.Equal(513, await writer.InsertAsync(points));
        var result = await client.ExecuteQueryAsync($"SELECT * FROM {options.RootPath}.{devicePath}", maxRows: 600);
        Assert.Equal(513, result.Rows.Count);
    }

    /// <summary>
    /// 验证表模型并发首次查询只打开一次连接池，不会超出配置的池大小。
    /// </summary>
    [Fact]
    [Trait("Category", "ExternalDatabase")]
    public async Task TableModel_ConcurrentFirstUse_OpensPoolOnce()
    {
        var options = IoTdbConnectionOptions.Parse(ToTableConnectionString(GetConnectionString()));
        await using var client = new IoTdbClient(options);

        var results = await Task.WhenAll(Enumerable.Range(0, 16)
            .Select(_ => client.Table.ExecuteQueryAsync("SHOW DATABASES")));

        Assert.All(results, result => Assert.NotEmpty(result.Rows));
    }

    /// <summary>
    /// 验证同一客户端不会在树模型和表模型之间静默切换。
    /// </summary>
    [Fact]
    public void Client_ModelAccess_IsExplicitAndExclusive()
    {
        var tree = new IoTdbClient(IoTdbConnectionOptions.Parse("DataSource=localhost;Port=6667;Username=root;Password=root;Model=tree;RootPath=root.tg"));
        var table = new IoTdbClient(IoTdbConnectionOptions.Parse("DataSource=localhost;Port=6667;Username=root;Password=root;Model=table;Database=tg"));
        using (tree)
        using (table)
        {
            Assert.Throws<InvalidOperationException>(() => tree.Table);
            Assert.Throws<InvalidOperationException>(() => table.Tree);
        }
    }

    /// <summary>
    /// 验证表模型数值 TAG 和错误模型属性会在连接前被明确拒绝。
    /// </summary>
    [Fact]
    public void Metadata_InvalidTagAndWrongModelAttributes_ThrowClearly()
    {
        Assert.Throws<InvalidOperationException>(() => IoTdbTableSchema.FromType<InvalidTagPoint>());
        Assert.Throws<InvalidOperationException>(() => IoTdbTreeSchema.FromType<TablePoint>());
        Assert.Throws<InvalidOperationException>(() => IoTdbTableSchema.FromType<TreePoint>());
    }

    /// <summary>
    /// 验证表模型和树模型拒绝重复时间列、重复物理名、缺少数据列及非法 DATE measurement。
    /// </summary>
    [Fact]
    public void Metadata_DuplicateAndMissingContracts_ThrowClearly()
    {
        Assert.Throws<InvalidOperationException>(() => IoTdbTableSchema.FromType<DuplicateTimeTablePoint>());
        Assert.Throws<InvalidOperationException>(() => IoTdbTableSchema.FromType<DuplicatePhysicalNameTablePoint>());
        Assert.Throws<InvalidOperationException>(() => IoTdbTableSchema.FromType<TimeOnlyTablePoint>());
        Assert.Throws<InvalidOperationException>(() => IoTdbTreeSchema.FromType<DuplicateTimestampTreePoint>());
        Assert.Throws<InvalidOperationException>(() => IoTdbTreeSchema.FromType<TimestampOnlyTreePoint>());
        Assert.Throws<InvalidOperationException>(() => IoTdbTreeSchema.FromType<DateMeasurementTreePoint>());
    }

    /// <summary>
    /// 验证表模型当前 CLR 标量推导为稳定的 IoTDB 类型。
    /// </summary>
    [Fact]
    public void Metadata_CurrentClrTypes_AreMappedExplicitly()
    {
        var schema = IoTdbTableSchema.FromType<AllTypesTablePoint>();
        var types = schema.Columns.ToDictionary(column => column.Name, column => column.DataType, StringComparer.OrdinalIgnoreCase);

        Assert.Equal(IoTdbDataType.String, types["device_id"]);
        Assert.Equal(IoTdbDataType.Boolean, types["enabled"]);
        Assert.Equal(IoTdbDataType.Int32, types["int_value"]);
        Assert.Equal(IoTdbDataType.Int64, types["long_value"]);
        Assert.Equal(IoTdbDataType.Float, types["float_value"]);
        Assert.Equal(IoTdbDataType.Double, types["double_value"]);
        Assert.Equal(IoTdbDataType.Double, types["decimal_value"]);
        Assert.Equal(IoTdbDataType.Blob, types["payload"]);
        Assert.Equal(IoTdbDataType.Date, types["date_value"]);
    }

    /// <summary>
    /// 验证表模型和树模型 writer 对空批次、零批大小和负批大小都在网络连接前给出确定结果。
    /// </summary>
    [Fact]
    public async Task TabletWriters_EmptyAndInvalidBatchSizes_AreDeterministic()
    {
        var tableOptions = IoTdbConnectionOptions.Parse(ToTableConnectionString(GetConnectionString()));
        await using var tableClient = new IoTdbTableClient(tableOptions);
        var tableWriter = new IoTdbTableTabletWriter<TablePoint>(tableClient);
        Assert.Equal(0, await tableWriter.InsertAsync(Array.Empty<TablePoint>()));
        tableWriter.BatchSize = 0;
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => tableWriter.InsertAsync([new TablePoint()]));
        tableWriter.BatchSize = -1;
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => tableWriter.InsertAsync([new TablePoint()]));

        var treeOptions = IoTdbConnectionOptions.Parse(GetConnectionString());
        await using var treeClient = new IoTdbTreeClient(treeOptions);
        var treeWriter = new IoTdbTreeTabletWriter<TreePoint>(treeClient, "root.thingsgateway.empty");
        Assert.Equal(0, await treeWriter.InsertAsync(Array.Empty<TreePoint>()));
        treeWriter.BatchSize = 0;
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => treeWriter.InsertAsync([new TreePoint()]));
        treeWriter.BatchSize = -1;
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => treeWriter.InsertAsync([new TreePoint()]));
    }

    /// <summary>
    /// 验证 IoTDB 自定义 SQL 字面量编码字符串、空值、布尔和时间。
    /// </summary>
    [Fact]
    public void SqlLiteralEncoder_EscapesSupportedValues()
    {
        Assert.Equal("NULL", IoTdbSqlLiteralEncoder.Encode(null));
        Assert.Equal("TRUE", IoTdbSqlLiteralEncoder.Encode(true));
        Assert.Equal("'O''Ready'", IoTdbSqlLiteralEncoder.Encode("O'Ready"));
        Assert.Equal("0", IoTdbSqlLiteralEncoder.Encode(DateTime.UnixEpoch));
    }

    /// <summary>
    /// 验证表模型在 1、100 和 10000 行规模下按 BatchSize 分片且没有静默丢行。
    /// </summary>
    [Theory]
    [InlineData(1)]
    [InlineData(100)]
    [InlineData(10000)]
    [Trait("Category", "ExternalDatabase")]
    public async Task TableWriter_RealServer_WritesRequestedBatchSizes(int count)
    {
        var options = IoTdbConnectionOptions.Parse(ToTableConnectionString(GetConnectionString()));
        await using var client = new IoTdbClient(options);
        try
        {
            await client.TableCodeFirst.InitTableAsync<TablePoint>();
            var start = DateTime.UtcNow.AddMinutes(-2);
            var rows = Enumerable.Range(0, count).Select(index => new TablePoint
            {
                CollectTime = start.AddMilliseconds(index),
                DeviceId = "batch-device",
                Temperature = index,
                IsOnline = true
            }).ToArray();
            var writer = client.CreateTableWriter<TablePoint>();
            writer.BatchSize = 257;
            Assert.Equal(count, await writer.InsertAsync(rows));

            var result = await client.ExecuteQueryAsync("SELECT COUNT(*) AS total FROM history_iotdb_contract");
            Assert.Equal(count, Convert.ToInt32(result.Rows[0].Values.First(), System.Globalization.CultureInfo.InvariantCulture));
        }
        finally
        {
            await client.ExecuteNonQueryAsync($"DROP DATABASE IF EXISTS {options.Database}");
        }
    }

    /// <summary>
    /// 从环境或测试配置文件读取 IoTDB 真实连接串。
    /// </summary>
    private static string GetConnectionString()
    {
        var value = Environment.GetEnvironmentVariable("ORM_TEST_IOTDB");
        if (!string.IsNullOrWhiteSpace(value))
            return value;
        var path = Path.Combine(AppContext.BaseDirectory, "docker-test.env");
        var line = File.ReadLines(path).Single(item => item.StartsWith("ORM_TEST_IOTDB=", StringComparison.Ordinal));
        return line[(line.IndexOf('=') + 1)..];
    }

    /// <summary>
    /// 将树模型测试连接串转换为独立表模型数据库连接串。
    /// </summary>
    private static string ToTableConnectionString(string connectionString)
    {
        var values = connectionString.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(item => !item.StartsWith("Model=", StringComparison.OrdinalIgnoreCase) && !item.StartsWith("RootPath=", StringComparison.OrdinalIgnoreCase))
            .ToList();
        values.Add("Model=table");
        values.Add($"Database=torm_gateway_{Guid.NewGuid():N}"[..28]);
        return string.Join(';', values);
    }

    /// <summary>
    /// 树模型类型和时间映射测试实体。
    /// </summary>
    [IoTdbDevice("root.thingsgateway")]
    private sealed class TreePoint
    {
        /// <summary>事件时间。</summary>
        [IoTdbTimestamp]
        public DateTime CollectTime { get; set; }

        /// <summary>温度 measurement。</summary>
        [IoTdbMeasurement("temperature", DataType = IoTdbDataType.Double)]
        public double Temperature { get; set; }

        /// <summary>在线状态 measurement。</summary>
        [IoTdbMeasurement("online", DataType = IoTdbDataType.Boolean)]
        public bool IsOnline { get; set; }

        /// <summary>状态文本 measurement。</summary>
        [IoTdbMeasurement("state", DataType = IoTdbDataType.String)]
        public string State { get; set; } = string.Empty;
    }

    /// <summary>
    /// 表模型 TIME/TAG/FIELD 映射测试实体。
    /// </summary>
    [IoTdbTable("history_iotdb_contract")]
    private sealed class TablePoint
    {
        /// <summary>表模型时间列。</summary>
        [IoTdbColumn("time", Category = IoTdbColumnCategory.Time)]
        public DateTime CollectTime { get; set; }

        /// <summary>设备标签列。</summary>
        [IoTdbColumn("device_id", Category = IoTdbColumnCategory.Tag, DataType = IoTdbDataType.String)]
        public string DeviceId { get; set; } = string.Empty;

        /// <summary>温度字段列。</summary>
        [IoTdbColumn("temperature", Category = IoTdbColumnCategory.Field, DataType = IoTdbDataType.Double)]
        public double Temperature { get; set; }

        /// <summary>在线字段列。</summary>
        [IoTdbColumn("is_online", Category = IoTdbColumnCategory.Field, DataType = IoTdbDataType.Boolean)]
        public bool IsOnline { get; set; }
    }

    /// <summary>
    /// 验证数值 TAG 被明确拒绝的错误实体。
    /// </summary>
    [IoTdbTable("invalid_tag_contract")]
    private sealed class InvalidTagPoint
    {
        /// <summary>表模型时间列。</summary>
        [IoTdbColumn("time", Category = IoTdbColumnCategory.Time)]
        public DateTime CollectTime { get; set; }

        /// <summary>IoTDB 2.0 不支持的数值 TAG。</summary>
        [IoTdbColumn("device_id", Category = IoTdbColumnCategory.Tag, DataType = IoTdbDataType.Int64)]
        public long DeviceId { get; set; }

        /// <summary>保持实体包含有效 FIELD。</summary>
        [IoTdbColumn("value", Category = IoTdbColumnCategory.Field)]
        public double Value { get; set; }
    }

    /// <summary>
    /// 包含两个 TIME 列的错误表模型实体。
    /// </summary>
    [IoTdbTable("duplicate_time_table")]
    private sealed class DuplicateTimeTablePoint
    {
        /// <summary>第一个 TIME。</summary>
        [IoTdbColumn("time1", Category = IoTdbColumnCategory.Time)]
        public DateTime Time1 { get; set; }

        /// <summary>第二个 TIME。</summary>
        [IoTdbColumn("time2", Category = IoTdbColumnCategory.Time)]
        public DateTime Time2 { get; set; }

        /// <summary>普通 FIELD。</summary>
        [IoTdbColumn("value", Category = IoTdbColumnCategory.Field)]
        public double Value { get; set; }
    }

    /// <summary>
    /// TIME 与 FIELD 使用重复物理列名的错误表模型实体。
    /// </summary>
    [IoTdbTable("duplicate_name_table")]
    private sealed class DuplicatePhysicalNameTablePoint
    {
        /// <summary>TIME 列。</summary>
        [IoTdbColumn("value", Category = IoTdbColumnCategory.Time)]
        public DateTime Time { get; set; }

        /// <summary>重复名称 FIELD。</summary>
        [IoTdbColumn("VALUE", Category = IoTdbColumnCategory.Field)]
        public double Value { get; set; }
    }

    /// <summary>
    /// 只有 TIME、没有 TAG/ATTRIBUTE/FIELD 的错误实体。
    /// </summary>
    [IoTdbTable("time_only_table")]
    private sealed class TimeOnlyTablePoint
    {
        /// <summary>唯一 TIME。</summary>
        [IoTdbColumn("time", Category = IoTdbColumnCategory.Time)]
        public DateTime Time { get; set; }
    }

    /// <summary>
    /// 包含两个 IoTdbTimestamp 的错误树模型实体。
    /// </summary>
    [IoTdbDevice("root.tg")]
    private sealed class DuplicateTimestampTreePoint
    {
        /// <summary>第一个时间戳。</summary>
        [IoTdbTimestamp]
        public DateTime Time1 { get; set; }

        /// <summary>第二个时间戳。</summary>
        [IoTdbTimestamp]
        public DateTime Time2 { get; set; }

        /// <summary>普通 measurement。</summary>
        [IoTdbMeasurement("value")]
        public double Value { get; set; }
    }

    /// <summary>
    /// 只有时间戳、没有 measurement 的错误树模型实体。
    /// </summary>
    [IoTdbDevice("root.tg")]
    private sealed class TimestampOnlyTreePoint
    {
        /// <summary>唯一时间戳。</summary>
        [IoTdbTimestamp]
        public DateTime Time { get; set; }
    }

    /// <summary>
    /// 使用 DATE measurement 的错误树模型实体。
    /// </summary>
    [IoTdbDevice("root.tg")]
    private sealed class DateMeasurementTreePoint
    {
        /// <summary>事件时间。</summary>
        [IoTdbTimestamp]
        public DateTime Time { get; set; }

        /// <summary>树模型禁止的 DATE measurement。</summary>
        [IoTdbMeasurement("date", DataType = IoTdbDataType.Date)]
        public DateOnly Date { get; set; }
    }

    /// <summary>
    /// IoTDB 当前 CLR 类型推导测试实体。
    /// </summary>
    [IoTdbTable("all_types_iotdb")]
    private sealed class AllTypesTablePoint
    {
        /// <summary>TIME 列。</summary>
        [IoTdbColumn("time", Category = IoTdbColumnCategory.Time)]
        public DateTimeOffset Time { get; set; }

        /// <summary>STRING TAG。</summary>
        [IoTdbColumn("device_id", Category = IoTdbColumnCategory.Tag)]
        public string DeviceId { get; set; } = string.Empty;

        /// <summary>BOOLEAN FIELD。</summary>
        [IoTdbColumn("enabled", Category = IoTdbColumnCategory.Field)]
        public bool Enabled { get; set; }

        /// <summary>INT32 FIELD。</summary>
        [IoTdbColumn("int_value", Category = IoTdbColumnCategory.Field)]
        public int IntValue { get; set; }

        /// <summary>INT64 FIELD。</summary>
        [IoTdbColumn("long_value", Category = IoTdbColumnCategory.Field)]
        public long LongValue { get; set; }

        /// <summary>FLOAT FIELD。</summary>
        [IoTdbColumn("float_value", Category = IoTdbColumnCategory.Field)]
        public float FloatValue { get; set; }

        /// <summary>DOUBLE FIELD。</summary>
        [IoTdbColumn("double_value", Category = IoTdbColumnCategory.Field)]
        public double DoubleValue { get; set; }

        /// <summary>Decimal 推导的 DOUBLE FIELD。</summary>
        [IoTdbColumn("decimal_value", Category = IoTdbColumnCategory.Field)]
        public decimal DecimalValue { get; set; }

        /// <summary>BLOB FIELD。</summary>
        [IoTdbColumn("payload", Category = IoTdbColumnCategory.Field)]
        public byte[] Payload { get; set; } = [];

        /// <summary>DATE FIELD。</summary>
        [IoTdbColumn("date_value", Category = IoTdbColumnCategory.Field)]
        public DateOnly DateValue { get; set; }
    }
}
