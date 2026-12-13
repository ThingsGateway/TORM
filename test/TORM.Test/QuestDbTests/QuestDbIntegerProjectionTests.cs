using System.Globalization;
using System.Net;
using System.Numerics;
using System.Text.Json;

using TORM.QuestDb;

using Xunit;

using NativeColumn = TORM.QuestDb.QuestDbColumnAttribute;
using NativeTable = TORM.QuestDb.QuestDbTableAttribute;

namespace TGateway.Test.QuestDbTests;

/// <summary>核对正式schema、DDL与强类型/可空CSV路径共同遵守整数值域及NULL协议。</summary>
public sealed class QuestDbIntegerProjectionTests
{
    /// <summary>无符号上界和小整数NULL都必须由实际列类型无损表示。</summary>
    [Theory]
    [InlineData("byte_value", "SHORT")]
    [InlineData("nullable_byte", "INT")]
    [InlineData("ushort_value", "INT")]
    [InlineData("nullable_ushort", "INT")]
    [InlineData("uint_value", "LONG")]
    [InlineData("nullable_uint", "LONG")]
    [InlineData("nullable_sbyte", "INT")]
    [InlineData("nullable_short", "INT")]
    public void SchemaAndImportDefinitionsCoverValueRange(string name, string expected)
    {
        var schema = QuestDbSchema.FromType<QuestDbIntegerProjectionRow>();
        Assert.Equal(expected, schema.Columns.Single(column => column.Name == name).DataType);
        using var import = JsonDocument.Parse(schema.BuildImportSchema());
        Assert.Equal(expected, import.RootElement.EnumerateArray().Single(column => column.GetProperty("name").GetString() == name).GetProperty("type").GetString());
    }

    /// <summary>正式表维护消费者发出的CREATE语句必须使用修正后的投影，不只修改内存元数据。</summary>
    [Fact]
    public async Task TableCreationUsesRepresentableIntegerColumns()
    {
        string? sql = null;
        using var probe = new QuestDbHttpProbe((request, _) =>
        {
            sql = WebUtility.UrlDecode(request.RequestUri!.Query);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("""{"ddl":"OK"}""") });
        });
        await new QuestDbTableClient(probe.Client).EnsureTableAsync<QuestDbIntegerProjectionRow>(cancellationToken: TestContext.Current.CancellationToken);
        foreach (var (name, type) in new[] { ("byte_value", "SHORT"), ("nullable_byte", "INT"), ("ushort_value", "INT"), ("uint_value", "LONG"), ("nullable_sbyte", "INT"), ("nullable_short", "INT") })
            Assert.Contains(string.Concat((char)34, name, (char)34, " ", type), sql!, StringComparison.Ordinal);
        Assert.Equal(1, probe.Requests);
    }

    /// <summary>实际导入schema和CSV须同时容纳无符号最大值、可空小整数与其NULL值。</summary>
    [Fact]
    public async Task CsvMaximumValuesAndNullsFitDeclaredWireTypes()
    {
        using var probe = new QuestDbHttpProbe(async (request, token) =>
        {
            var parts = Assert.IsType<MultipartFormDataContent>(request.Content);
            var schemaText = await parts.Single(part => part.Headers.ContentDisposition!.Name!.Trim((char)34) == "schema").ReadAsStringAsync(token);
            var csv = await parts.Single(part => part.Headers.ContentDisposition!.Name!.Trim((char)34) == "data").ReadAsStringAsync(token);
            ValidateIntegerWire(schemaText, csv);
            return ImportOk(2);
        });
        var directory = Directory.CreateTempSubdirectory("quest-integer-wire-");
        try
        {
            var writer = new QuestDbCsvBulkWriter<QuestDbIntegerProjectionRow>(probe.Client) { TemporaryDirectory = directory.FullName };
            var nulls = new QuestDbIntegerProjectionRow { NullableByte = null, NullableUShort = null, NullableUInt = null, NullableSByte = null, NullableShort = null, NullableULong = null, NullableInt = null, NullableLong = null };
            Assert.Equal(2, (await writer.WriteAsync([new(), nulls], cancellationToken: TestContext.Current.CancellationToken)).Accepted);
            Assert.Equal(1, probe.Requests);
            Assert.Empty(directory.EnumerateFiles());
        }
        finally { directory.Delete(true); }
    }

    /// <summary>不能表示的UInt64上界或INT/LONG的NULL哨兵须在任何网络发送前明确拒绝。</summary>
    [Theory]
    [InlineData(nameof(QuestDbIntegerProjectionRow.ULong), 0)]
    [InlineData(nameof(QuestDbIntegerProjectionRow.NullableULong), 0)]
    [InlineData(nameof(QuestDbIntegerProjectionRow.Int), 1)]
    [InlineData(nameof(QuestDbIntegerProjectionRow.NullableInt), 1)]
    [InlineData(nameof(QuestDbIntegerProjectionRow.Long), 2)]
    [InlineData(nameof(QuestDbIntegerProjectionRow.NullableLong), 2)]
    public async Task UnrepresentableValueFailsBeforeUploadAndWriterRecovers(string property, int kind)
    {
        using var probe = new QuestDbHttpProbe((_, _) => Task.FromResult(ImportOk(1)));
        var directory = Directory.CreateTempSubdirectory("quest-integer-overflow-");
        try
        {
            var writer = new QuestDbCsvBulkWriter<QuestDbIntegerProjectionRow>(probe.Client) { TemporaryDirectory = directory.FullName };
            var invalid = new QuestDbIntegerProjectionRow();
            object value = kind switch { 0 => ulong.MaxValue, 1 => (object)int.MinValue, _ => long.MinValue };
            typeof(QuestDbIntegerProjectionRow).GetProperty(property)!.SetValue(invalid, value);
            await Assert.ThrowsAsync<OverflowException>(() => writer.WriteAsync([invalid], cancellationToken: TestContext.Current.CancellationToken));
            Assert.Equal(0, probe.Requests);
            Assert.Empty(directory.EnumerateFiles());
            Assert.Equal(1, (await writer.WriteAsync([new()], cancellationToken: TestContext.Current.CancellationToken)).Accepted);
            Assert.Equal(1, probe.Requests);
            Assert.Empty(directory.EnumerateFiles());
        }
        finally { directory.Delete(true); }
    }

    /// <summary>UInt64的可表示边界仍由强类型和可空路径共同保留，不一律拒绝该类型。</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RepresentableUInt64ValuesRemainSupported(bool maximum)
    {
        var value = maximum ? (ulong)long.MaxValue : 0UL;
        string? csv = null;
        using var probe = new QuestDbHttpProbe(async (request, token) =>
        {
            csv = await Assert.IsType<MultipartFormDataContent>(request.Content).Single(part => part.Headers.ContentDisposition!.Name!.Trim((char)34) == "data").ReadAsStringAsync(token);
            return ImportOk(1);
        });
        var directory = Directory.CreateTempSubdirectory("quest-integer-valid-");
        try
        {
            var writer = new QuestDbCsvBulkWriter<QuestDbIntegerProjectionRow>(probe.Client) { TemporaryDirectory = directory.FullName };
            Assert.Equal(1, (await writer.WriteAsync([new() { ULong = value, NullableULong = value }], cancellationToken: TestContext.Current.CancellationToken)).Accepted);
            Assert.Contains(value.ToString(CultureInfo.InvariantCulture), csv!, StringComparison.Ordinal);
            Assert.Empty(directory.EnumerateFiles());
        }
        finally { directory.Delete(true); }
    }

    /// <summary>不可空有符号映射维持现有列类型，避免为修复无符号边界而整体扩大存储。</summary>
    [Fact]
    public void SignedColumnTypesRemainStable()
    {
        var columns = QuestDbSchema.FromType<QuestDbIntegerProjectionRow>().Columns.ToDictionary(column => column.Name, column => column.DataType);
        Assert.Equal("BYTE", columns["signed_byte"]);
        Assert.Equal("SHORT", columns["signed_short"]);
        Assert.Equal("INT", columns["signed_int"]);
        Assert.Equal("LONG", columns["signed_long"]);
    }

    /// <summary>不可空的QuestDB BOOLEAN不能静默承接声明可空的CLR模型。</summary>
    [Fact]
    public void NullableBooleanDoesNotSilentlyLoseNullability()
        => Assert.Throws<NotSupportedException>(() => QuestDbSchema.FromType<QuestDbNullableBooleanRow>());

    /// <summary>只在传输边界检查官方整数范围和NULL约束，不将其称为真实QuestDB引擎。</summary>
    private static void ValidateIntegerWire(string schemaText, string csv)
    {
        using var schema = JsonDocument.Parse(schemaText);
        var types = schema.RootElement.EnumerateArray().ToDictionary(column => column.GetProperty("name").GetString()!, column => column.GetProperty("type").GetString()!);
        var lines = csv.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);
        var names = lines[0].Split(',');
        foreach (var line in lines.Skip(1))
        {
            var values = line.Split(',');
            Assert.Equal(names.Length, values.Length);
            for (var index = 0; index < names.Length; index++)
            {
                var type = types[names[index]];
                if (type == "TIMESTAMP") continue;
                if (values[index].Length == 0) { Assert.Contains(type, new[] { "INT", "LONG" }); continue; }
                var value = BigInteger.Parse(values[index], CultureInfo.InvariantCulture);
                var (minimum, maximum) = type switch { "BYTE" => ((BigInteger)sbyte.MinValue, (BigInteger)sbyte.MaxValue), "SHORT" => (short.MinValue, short.MaxValue), "INT" => ((BigInteger)int.MinValue + 1, int.MaxValue), "LONG" => ((BigInteger)long.MinValue + 1, long.MaxValue), _ => throw new InvalidDataException(type) };
                Assert.InRange(value, minimum, maximum);
            }
        }
        Assert.Equal(3, lines.Length);
    }

    /// <summary>提供最小合法导入响应，响应及请求内容仍由正式产品生命周期接管。</summary>
    private static HttpResponseMessage ImportOk(int count) => new(HttpStatusCode.OK) { Content = new StringContent(JsonSerializer.Serialize(new { status = "OK", rowsImported = count, rowsRejected = 0, header = true, columns = Array.Empty<object>() })) };
}

/// <summary>覆盖无符号、可空小整数及64位边界的瞬时强类型模型。</summary>
[NativeTable("integer_projection_contract")]
public sealed class QuestDbIntegerProjectionRow
{
    /// <summary>唯一指定时间戳。</summary>
    [NativeColumn("collect_time", Kind = QuestDbColumnKind.Timestamp)]
    public DateTime Time { get; set; } = new(2026, 12, 13, 1, 2, 3, DateTimeKind.Utc);
    /// <summary>Byte完整上界。</summary>
    [NativeColumn("byte_value")] public byte Byte { get; set; } = byte.MaxValue;
    /// <summary>可空Byte及其NULL。</summary>
    [NativeColumn("nullable_byte")] public byte? NullableByte { get; set; } = byte.MaxValue;
    /// <summary>UInt16完整上界。</summary>
    [NativeColumn("ushort_value")] public ushort UShort { get; set; } = ushort.MaxValue;
    /// <summary>可空UInt16上界。</summary>
    [NativeColumn("nullable_ushort")] public ushort? NullableUShort { get; set; } = ushort.MaxValue;
    /// <summary>UInt32完整上界。</summary>
    [NativeColumn("uint_value")] public uint UInt { get; set; } = uint.MaxValue;
    /// <summary>可空UInt32上界。</summary>
    [NativeColumn("nullable_uint")] public uint? NullableUInt { get; set; } = uint.MaxValue;
    /// <summary>可空Int8下界。</summary>
    [NativeColumn("nullable_sbyte")] public sbyte? NullableSByte { get; set; } = sbyte.MinValue;
    /// <summary>可空Int16下界。</summary>
    [NativeColumn("nullable_short")] public short? NullableShort { get; set; } = short.MinValue;
    /// <summary>UInt64强类型路径。</summary>
    [NativeColumn("ulong_value")] public ulong ULong { get; set; }
    /// <summary>UInt64可空装箱路径。</summary>
    [NativeColumn("nullable_ulong")] public ulong? NullableULong { get; set; } = 0;
    /// <summary>有符号Int8类型控制。</summary>
    [NativeColumn("signed_byte")] public sbyte SByte { get; set; } = sbyte.MinValue;
    /// <summary>有符号Int16类型控制。</summary>
    [NativeColumn("signed_short")] public short Short { get; set; } = short.MinValue;
    /// <summary>INT哨兵强类型检查。</summary>
    [NativeColumn("signed_int")] public int Int { get; set; }
    /// <summary>INT哨兵可空路径检查。</summary>
    [NativeColumn("nullable_int")] public int? NullableInt { get; set; } = 0;
    /// <summary>LONG哨兵强类型检查。</summary>
    [NativeColumn("signed_long")] public long Long { get; set; }
    /// <summary>LONG哨兵可空路径检查。</summary>
    [NativeColumn("nullable_long")] public long? NullableLong { get; set; } = 0;
}

/// <summary>显式暴露BOOLEAN不能保存NULL的模型，而不是静默保存false。</summary>
[NativeTable("nullable_boolean_contract")]
public sealed class QuestDbNullableBooleanRow
{
    /// <summary>唯一指定时间戳。</summary>
    [NativeColumn("collect_time", Kind = QuestDbColumnKind.Timestamp)] public DateTime Time { get; set; }
    /// <summary>不能直接映射至不可空BOOLEAN的属性。</summary>
    public bool? Value { get; set; }
}
