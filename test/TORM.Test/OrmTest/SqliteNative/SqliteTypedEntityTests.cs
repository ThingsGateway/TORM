using Microsoft.Data.Sqlite;

using TORM;

using TUtility;
using TUtility.Json.Extension;

using Xunit;

namespace TGateway.Test.OrmTest.SqliteNative;

/// <summary>强类型实体必须经过真实列元数据和 ORM 转换，与驱动对照后再通过实体查询读回。</summary>
public sealed class SqliteTypedEntityTests
{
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
                Id = index + 1, Boolean = true, Int8 = sbyte.MinValue, UInt8 = byte.MaxValue, Int16 = short.MinValue, UInt16 = ushort.MaxValue,
                Int32 = int.MinValue, UInt32 = uint.MaxValue, Int64 = long.MinValue, UInt64 = long.MaxValue,
                Single = 1.2345678f, Double = 1.2345678901234567d, Decimal = 123456789.12345m,
                Timestamp = new DateTime(2026, 11, 19, 1, 2, 3, DateTimeKind.Utc).AddTicks(1234567),
                Offset = new DateTimeOffset(2026, 11, 19, 1, 2, 3, TimeSpan.FromHours(-7)), Identifier = Guid.Parse("abcdefff-1234-5678-90ab-cdef01234567"),
                Duration = TimeSpan.FromTicks(123456789), Text = "中文😀\0tail", Binary = [0, 1, 255], State = SqliteTypedProbeState.Ready,
                OptionalBoolean = false, OptionalInteger = 42, OptionalDecimal = 1.23000m, OptionalTimestamp = DateTime.MaxValue,
                OptionalOffset = DateTimeOffset.MinValue, OptionalIdentifier = Guid.Empty, OptionalDuration = TimeSpan.MinValue,
                OptionalState = SqliteTypedProbeState.Alarm, Samples = [1, 2, -3], Payload = new(1.2345m, "nested 中文", new(-2.5m, "child 😀", null))
            };
            rows[index + 1] = new() { Id = index + 2, Timestamp = DateTime.MinValue, Offset = DateTimeOffset.MaxValue, Identifier = Guid.Empty, Text = string.Empty, Binary = [], State = SqliteTypedProbeState.Ready };
        }
        return rows;
    }
}
