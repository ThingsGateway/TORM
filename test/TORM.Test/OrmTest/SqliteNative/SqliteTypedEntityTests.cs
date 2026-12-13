using Microsoft.Data.Sqlite;

using System.Data;
using System.Globalization;

using TUtility.Json.Extension;

using Xunit;

namespace TGateway.Test.OrmTest.SqliteNative;

/// <summary>强类型实体必须经过真实列元数据和 ORM 转换，与驱动对照后再通过实体查询读回。</summary>
public sealed class SqliteTypedEntityTests
{
    /// <summary>预热后每个新绑定器读取三列的分配应低于 4 KiB，日期委托须跟随自己的配置变化。</summary>
    [Fact]
    public void NewBindingsReuseCompiledColumnsAndKeepTheirOwnDateSettings()
    {
        using var table = new DataTable();
        table.Columns.Add(nameof(SqliteTypedProbeRow.Id), typeof(long));
        table.Columns.Add(nameof(SqliteTypedProbeRow.State), typeof(string));
        table.Columns.Add(nameof(SqliteTypedProbeRow.Timestamp), typeof(DateTime)).DateTimeMode = DataSetDateTime.Unspecified;
        var time = new DateTime(2026, 11, 23, 6, 30, 0).AddTicks(1234567);
        table.Rows.Add(42L, nameof(SqliteTypedProbeState.Alarm), time);
        using var reader = table.CreateDataReader();
        Assert.True(reader.Read());
        var columns = EntityInfo.GetEntityInfo<SqliteTypedProbeRow>().ColumnNameKeys;
        var id = columns[nameof(SqliteTypedProbeRow.Id)];
        var state = columns[nameof(SqliteTypedProbeRow.State)];
        var timestamp = columns[nameof(SqliteTypedProbeRow.Timestamp)];
        var original = new SqliteDbBind { UnspecifiedDateTimeKind = DateTimeKind.Utc };
        var readTime = original.CreateColumnReader(timestamp, reader, 2)!;
        var row = new SqliteTypedProbeRow();
        original.CreateColumnReader(id, reader, 0)!(reader, row, 0);
        original.CreateColumnReader(state, reader, 1)!(reader, row, 1);
        readTime(reader, row, 2);
        Assert.Equal(DateTimeKind.Utc, row.Timestamp.Kind);

        const int count = 32;
        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < count; i++)
        {
            var bind = new SqliteDbBind { UnspecifiedDateTimeKind = DateTimeKind.Local };
            bind.CreateColumnReader(id, reader, 0)!(reader, row, 0);
            bind.CreateColumnReader(state, reader, 1)!(reader, row, 1);
            bind.CreateColumnReader(timestamp, reader, 2)!(reader, row, 2);
        }
        var bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Equal(42, row.Id);
        Assert.Equal(SqliteTypedProbeState.Alarm, row.State);
        Assert.Equal(time.Ticks, row.Timestamp.Ticks);
        Assert.Equal(DateTimeKind.Local, row.Timestamp.Kind);
        original.UnspecifiedDateTimeKind = null;
        readTime(reader, row, 2);
        Assert.Equal(DateTimeKind.Unspecified, row.Timestamp.Kind);
        Assert.True(bytes < count * 4096, $"每个绑定器分配 {bytes / count} 字节");
    }

    /// <summary>同一列计划先接收通用读取器，再接收真实 SQLite 当前行时，不能缓存错误的存储类型或原生句柄。</summary>
    [Fact]
    public async Task CachedColumnPlansSupportGenericAndNativeReaders()
    {
        var provider = new SqliteProvider();
        using var table = new DataTable();
        table.Columns.Add("Id", typeof(int));
        table.Columns.Add("Int64", typeof(long));
        table.Columns.Add("Double", typeof(double));
        table.Columns.Add("Boolean", typeof(long));
        table.Columns.Add("Text", typeof(string));
        table.Columns.Add("OptionalInteger", typeof(long));
        table.Columns.Add("Timestamp", typeof(string));
        table.Columns.Add("State", typeof(long));
        table.Columns.Add("OptionalState", typeof(long));
        table.Rows.Add(1, -13L, 2.25, -1L, "中文", 42L, "2026-11-22 12:34:56.1234567", 1L, 2L);
        table.Rows.Add(2, DBNull.Value, DBNull.Value, DBNull.Value, DBNull.Value, DBNull.Value, DBNull.Value, DBNull.Value, DBNull.Value);
        var expected = new List<SqliteTypedProbeRow>();
        var columns = table.Columns.Cast<DataColumn>().Select(column => column.ColumnName).ToArray();
        using (var reader = table.CreateDataReader())
        {
            var metadata = EntityInfo.GetEntityInfo<SqliteTypedProbeRow>().ColumnNameKeys;
            var plans = columns.Select((name, ordinal) => provider.DbBind.CreateColumnReader(metadata[name], reader, ordinal)!).ToArray();
            while (reader.Read())
            {
                var row = new SqliteTypedProbeRow();
                for (var ordinal = 0; ordinal < plans.Length; ordinal++) plans[ordinal](reader, row, ordinal);
                expected.Add(row);
            }
        }
        Assert.Equal(-13L, expected[0].Int64);
        Assert.Equal(2.25, expected[0].Double);
        Assert.True(expected[0].Boolean);
        Assert.Equal(42, expected[0].OptionalInteger);
        Assert.Equal((SqliteTypedProbeState)2, expected[0].OptionalState);
        Assert.Null(expected[1].OptionalInteger);
        Assert.Equal(default, expected[1].Timestamp);
        await using var ado = new SqliteComparisonAdo(provider, false);
        await ado.ExecuteNonQueryAsync("CREATE TABLE mixed_reader_plans (Id, Int64, Double, Boolean, Text, OptionalInteger, Timestamp, State, OptionalState)");
        await ado.ExecuteNonQueryAsync("""
            INSERT INTO mixed_reader_plans VALUES
            (1, -13, 2.25, -1, '中文', 42, '2026-11-22 12:34:56.1234567', 1, 2),
            (2, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL)
            """);
        var query = provider.CreateQueryable<SqliteTypedProbeRow>(ado).As("mixed_reader_plans").Select(columns).OrderBy(row => row.Id);
        Assert.Equal(expected.ToSystemTextJsonString(), (await query.ToListAsync()).ToSystemTextJsonString());
        var streamed = new List<SqliteTypedProbeRow>();
        await foreach (var row in query.ToAsyncEnumerable()) streamed.Add(row);
        Assert.Equal(expected.ToSystemTextJsonString(), streamed.ToSystemTextJsonString());
    }

    /// <summary>日期栈缓冲与通用转换在不同文化、UTC 后缀、长文本及内嵌空字符下保持相同的值和 Kind。</summary>
    [Theory]
    [InlineData("en-US")]
    [InlineData("zh-CN")]
    [InlineData("ar-SA")]
    public async Task DateTextsPreserveCulturePrecisionAndFallbacks(string culture)
    {
        var previousCulture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);
            var provider = new SqliteProvider();
            await using var ado = new SqliteComparisonAdo(provider, false);
            await ado.ExecuteNonQueryAsync("CREATE TABLE date_reader_values (Id INTEGER PRIMARY KEY, Timestamp)");
            var values = new string?[]
            {
                "2026-11-22 12:34:56.1234567", "2026-11-22T12:34:56Z", "2026-11-22 12:34:56 utc",
                "2026-11-22T12:34:56+05:30", " 2026-11-22 12:34:56 ", "20261122123456", "20261122",
                "2026-1-2", "2026/1/2", "invalid UTC", "Z", "", null,
                "2026-11-22\0invalid", new string(' ', 140) + "2026-11-22 12:34:56Z", "中文"
            };
            for (var index = 0; index < values.Length; index++)
                await ado.ExecuteNonQueryAsync("INSERT INTO date_reader_values VALUES (@id,@value)",
                    [new SqliteParameter("@id", index + 1), new SqliteParameter("@value", (object?)values[index] ?? DBNull.Value)]);
            var query = provider.CreateQueryable<SqliteTypedProbeRow>(ado).As("date_reader_values").Select("Id", "Timestamp").OrderBy(row => row.Id);
            var lists = new List<List<SqliteTypedProbeRow>> { await query.ToListAsync(), new() };
            await foreach (var row in query.ToAsyncEnumerable()) lists[1].Add(row);
            foreach (var rows in lists)
            {
                Assert.Equal(values.Length, rows.Count);
                for (var index = 0; index < values.Length; index++)
                {
                    var expected = values[index].ToDateTime();
                    Assert.Equal(expected.Ticks, rows[index].Timestamp.Ticks);
                    Assert.Equal(expected.Kind, rows[index].Timestamp.Kind);
                }
            }
        }
        finally { CultureInfo.CurrentCulture = previousCulture; }
    }

    /// <summary>同一列跨行采用 INTEGER、REAL、TEXT 和 NULL 时，列表与流式物化保持当前转换、溢出和空值规则。</summary>
    [Fact]
    public async Task MixedStorageClassesPreserveCurrentConversions()
    {
        var provider = new SqliteProvider();
        await using var ado = new SqliteComparisonAdo(provider, false);
        await ado.ExecuteNonQueryAsync("CREATE TABLE mixed_reader_values (Id INTEGER PRIMARY KEY, Int32, Int64, Double, Single, Boolean, Text, OptionalInteger, Timestamp, State, OptionalState)");
        await ado.ExecuteNonQueryAsync("""
            INSERT INTO mixed_reader_values VALUES
            (1, 12, 13, 14, 15, -1, '中文', 16, '2026-11-21 12:34:56.1234567', 1, 2),
            (2, 2.5, 3.5, 2.25, 3.25, 0.6, 42, 2.5, '2026-11-21T12:34:56Z', 'Alarm', 'Ready'),
            (3, '123', '456', '1.25', '2.5', '1', 2.5, '7', 'invalid', 'unknown', NULL),
            (4, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL),
            (5, 2147483648, 9223372036854775807, 9223372036854775807, 9223372036854775807, 0, '', -2147483649, 1700000000, 4294967297, 4294967298),
            (6, 1e100, 1e100, 1e100, 1e100, 1e100, X'6162', 1e100, '2026-11-21 12:34:56 UTC', 2, 1)
            """);
        var columns = new[] { "Id", "Int32", "Int64", "Double", "Single", "Boolean", "Text", "OptionalInteger", "Timestamp", "State", "OptionalState" };
        var query = provider.CreateQueryable<SqliteTypedProbeRow>(ado).As("mixed_reader_values").Select(columns).OrderBy(row => row.Id);
        var lists = new List<List<SqliteTypedProbeRow>> { await query.ToListAsync(), new() };
        await foreach (var row in query.ToAsyncEnumerable()) lists[1].Add(row);
        var bind = provider.DbBind;
        await using var reader = await ado.ExecuteReaderAsync("SELECT Int32,Int64,Double,Single,Boolean,Text,OptionalInteger,Timestamp,State,OptionalState FROM mixed_reader_values ORDER BY Id");
        var index = 0;
        while (await reader.ReadAsync())
        {
            foreach (var rows in lists)
            {
                var row = rows[index];
                Assert.Equal((int)(bind.ConvertToClrValue(reader.GetValue(0), typeof(int)) ?? 0), row.Int32);
                Assert.Equal((long)(bind.ConvertToClrValue(reader.GetValue(1), typeof(long)) ?? 0L), row.Int64);
                Assert.Equal((double)(bind.ConvertToClrValue(reader.GetValue(2), typeof(double)) ?? 0d), row.Double);
                Assert.Equal((float)(bind.ConvertToClrValue(reader.GetValue(3), typeof(float)) ?? 0f), row.Single);
                Assert.Equal((bool)(bind.ConvertToClrValue(reader.GetValue(4), typeof(bool)) ?? false), row.Boolean);
                Assert.Equal((string?)bind.ConvertToClrValue(reader.GetValue(5), typeof(string)), row.Text);
                Assert.Equal((int?)bind.ConvertToClrValue(reader.GetValue(6), typeof(int?)), row.OptionalInteger);
                var timestamp = (DateTime)(bind.ConvertToClrValue(reader.GetValue(7), typeof(DateTime)) ?? default(DateTime));
                Assert.Equal(timestamp, row.Timestamp);
                Assert.Equal(timestamp.Kind, row.Timestamp.Kind);
                Assert.Equal((SqliteTypedProbeState)(bind.ConvertToClrValue(reader.GetValue(8), typeof(SqliteTypedProbeState)) ?? default(SqliteTypedProbeState)), row.State);
                Assert.Equal((SqliteTypedProbeState?)bind.ConvertToClrValue(reader.GetValue(9), typeof(SqliteTypedProbeState?)), row.OptionalState);
            }
            index++;
        }
        Assert.All(lists, rows => Assert.Equal(index, rows.Count));
        Assert.Equal(0, lists[0][4].Int32);
        Assert.Equal(0, lists[0][5].Int64);
        Assert.Null(lists[0][3].OptionalInteger);
    }

    /// <summary>六种写入入口均覆盖两个枚举配置、嵌套 JSON 与空值互换，以及日期和二进制列。</summary>
    [Theory]
    [InlineData(0, false)]
    [InlineData(1, false)]
    [InlineData(2, false)]
    [InlineData(3, false)]
    [InlineData(4, false)]
    [InlineData(5, false)]
    [InlineData(0, true)]
    [InlineData(1, true)]
    [InlineData(2, true)]
    [InlineData(3, true)]
    [InlineData(4, true)]
    [InlineData(5, true)]
    public async Task TypedEntitiesMatchDriverAndReadBack(int operation, bool enumAsString)
    {
        var expected = await WriteAndRead(true, operation, enumAsString);
        var actual = await WriteAndRead(false, operation, enumAsString);
        Assert.Equal(expected, actual);
    }

    /// <summary>按真实类型建表并通过实体查询读回，参数没有使用 object 列或手动转换绕过 ORM。</summary>
    private static async Task<string> WriteAndRead(bool driver, int operation, bool enumAsString)
    {
        var provider = new SqliteProvider();
        provider.DbBind.EnumAsString = enumAsString;
        await using var ado = new SqliteComparisonAdo(provider, driver);
        var maintenance = provider.CreateDbMaintenance(ado);
        await provider.CreateCodeFirst(ado, maintenance).InitTableAsync<SqliteTypedProbeRow>();
        var rows = CreateRows();
        if (operation % 3 != 0)
        {
            await provider.CreateBulkCopy<SqliteTypedProbeRow>(ado).BulkInsertAsync(rows);
            for (var index = 0; index < rows.Length; index++)
            {
                var row = rows[index];
                row.Text = "updated 中文";
                row.State = SqliteTypedProbeState.Alarm;
                row.Samples = index % 2 == 0 ? null : index % 4 == 1 ? [] : [index, -index];
                row.Payload = index % 2 == 0 ? null : new(index + 0.5m, "updated 中文😀", new(-index, "child", null));
            }
        }
        ado.BeforeCommand = command => Assert.Equal(driver, command.Parameters[0].GetType() == typeof(SqliteParameter));
        var affected = operation switch
        {
            0 => await provider.CreateInsertable(ado, rows).ExecuteAsync(),
            1 => await provider.CreateUpdatable(ado, rows).ExecuteAsync(),
            2 => await provider.CreateSavable(ado, rows).ExecuteAsync(),
            3 => await provider.CreateBulkCopy<SqliteTypedProbeRow>(ado).BulkInsertAsync(rows),
            4 => await provider.CreateBulkCopy<SqliteTypedProbeRow>(ado).BulkUpdateAsync(rows),
            _ => await provider.CreateBulkCopy<SqliteTypedProbeRow>(ado).BulkMergeAsync(rows)
        };
        ado.BeforeCommand = null;
        Assert.Equal(rows.Length, affected);
        var readBack = await provider.CreateQueryable<SqliteTypedProbeRow>(ado).OrderBy(row => row.Id).ToListAsync();
        Assert.Equal(rows.Length, readBack.Count);
        Assert.Equal(rows[0].Timestamp.Ticks, readBack[0].Timestamp.Ticks);
        Assert.Equal(rows[0].Identifier, readBack[0].Identifier);
        Assert.Equal(rows[0].Duration, readBack[0].Duration);
        Assert.Equal(rows[0].Binary, readBack[0].Binary);
        for (var index = 0; index < rows.Length; index++)
        {
            Assert.Equal(rows[index].Samples, readBack[index].Samples);
            Assert.Equal(rows[index].Payload, readBack[index].Payload);
        }
        Assert.Equal(rows[0].OptionalState, readBack[0].OptionalState);
        Assert.Null(readBack[1].OptionalDecimal);
        Assert.Null(readBack[1].OptionalTimestamp);
        await using (var json = await ado.ExecuteReaderAsync("SELECT typeof(Samples),Samples,typeof(Payload),Payload FROM native_typed_values ORDER BY Id"))
            foreach (var row in rows)
            {
                Assert.True(await json.ReadAsync());
                Assert.Equal(row.Samples == null ? "null" : "text", json.GetString(0));
                Assert.Equal(row.Payload == null ? "null" : "text", json.GetString(2));
                if (row.Samples == null) Assert.True(json.IsDBNull(1));
                else Assert.Equal(row.Samples.ToSystemTextJsonString(false), json.GetString(1));
                if (row.Payload == null) Assert.True(json.IsDBNull(3));
                else Assert.Equal(row.Payload.ToSystemTextJsonString(false), json.GetString(3));
            }
        var columns = new List<string>();
        await using (var schema = await ado.ExecuteReaderAsync("PRAGMA table_info(native_typed_values)"))
            while (await schema.ReadAsync()) columns.Add(schema.GetString(1));
        var expressions = columns.Select(column => $"typeof(\"{column}\"),hex(CAST(\"{column}\" AS BLOB))");
        var stored = new List<string>();
        await using (var reader = await ado.ExecuteReaderAsync($"SELECT {string.Join(',', expressions)} FROM native_typed_values ORDER BY Id"))
            while (await reader.ReadAsync())
            {
                var cells = new string[reader.FieldCount];
                for (var index = 0; index < cells.Length; index++) cells[index] = reader.GetString(index);
                stored.Add(string.Join('|', cells));
            }
        return string.Join('\n', stored) + "\n" + readBack.ToSystemTextJsonString();
    }

    /// <summary>包含强类型非空值、可空值及空集合，边界使用当前 SQLite 整数可读回的有效范围。</summary>
    private static SqliteTypedProbeRow[] CreateRows()
    {
        var rows = new SqliteTypedProbeRow[16];
        for (var index = 0; index < rows.Length; index += 2)
        {
            rows[index] = new()
            {
                Id = index + 1,
                Boolean = true,
                Int8 = sbyte.MinValue,
                UInt8 = byte.MaxValue,
                Int16 = short.MinValue,
                UInt16 = ushort.MaxValue,
                Int32 = int.MinValue,
                UInt32 = uint.MaxValue,
                Int64 = long.MinValue,
                UInt64 = long.MaxValue,
                Single = 1.2345678f,
                Double = 1.2345678901234567d,
                Decimal = 123456789.12345m,
                Timestamp = new DateTime(2026, 11, 19, 1, 2, 3, DateTimeKind.Utc).AddTicks(1234567),
                Offset = new DateTimeOffset(2026, 11, 19, 1, 2, 3, TimeSpan.FromHours(-7)),
                Identifier = Guid.Parse("abcdefff-1234-5678-90ab-cdef01234567"),
                Duration = TimeSpan.FromTicks(123456789),
                Text = "中文😀\0tail",
                Binary = [0, 1, 255],
                State = SqliteTypedProbeState.Ready,
                OptionalBoolean = false,
                OptionalInteger = 42,
                OptionalDecimal = 1.23000m,
                OptionalTimestamp = DateTime.MaxValue,
                OptionalOffset = DateTimeOffset.MinValue,
                OptionalIdentifier = Guid.Empty,
                OptionalDuration = TimeSpan.MinValue,
                OptionalState = SqliteTypedProbeState.Alarm,
                Samples = [1, 2, -3],
                Payload = new(1.2345m, "nested 中文", new(-2.5m, "child 😀", null))
            };
            rows[index + 1] = new() { Id = index + 2, Timestamp = DateTime.MinValue, Offset = DateTimeOffset.MaxValue, Identifier = Guid.Empty, Text = string.Empty, Binary = [], State = SqliteTypedProbeState.Ready };
        }
        return rows;
    }
}
