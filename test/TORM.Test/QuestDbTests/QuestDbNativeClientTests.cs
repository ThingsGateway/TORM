using QuestDbDriver;

using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

using TORM.QuestDb;

using Xunit;

using NativeQuestDbColumn = TORM.QuestDb.QuestDbColumnAttribute;
using NativeQuestDbPartitionBy = TORM.QuestDb.QuestDbPartitionBy;
using NativeQuestDbTable = TORM.QuestDb.QuestDbTableAttribute;

namespace TGateway.Test.QuestDbTests;

/// <summary>
/// 验证 QuestDB 去 ADO 原生 schema、临时 CSV writer 和 REST 查询闭环。
/// </summary>
public sealed class QuestDbNativeClientTests
{
    /// <summary>
    /// 验证独立 schema 不依赖 TORM EntityInfo，并强制唯一 designated timestamp。
    /// </summary>
    [Fact]
    public void Schema_UsesNativeAttributesAndValidatesTimestamp()
    {
        var schema = QuestDbSchema.FromType<NativeQuestRow>();
        Assert.Equal("native_quest_contract", schema.Table.TableName);
        Assert.Equal("collect_time", schema.Timestamp.Name);
        Assert.Contains("SSSUUUz", schema.BuildImportSchema(), StringComparison.Ordinal);
        Assert.Throws<InvalidOperationException>(() => QuestDbSchema.FromType<InvalidNativeQuestRow>());
        Assert.Equal("'O''Ready'", QuestDbSqlLiteralEncoder.Encode("O'Ready"));
    }

    /// <summary>
    /// 验证独立 schema 覆盖当前 CLR 标量、普通时间列、枚举 Symbol，并拒绝重复时间戳和列名。
    /// </summary>
    [Fact]
    public void Schema_CurrentClrTypesAndDuplicateContracts_AreExplicit()
    {
        var schema = QuestDbSchema.FromType<AllTypesQuestRow>();
        var types = schema.Columns.ToDictionary(column => column.Name, column => column.DataType, StringComparer.OrdinalIgnoreCase);

        Assert.Equal("TIMESTAMP", types["collect_time"]);
        Assert.Equal("TIMESTAMP", types["observed_at"]);
        Assert.Equal("BOOLEAN", types["enabled"]);
        Assert.Equal("SHORT", types["byte_value"]);
        Assert.Equal("SHORT", types["short_value"]);
        Assert.Equal("INT", types["int_value"]);
        Assert.Equal("LONG", types["long_value"]);
        Assert.Equal("FLOAT", types["float_value"]);
        Assert.Equal("DOUBLE", types["double_value"]);
        Assert.Equal("DOUBLE", types["decimal_value"]);
        Assert.Equal("BINARY", types["payload"]);
        Assert.Equal("SYMBOL", types["state"]);
        Assert.Throws<InvalidOperationException>(() => QuestDbSchema.FromType<DuplicateTimestampQuestRow>());
        Assert.Throws<InvalidOperationException>(() => QuestDbSchema.FromType<DuplicateColumnQuestRow>());
        Assert.Throws<InvalidOperationException>(() => QuestDbSchema.FromType<InvalidSymbolQuestRow>());
    }

    /// <summary>
    /// 验证忽略属性不参与列名、类型与时间戳校验，也不进入建表列集合和导入定义。
    /// </summary>
    [Fact]
    public void Schema_IgnoredColumn_IsExcludedBeforeValidation()
    {
        var schema = QuestDbSchema.FromType<IgnoredColumnQuestRow>();

        Assert.Equal(["collect_time", "value"], schema.Columns.Select(column => column.Name));
        Assert.Equal("collect_time", schema.Timestamp.Name);
        using var importSchema = JsonDocument.Parse(schema.BuildImportSchema());
        Assert.Equal(["collect_time", "value"], importSchema.RootElement.EnumerateArray().Select(column => column.GetProperty("name").GetString()));
    }

    /// <summary>
    /// 验证 CSV 写入跳过忽略属性的取值，实际上传的表头、列定义和行值保持一致。
    /// </summary>
    [Fact]
    public async Task CsvWriter_IgnoredColumn_IsNotReadOrUploaded()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        const string response = "{\"status\":\"OK\",\"rowsRejected\":0,\"rowsImported\":1,\"header\":true,\"columns\":[]}";
        var captureTask = CaptureImportRequestsAsync(listener, [response]);
        var temporaryDirectory = Directory.CreateTempSubdirectory("torm-quest-ignore-");
        try
        {
            using var client = new QuestDbClient(new ConnectionStringBuilder($"host=127.0.0.1;port={port}"));
            using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            var writer = new QuestDbCsvBulkWriter<IgnoredColumnQuestRow>(client) { TemporaryDirectory = temporaryDirectory.FullName };

            var result = await writer.WriteAsync([new IgnoredColumnQuestRow
            {
                CollectTime = new DateTime(2026, 10, 28, 1, 2, 3, DateTimeKind.Utc),
                Value = 12.5
            }], cancellationToken: cancellation.Token);
            var request = Assert.Single(await captureTask.WaitAsync(cancellation.Token));

            Assert.Equal(1, result.Accepted);
            Assert.Contains($"collect_time,value{Environment.NewLine}2026-10-28T01:02:03.000000Z,12.5{Environment.NewLine}", request, StringComparison.Ordinal);
            Assert.DoesNotContain("description", request, StringComparison.OrdinalIgnoreCase);
            Assert.Empty(temporaryDirectory.EnumerateFiles());
        }
        finally
        {
            temporaryDirectory.Delete(true);
        }
    }

    /// <summary>
    /// 验证真实 QuestDB 使用原生表维护和临时 CSV `/imp` 完成分批写入。
    /// </summary>
    [Fact]
    [Trait("Category", "ExternalDatabase")]
    public async Task CsvWriter_RealServer_CreatesImportsAndQueries()
    {
        using var client = new QuestDbClient(new ConnectionStringBuilder(GetConnectionString()));
        var tableClient = new QuestDbTableClient(client);
        const string tableName = "native_quest_contract";
        try
        {
            await tableClient.DropTableAsync(tableName);
            await tableClient.EnsureTableAsync<NativeQuestRow>();
            Assert.True(await tableClient.TableExistsAsync(tableName));
            var writer = new QuestDbCsvBulkWriter<NativeQuestRow>(client) { BatchSize = 1 };
            var start = DateTime.UtcNow.AddMinutes(-1);
            var result = await writer.WriteAsync([
                new NativeQuestRow { CollectTime = start, ObservedAt = start.AddMilliseconds(10), Device = "device-a", Value = 1.5, Note = "first" },
                new NativeQuestRow { CollectTime = start.AddSeconds(1), ObservedAt = start.AddSeconds(1).AddMilliseconds(10), Device = "device-a", Value = 2.5, Note = "O'Ready" }
            ]);
            Assert.Equal(2, result.Accepted);
            Assert.Equal(QuestDbCommitState.Committed, result.CommitState);

            Assert.Equal(2, await WaitForCountAsync(client, tableName, 2));
        }
        finally
        {
            await tableClient.DropTableAsync(tableName);
        }
    }

    /// <summary>
    /// 验证部分拒绝和全部拒绝都抛出明确提交状态、数量、原始响应，并删除临时 CSV 文件。
    /// </summary>
    [Theory]
    [InlineData(1L, 1L)]
    [InlineData(0L, 1L)]
    public async Task CsvWriter_RejectedRows_ThrowsAndDeletesTemporaryFile(long imported, long rejected)
    {
        var responseBody = $"{{\"status\":\"OK\",\"location\":\"native_quest_contract\",\"rowsRejected\":{rejected},\"rowsImported\":{imported},\"header\":true,\"columns\":[]}}";
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var server = RespondToImportAsync(listener, responseBody);
        var temporaryDirectory = Directory.CreateTempSubdirectory("torm-quest-reject-");
        try
        {
            using var client = new QuestDbClient(new ConnectionStringBuilder($"host=127.0.0.1;port={port}"));
            var writer = new QuestDbCsvBulkWriter<NativeQuestRow>(client) { TemporaryDirectory = temporaryDirectory.FullName };

            var rows = Enumerable.Repeat(CreateNativeRow(), checked((int)(imported + rejected)));
            var exception = await Assert.ThrowsAsync<QuestDbWriteException>(() => writer.WriteAsync(rows));
            await server;

            Assert.Equal(QuestDbCommitState.Rejected, exception.CommitState);
            Assert.Contains($"rejected {rejected}", exception.Message, StringComparison.OrdinalIgnoreCase);
            Assert.Contains(responseBody, exception.Message, StringComparison.Ordinal);
            Assert.Empty(temporaryDirectory.EnumerateFiles());
        }
        finally
        {
            temporaryDirectory.Delete(true);
        }
    }

    /// <summary>
    /// 验证服务端导入数超过实际提交行数时报告未知提交，不能当作本地计数溢出。
    /// </summary>
    [Fact]
    public async Task CsvWriter_ImpossibleAcceptedRows_ReportsUnknownAndDeletesTemporaryFile()
    {
        const string responseBody = "{\"status\":\"OK\",\"location\":\"native_quest_contract\",\"rowsRejected\":0,\"rowsImported\":2147483648,\"header\":true,\"columns\":[]}";
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var server = RespondToImportAsync(listener, responseBody);
        var temporaryDirectory = Directory.CreateTempSubdirectory("torm-quest-overflow-");
        try
        {
            using var client = new QuestDbClient(new ConnectionStringBuilder($"host=127.0.0.1;port={port}"));
            var writer = new QuestDbCsvBulkWriter<NativeQuestRow>(client) { TemporaryDirectory = temporaryDirectory.FullName };

            var exception = await Assert.ThrowsAsync<QuestDbWriteException>(() => writer.WriteAsync([CreateNativeRow()]));
            Assert.Equal(QuestDbCommitState.Unknown, exception.CommitState);
            await server;

            Assert.Empty(temporaryDirectory.EnumerateFiles());
        }
        finally
        {
            temporaryDirectory.Delete(true);
        }
    }

    /// <summary>
    /// 验证预取消批次不创建临时 CSV 文件且原样传播取消异常。
    /// </summary>
    [Fact]
    public async Task CsvWriter_PreCanceled_DoesNotCreateTemporaryFile()
    {
        using var client = new QuestDbClient(new ConnectionStringBuilder("host=127.0.0.1;port=1"));
        var temporaryDirectory = Directory.CreateTempSubdirectory("torm-quest-cancel-");
        try
        {
            var writer = new QuestDbCsvBulkWriter<NativeQuestRow>(client) { TemporaryDirectory = temporaryDirectory.FullName };
            using var cancellation = new CancellationTokenSource();
            await cancellation.CancelAsync();

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => writer.WriteAsync([CreateNativeRow()], cancellationToken: cancellation.Token));

            Assert.Empty(temporaryDirectory.EnumerateFiles());
        }
        finally
        {
            temporaryDirectory.Delete(true);
        }
    }

    /// <summary>
    /// 验证空输入不发送导入请求，并且批量大小边界在进入网络前校验。
    /// </summary>
    [Fact]
    public async Task CsvWriter_EmptyInputAndInvalidBatchSize_AreHandledLocally()
    {
        using var client = new QuestDbClient(new ConnectionStringBuilder("host=127.0.0.1;port=1"));
        var writer = new QuestDbCsvBulkWriter<NativeQuestRow>(client);

        var result = await writer.WriteAsync(Array.Empty<NativeQuestRow>());
        Assert.Equal(0, result.Submitted);
        Assert.Equal(0, result.Accepted);

        writer.BatchSize = 0;
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => writer.WriteAsync([CreateNativeRow()]));
        writer.BatchSize = -1;
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => writer.WriteAsync([CreateNativeRow()]));
    }

    /// <summary>
    /// 验证 CSV writer 按批次发送多行，正确转义逗号、双引号、换行、空值和长文本字段。
    /// </summary>
    [Fact]
    public async Task CsvWriter_MultipleBatches_StreamsEscapedFieldsAndPreservesCounts()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var responses = new[]
        {
            "{\"status\":\"OK\",\"location\":\"native_quest_contract\",\"rowsRejected\":0,\"rowsImported\":2,\"header\":true,\"columns\":[]}",
            "{\"status\":\"OK\",\"location\":\"native_quest_contract\",\"rowsRejected\":0,\"rowsImported\":1,\"header\":true,\"columns\":[]}"
        };
        var captureTask = CaptureImportRequestsAsync(listener, responses);
        var temporaryDirectory = Directory.CreateTempSubdirectory("torm-quest-batches-");
        try
        {
            using var client = new QuestDbClient(new ConnectionStringBuilder($"host=127.0.0.1;port={port}"));
            var writer = new QuestDbCsvBulkWriter<NativeQuestRow>(client)
            {
                BatchSize = 2,
                TemporaryDirectory = temporaryDirectory.FullName
            };
            var rows = new[]
            {
                new NativeQuestRow { CollectTime = DateTime.UtcNow, ObservedAt = DateTime.UtcNow, Device = "device-1", Value = 1.5, Note = "plain" },
                new NativeQuestRow { CollectTime = DateTime.UtcNow, ObservedAt = DateTime.UtcNow, Device = "device-2", Value = 2.5, Note = "comma,quote\"and\nline" },
                new NativeQuestRow { CollectTime = DateTime.UtcNow, ObservedAt = DateTime.UtcNow, Device = "device-3", Value = 3.5, Note = null }
            };

            var result = await writer.WriteAsync(rows);
            var requests = await captureTask;

            Assert.Equal(3, result.Submitted);
            Assert.Equal(3, result.Accepted);
            Assert.Equal(2, requests.Count);
            Assert.Contains("device-1", requests[0], StringComparison.Ordinal);
            Assert.Contains("device-2", requests[0], StringComparison.Ordinal);
            Assert.Contains("\"comma,quote\"\"and", requests[0], StringComparison.Ordinal);
            Assert.Contains("device-3", requests[1], StringComparison.Ordinal);
            Assert.Empty(temporaryDirectory.EnumerateFiles());
        }
        finally
        {
            temporaryDirectory.Delete(true);
        }
    }

    /// <summary>
    /// 验证超过典型 LOH 阈值的单字段仍按流式 CSV 发送，不截断行且完成后清理文件。
    /// </summary>
    [Fact]
    public async Task CsvWriter_LargeField_StreamsCompleteRowWithoutTemporaryLeak()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        const string response = "{\"status\":\"OK\",\"location\":\"native_quest_contract\",\"rowsRejected\":0,\"rowsImported\":1,\"header\":true,\"columns\":[]}";
        var captureTask = CaptureImportRequestsAsync(listener, [response]);
        var temporaryDirectory = Directory.CreateTempSubdirectory("torm-quest-large-");
        try
        {
            using var client = new QuestDbClient(new ConnectionStringBuilder($"host=127.0.0.1;port={port}"));
            var writer = new QuestDbCsvBulkWriter<NativeQuestRow>(client)
            {
                BatchSize = 1,
                TemporaryDirectory = temporaryDirectory.FullName
            };
            var largeNote = new string('x', 450_000);
            var row = CreateNativeRow();
            row.Note = largeNote;

            var result = await writer.WriteAsync([row]);
            var requests = await captureTask;

            Assert.Equal(1, result.Submitted);
            Assert.Equal(1, result.Accepted);
            Assert.Single(requests);
            Assert.Contains(largeNote, requests[0], StringComparison.Ordinal);
            Assert.Empty(temporaryDirectory.EnumerateFiles());
        }
        finally
        {
            temporaryDirectory.Delete(true);
        }
    }

    /// <summary>
    /// 验证上传请求发送后连接中断会报告 Unknown，并删除已经生成的临时 CSV 文件。
    /// </summary>
    [Fact]
    public async Task CsvWriter_ServerDisconnect_ReportsUnknownAndDeletesTemporaryFile()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var server = DisconnectAfterRequestAsync(listener);
        var temporaryDirectory = Directory.CreateTempSubdirectory("torm-quest-unknown-");
        try
        {
            using var client = new QuestDbClient(new ConnectionStringBuilder($"host=127.0.0.1;port={port}"));
            var writer = new QuestDbCsvBulkWriter<NativeQuestRow>(client) { TemporaryDirectory = temporaryDirectory.FullName };

            var exception = await Assert.ThrowsAsync<QuestDbWriteException>(() => writer.WriteAsync([CreateNativeRow()]));
            await server;

            Assert.Equal(QuestDbCommitState.Unknown, exception.CommitState);
            Assert.Empty(temporaryDirectory.EnumerateFiles());
        }
        finally
        {
            temporaryDirectory.Delete(true);
        }
    }

    /// <summary>
    /// 验证不存在的临时目录和非法表名在网络请求前失败。
    /// </summary>
    [Fact]
    public async Task NativeClients_InvalidLocalPathsAndIdentifiers_FailBeforeNetwork()
    {
        using var client = new QuestDbClient(new ConnectionStringBuilder("host=127.0.0.1;port=1"));
        var writer = new QuestDbCsvBulkWriter<NativeQuestRow>(client)
        {
            TemporaryDirectory = Path.Combine(Path.GetTempPath(), "missing-" + Guid.NewGuid().ToString("N"))
        };
        var tableClient = new QuestDbTableClient(client);

        await Assert.ThrowsAsync<DirectoryNotFoundException>(() => writer.WriteAsync([CreateNativeRow()]));
        await Assert.ThrowsAsync<ArgumentException>(() => tableClient.TableExistsAsync("bad-name"));
        await Assert.ThrowsAsync<ArgumentException>(() => tableClient.DropTableAsync(""));
    }

    /// <summary>
    /// 从环境或测试配置读取 QuestDB REST 连接串。
    /// </summary>
    private static string GetConnectionString()
    {
        var value = Environment.GetEnvironmentVariable("ORM_TEST_QUESTDB");
        if (!string.IsNullOrWhiteSpace(value)) return value;
        var line = File.ReadLines(Path.Combine(AppContext.BaseDirectory, "docker-test.env")).Single(item => item.StartsWith("ORM_TEST_QUESTDB=", StringComparison.Ordinal));
        return line[(line.IndexOf('=') + 1)..];
    }

    /// <summary>
    /// 读取 QuestDB JSON 数值单元格。
    /// </summary>
    private static long ReadInt64(object value) => value is JsonElement element ? element.GetInt64() : Convert.ToInt64(value, System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>
    /// 创建包含 UTC timestamp、Symbol 和转义文本的原生测试行。
    /// </summary>
    private static NativeQuestRow CreateNativeRow() => new()
    {
        CollectTime = DateTime.UtcNow,
        ObservedAt = DateTime.UtcNow.AddMilliseconds(10),
        Device = "device-a",
        Value = 1.5,
        Note = "O'Ready"
    };

    /// <summary>
    /// 接收一次 `/imp` 请求并返回指定 QuestDB JSON，供拒绝和溢出路径实测 HTTP 生命周期。
    /// </summary>
    private static async Task RespondToImportAsync(TcpListener listener, string responseBody)
    {
        using var tcpClient = await listener.AcceptTcpClientAsync();
        await using var stream = tcpClient.GetStream();
        await ReadRequestAsync(stream);
        var responseBytes = Encoding.UTF8.GetBytes(responseBody);
        var headers = Encoding.ASCII.GetBytes($"HTTP/1.1 200 OK\r\nContent-Type: application/json\r\nContent-Length: {responseBytes.Length}\r\nConnection: close\r\n\r\n");
        await stream.WriteAsync(headers);
        await stream.WriteAsync(responseBytes);
        await stream.FlushAsync();
    }

    /// <summary>
    /// 接收固定数量的导入请求并按批次返回响应，同时保留原始 HTTP 内容供 CSV 断言使用。
    /// </summary>
    private static async Task<List<string>> CaptureImportRequestsAsync(TcpListener listener, IReadOnlyList<string> responses)
    {
        var requests = new List<string>(responses.Count);
        for (var index = 0; index < responses.Count; index++)
        {
            using var tcpClient = await listener.AcceptTcpClientAsync();
            await using var stream = tcpClient.GetStream();
            requests.Add(await ReadRequestTextAsync(stream));
            var responseBytes = Encoding.UTF8.GetBytes(responses[index]);
            var headers = Encoding.ASCII.GetBytes($"HTTP/1.1 200 OK\r\nContent-Type: application/json\r\nContent-Length: {responseBytes.Length}\r\nConnection: close\r\n\r\n");
            await stream.WriteAsync(headers);
            await stream.WriteAsync(responseBytes);
            await stream.FlushAsync();
        }
        return requests;
    }

    /// <summary>
    /// 完整读取一次导入请求后关闭连接，不返回 HTTP 响应。
    /// </summary>
    private static async Task DisconnectAfterRequestAsync(TcpListener listener)
    {
        using var tcpClient = await listener.AcceptTcpClientAsync();
        await using var stream = tcpClient.GetStream();
        await ReadRequestAsync(stream);
    }

    /// <summary>
    /// 按 Content-Length 完整消费 HTTP 请求，确保客户端开始读取测试响应。
    /// </summary>
    private static async Task ReadRequestAsync(NetworkStream stream)
    {
        _ = await ReadRequestTextAsync(stream);
    }

    /// <summary>
    /// 按 Content-Length 完整读取一次 HTTP 请求并返回 UTF-8 文本。
    /// </summary>
    private static async Task<string> ReadRequestTextAsync(NetworkStream stream)
    {
        using var buffer = new MemoryStream();
        var bytes = new byte[4096];
        var expectedLength = int.MaxValue;
        while (buffer.Length < expectedLength)
        {
            var read = await stream.ReadAsync(bytes);
            if (read == 0) return Encoding.UTF8.GetString(buffer.GetBuffer(), 0, (int)buffer.Length);
            buffer.Write(bytes, 0, read);
            var text = Encoding.UTF8.GetString(buffer.GetBuffer(), 0, (int)buffer.Length);
            var headerEnd = text.IndexOf("\r\n\r\n", StringComparison.Ordinal);
            if (headerEnd < 0) continue;
            var contentLengthLine = text[..headerEnd].Split("\r\n").First(line => line.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase));
            var contentLength = int.Parse(contentLengthLine.Split(':', 2)[1].Trim(), System.Globalization.CultureInfo.InvariantCulture);
            expectedLength = headerEnd + 4 + contentLength;
        }
        return Encoding.UTF8.GetString(buffer.GetBuffer(), 0, (int)buffer.Length);
    }

    /// <summary>
    /// 等待 QuestDB `/imp` 导入批次进入 SQL 查询可见状态。
    /// </summary>
    private static async Task<long> WaitForCountAsync(QuestDbClient client, string tableName, long expected)
    {
        long count = 0;
        for (var attempt = 0; attempt < 20; attempt++)
        {
            var query = await client.QueryAsync($"SELECT count() FROM \"{tableName}\"");
            count = ReadInt64(query.Dataset![0][0]!);
            if (count == expected) return count;
            await Task.Delay(100);
        }
        return count;
    }

    /// <summary>
    /// QuestDB 原生 schema 和 CSV 写入测试实体。
    /// </summary>
    [NativeQuestDbTable("native_quest_contract", PartitionBy = NativeQuestDbPartitionBy.Day)]
    private sealed class NativeQuestRow
    {
        /// <summary>designated timestamp。</summary>
        [NativeQuestDbColumn("collect_time", Kind = QuestDbColumnKind.Timestamp)]
        public DateTime CollectTime { get; set; }

        /// <summary>非 designated timestamp 字段，用于验证普通时间列也使用微秒格式。</summary>
        [NativeQuestDbColumn("observed_at")]
        public DateTime ObservedAt { get; set; }

        /// <summary>设备 Symbol。</summary>
        [NativeQuestDbColumn("device", Kind = QuestDbColumnKind.Symbol)]
        public string Device { get; set; } = string.Empty;

        /// <summary>数值字段。</summary>
        [NativeQuestDbColumn("value")]
        public double Value { get; set; }

        /// <summary>字符串字段。</summary>
        [NativeQuestDbColumn("note")]
        public string? Note { get; set; }
    }

    /// <summary>
    /// 缺失 designated timestamp 的错误实体。
    /// </summary>
    [NativeQuestDbTable("invalid_native_quest")]
    private sealed class InvalidNativeQuestRow
    {
        /// <summary>普通字段。</summary>
        [NativeQuestDbColumn("value")]
        public double Value { get; set; }
    }

    /// <summary>
    /// QuestDB 当前 CLR 类型映射测试实体。
    /// </summary>
    [NativeQuestDbTable("all_types_quest")]
    private sealed class AllTypesQuestRow
    {
        /// <summary>designated timestamp。</summary>
        [NativeQuestDbColumn("collect_time", Kind = QuestDbColumnKind.Timestamp)]
        public DateTimeOffset CollectTime { get; set; }

        /// <summary>普通时间字段。</summary>
        [NativeQuestDbColumn("observed_at")]
        public DateTime ObservedAt { get; set; }

        /// <summary>布尔字段。</summary>
        [NativeQuestDbColumn("enabled")]
        public bool Enabled { get; set; }

        /// <summary>Byte完整无符号值域使用SHORT列。</summary>
        [NativeQuestDbColumn("byte_value")]
        public byte ByteValue { get; set; }

        /// <summary>SHORT 字段。</summary>
        [NativeQuestDbColumn("short_value")]
        public short ShortValue { get; set; }

        /// <summary>INT 字段。</summary>
        [NativeQuestDbColumn("int_value")]
        public int IntValue { get; set; }

        /// <summary>LONG 字段。</summary>
        [NativeQuestDbColumn("long_value")]
        public long LongValue { get; set; }

        /// <summary>FLOAT 字段。</summary>
        [NativeQuestDbColumn("float_value")]
        public float FloatValue { get; set; }

        /// <summary>DOUBLE 字段。</summary>
        [NativeQuestDbColumn("double_value")]
        public double DoubleValue { get; set; }

        /// <summary>Decimal 映射的 DOUBLE 字段。</summary>
        [NativeQuestDbColumn("decimal_value")]
        public decimal DecimalValue { get; set; }

        /// <summary>BINARY 字段。</summary>
        [NativeQuestDbColumn("payload")]
        public byte[] Payload { get; set; } = [];

        /// <summary>枚举 Symbol 字段。</summary>
        [NativeQuestDbColumn("state", Kind = QuestDbColumnKind.Symbol)]
        public QuestState State { get; set; }
    }

    /// <summary>
    /// 重复 designated timestamp 的错误实体。
    /// </summary>
    [NativeQuestDbTable("duplicate_timestamp_quest")]
    private sealed class DuplicateTimestampQuestRow
    {
        /// <summary>第一个时间戳。</summary>
        [NativeQuestDbColumn("time1", Kind = QuestDbColumnKind.Timestamp)]
        public DateTime Time1 { get; set; }

        /// <summary>第二个时间戳。</summary>
        [NativeQuestDbColumn("time2", Kind = QuestDbColumnKind.Timestamp)]
        public DateTime Time2 { get; set; }

        /// <summary>普通字段。</summary>
        public int Value { get; set; }
    }

    /// <summary>
    /// 重复物理列名的错误实体。
    /// </summary>
    [NativeQuestDbTable("duplicate_column_quest")]
    private sealed class DuplicateColumnQuestRow
    {
        /// <summary>designated timestamp。</summary>
        [NativeQuestDbColumn("time", Kind = QuestDbColumnKind.Timestamp)]
        public DateTime Time { get; set; }

        /// <summary>重复列一。</summary>
        [NativeQuestDbColumn("value")]
        public int Value1 { get; set; }

        /// <summary>重复列二。</summary>
        [NativeQuestDbColumn("VALUE")]
        public int Value2 { get; set; }
    }

    /// <summary>
    /// 非字符串或枚举 Symbol 的错误实体。
    /// </summary>
    [NativeQuestDbTable("invalid_symbol_quest")]
    private sealed class InvalidSymbolQuestRow
    {
        /// <summary>designated timestamp。</summary>
        [NativeQuestDbColumn("time", Kind = QuestDbColumnKind.Timestamp)]
        public DateTime Time { get; set; }

        /// <summary>非法数值 Symbol。</summary>
        [NativeQuestDbColumn("symbol", Kind = QuestDbColumnKind.Symbol)]
        public int Symbol { get; set; }
    }

    /// <summary>
    /// QuestDB 枚举 Symbol 测试值。
    /// </summary>
    [JsonConverter(typeof(JsonStringEnumConverter<QuestState>))]
    private enum QuestState
    {
        /// <summary>运行。</summary>
        Running,
        /// <summary>停止。</summary>
        Stopped
    }
}
