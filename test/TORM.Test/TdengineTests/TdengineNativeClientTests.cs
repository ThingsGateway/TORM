using TORM.TaosData;

using Xunit;

namespace ThingsGatewayRuntime.Test.TdengineTests;

/// <summary>
/// 验证 TDengine 显式协议 facade 和非 ADO row reader。
/// </summary>
public sealed class TdengineNativeClientTests
{
    /// <summary>
    /// 验证协议必填且诊断文本不输出密码。
    /// </summary>
    [Fact]
    public void Options_RequireProtocolAndHideCredentials()
    {
        Assert.Throws<ArgumentException>(() => TdengineConnectionOptions.Parse("Host=localhost;Port=6041"));
        var options = TdengineConnectionOptions.Parse("Host=localhost;Port=6041;Username=root;Password=secret;Protocol=WebSocket");
        Assert.Equal(TdengineProtocol.WebSocket, options.Protocol);
        Assert.DoesNotContain("secret", options.ToString(), StringComparison.Ordinal);
    }

    /// <summary>
    /// 验证协议、端口、用户名和重复连接键在打开 transport 前失败。
    /// </summary>
    [Fact]
    public void Options_InvalidCurrentContract_FailsBeforeOpeningTransport()
    {
        Assert.Throws<ArgumentException>(() => TdengineConnectionOptions.Parse("Host=localhost;Port=6041;Protocol=invalid"));
        Assert.ThrowsAny<ArgumentException>(() => TdengineConnectionOptions.Parse("Host=localhost;Port=70000;Username=root;Protocol=WebSocket"));
        Assert.Throws<ArgumentException>(() => TdengineConnectionOptions.Parse("Host=localhost;Port=6041;Username=;Protocol=WebSocket"));
        Assert.Throws<ArgumentException>(() => TdengineConnectionOptions.Parse("Host=localhost;Host=127.0.0.1;Port=6041;Username=root;Protocol=WebSocket"));
    }

    /// <summary>
    /// 验证真实 WebSocket 执行 DDL、写入并通过原生 row reader 查询。
    /// </summary>
    [Fact]
    [Trait("Category", "ExternalDatabase")]
    public void WebSocket_RealServer_ExecutesAndReadsRows()
    {
        var options = TdengineConnectionOptions.Parse(GetConnectionString());
        using var client = new TdengineClient(options);
        Assert.True(client.CheckHealth());
        Assert.False(client.Capabilities.SupportsTrueAsync);
        Assert.False(client.Capabilities.SupportsRequestCancellation);
        var database = "torm_native_" + Guid.NewGuid().ToString("N")[..8];
        try
        {
            client.Execute($"CREATE DATABASE IF NOT EXISTS {database}");
            client.Execute($"CREATE TABLE IF NOT EXISTS {database}.points (ts TIMESTAMP, value DOUBLE)");
            client.Execute($"INSERT INTO {database}.points VALUES (NOW, 12.5)");
            using var reader = client.Query($"SELECT value FROM {database}.points");
            Assert.False(reader.IsClosed);
            Assert.True(reader.Read());
            Assert.Equal(12.5, Convert.ToDouble(reader.GetValue(0), System.Globalization.CultureInfo.InvariantCulture));
        }
        finally
        {
            client.Execute($"DROP DATABASE IF EXISTS {database}");
        }
    }

    /// <summary>
    /// 验证命名参数只在 SQL 结构位置替换，并正确编码字符串、UTC 时间、布尔和数值。
    /// </summary>
    [Fact]
    public void SqlLiteralRenderer_ReplacesExactTokensOutsideQuotes()
    {
        var time = new DateTime(2026, 8, 30, 1, 2, 3, DateTimeKind.Utc);

        var sql = TdengineSqlLiteralEncoder.Render(
            "SELECT '@name', `@name` FROM points WHERE name=@name AND enabled=@enabled AND ts>=@time AND value>@value",
            [("name", "O'Ready"), ("enabled", true), ("time", time), ("value", 12.5m)]);

        Assert.Contains("SELECT '@name', `@name`", sql, StringComparison.Ordinal);
        Assert.Contains("name='O''Ready'", sql, StringComparison.Ordinal);
        Assert.Contains("enabled=TRUE", sql, StringComparison.Ordinal);
        Assert.Contains("2026-08-30T01:02:03", sql, StringComparison.Ordinal);
        Assert.Contains("value>12.5", sql, StringComparison.Ordinal);
        Assert.Throws<ArgumentException>(() => TdengineSqlLiteralEncoder.Render("SELECT @missing", [("other", 1)]));
    }

    /// <summary>
    /// 验证真实 TDengine 原生 schema 客户端创建 stable、subtable、KEEP 并读取 TAG 数据。
    /// </summary>
    [Fact]
    [Trait("Category", "ExternalDatabase")]
    public void SchemaClient_RealServer_CreatesStableAndSubtable()
    {
        var database = "torm_schema_" + Guid.NewGuid().ToString("N")[..8];
        var baseBuilder = new TDengine.Driver.ConnectionStringBuilder(GetConnectionString()) { Database = string.Empty };
        using var baseClient = new TdengineClient(TdengineConnectionOptions.Parse(baseBuilder.ToString()));
        var databaseSchema = new TdengineSchemaClient(baseClient);
        try
        {
            databaseSchema.EnsureDatabase(database);
            var databaseBuilder = new TDengine.Driver.ConnectionStringBuilder(GetConnectionString()) { Database = database };
            using var client = new TdengineClient(TdengineConnectionOptions.Parse(databaseBuilder.ToString()));
            var schema = new TdengineSchemaClient(client);
            schema.EnsureStable(new TdengineStableDefinition(
                "meters",
                [new TdengineColumnDefinition("ts", "TIMESTAMP"), new TdengineColumnDefinition("value", "DOUBLE")],
                [new TdengineTagDefinition("location", "VARCHAR(32)")]));
            schema.EnsureSubtable("meters_beijing", "meters", ["beijing"]);
            schema.SetKeep("meters", 30);
            client.Execute("INSERT INTO `meters_beijing` VALUES (NOW, 12.5)");

            using var reader = client.Query("SELECT value, location FROM `meters`");
            Assert.True(reader.Read());
            Assert.Equal(12.5, Convert.ToDouble(reader.GetValue("value"), System.Globalization.CultureInfo.InvariantCulture));
            Assert.Equal("beijing", reader.GetValue("location"));
        }
        finally
        {
            baseClient.Execute($"DROP DATABASE IF EXISTS `{database}`");
        }
    }

    /// <summary>
    /// 验证 schema 层在发送 SQL 前拒绝非法标识符、类型、空列、空 TAG 和非法 KEEP。
    /// </summary>
    [Fact]
    [Trait("Category", "ExternalDatabase")]
    public void SchemaClient_InvalidDefinitions_AreRejectedBeforeExecution()
    {
        using var client = new TdengineClient(TdengineConnectionOptions.Parse(GetConnectionString()));
        var schema = new TdengineSchemaClient(client);

        Assert.Throws<ArgumentException>(() => TdengineSchemaClient.QuoteIdentifier("bad-name"));
        Assert.Throws<ArgumentException>(() => schema.EnsureStable(new TdengineStableDefinition("meters", [], [new TdengineTagDefinition("tag", "VARCHAR(10)")])));
        Assert.Throws<ArgumentException>(() => schema.EnsureStable(new TdengineStableDefinition("meters", [new TdengineColumnDefinition("ts", "TIMESTAMP")], [])));
        Assert.Throws<ArgumentException>(() => schema.EnsureStable(new TdengineStableDefinition("meters", [new TdengineColumnDefinition("ts", "DROP TABLE x")], [new TdengineTagDefinition("tag", "VARCHAR(10)")])));
        Assert.Throws<ArgumentException>(() => schema.EnsureSubtable("child", "meters", []));
        Assert.Throws<ArgumentOutOfRangeException>(() => schema.SetKeep("meters", 0));
    }

    /// <summary>
    /// 验证 row reader 按列名忽略大小写读取文本，并在释放后拒绝继续访问底层 result。
    /// </summary>
    [Fact]
    [Trait("Category", "ExternalDatabase")]
    public void RowReader_NameLookupAndDispose_EnforceResultLifetime()
    {
        using var client = new TdengineClient(TdengineConnectionOptions.Parse(GetConnectionString()));
        var reader = client.Query("SELECT 'ready' AS `text_value`");

        Assert.True(reader.Read());
        Assert.Equal("ready", reader.GetValue("TEXT_VALUE"));
        Assert.Throws<IndexOutOfRangeException>(() => reader.GetOrdinal("missing"));
        reader.Dispose();

        Assert.True(reader.IsClosed);
        Assert.Throws<ObjectDisposedException>(() => reader.Read());
        Assert.Throws<ObjectDisposedException>(() => reader.GetValue(0));
    }

    /// <summary>
    /// 验证 TDengine 连接池限制并发租约、归还后可复用，并在释放后拒绝新租约。
    /// </summary>
    [Fact]
    [Trait("Category", "ExternalDatabase")]
    public void ClientPool_RealServer_EnforcesLeaseLifecycle()
    {
        using var pool = new TdengineClientPool(TdengineConnectionOptions.Parse(GetConnectionString()), 1);
        using var first = pool.Rent();
        using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));
        Assert.Throws<OperationCanceledException>(() => pool.Rent(cancellation.Token));

        first.Dispose();
        using var second = pool.Rent();
        Assert.NotNull(second.ExecuteScalar("SELECT 1"));
        second.Dispose();
        pool.Dispose();

        Assert.Throws<ObjectDisposedException>(() => pool.Rent());
    }

    /// <summary>
    /// 验证真实 WebSocket Schemaless 写入返回明确提交状态和请求标识。
    /// </summary>
    [Fact]
    [Trait("Category", "ExternalDatabase")]
    public void Schemaless_RealServer_ReturnsCommittedWriteResult()
    {
        var database = "torm_sml_" + Guid.NewGuid().ToString("N")[..8];
        var baseBuilder = new TDengine.Driver.ConnectionStringBuilder(GetConnectionString()) { Database = string.Empty };
        using var baseClient = new TdengineClient(TdengineConnectionOptions.Parse(baseBuilder.ToString()));
        try
        {
            new TdengineSchemaClient(baseClient).EnsureDatabase(database);
            var databaseBuilder = new TDengine.Driver.ConnectionStringBuilder(GetConnectionString()) { Database = database };
            using var client = new TdengineClient(TdengineConnectionOptions.Parse(databaseBuilder.ToString()));
            var timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

            var result = client.SchemalessInsert(
                [$"native_sml,location=beijing value=1.5f64 {timestamp}"],
                TDengine.Driver.TDengineSchemalessProtocol.TSDB_SML_LINE_PROTOCOL,
                TDengine.Driver.TDengineSchemalessPrecision.TSDB_SML_TIMESTAMP_MILLI_SECONDS,
                requestId: 860001);

            Assert.Equal(TdengineCommitState.Committed, result.CommitState);
            Assert.Equal(1, result.Accepted);
            Assert.Equal(860001, result.RequestId);
            using var reader = client.Query("SELECT value FROM native_sml");
            Assert.True(reader.Read());
            Assert.Equal(1.5, Convert.ToDouble(reader.GetValue(0), System.Globalization.CultureInfo.InvariantCulture));

            var rejected = Assert.Throws<TdengineWriteException>(() => client.SchemalessInsert(
                ["invalid-line"],
                TDengine.Driver.TDengineSchemalessProtocol.TSDB_SML_LINE_PROTOCOL,
                TDengine.Driver.TDengineSchemalessPrecision.TSDB_SML_TIMESTAMP_MILLI_SECONDS,
                requestId: 860002));
            Assert.Equal(TdengineCommitState.Rejected, rejected.CommitState);
            Assert.Equal(860002, rejected.RequestId);
        }
        finally
        {
            baseClient.Execute($"DROP DATABASE IF EXISTS `{database}`");
        }
    }

    /// <summary>
    /// 验证 Schemaless 空批次不会发送请求。
    /// </summary>
    [Fact]
    [Trait("Category", "ExternalDatabase")]
    public void Schemaless_EmptyBatch_IsRejectedLocally()
    {
        using var client = new TdengineClient(TdengineConnectionOptions.Parse(GetConnectionString()));

        Assert.Throws<ArgumentException>(() => client.SchemalessInsert(
            [],
            TDengine.Driver.TDengineSchemalessProtocol.TSDB_SML_LINE_PROTOCOL,
            TDengine.Driver.TDengineSchemalessPrecision.TSDB_SML_TIMESTAMP_MILLI_SECONDS));
    }

    /// <summary>
    /// 从环境或测试配置读取 TDengine WebSocket 连接串。
    /// </summary>
    private static string GetConnectionString()
    {
        var value = Environment.GetEnvironmentVariable("ORM_TEST_TDENGINE");
        if (!string.IsNullOrWhiteSpace(value)) return value;
        var line = File.ReadLines(Path.Combine(AppContext.BaseDirectory, "docker-test.env")).Single(item => item.StartsWith("ORM_TEST_TDENGINE=", StringComparison.Ordinal));
        return line[(line.IndexOf('=') + 1)..];
    }
}
