using System.Data;
using System.Text.Json;

using Xunit;

namespace TGateway.Test.OrmTest;

/// <summary>验证无时区数据库日期在各种物化路径中按连接合同恢复种类，同时保留原始精度。</summary>
public sealed class UtcTimestampReadTests
{
    /// <summary>实体、可空列、连接副本、标量投影和流式读取必须遵守相同的时间合同。</summary>
    [Theory]
    [InlineData(null, DateTimeKind.Unspecified)]
    [InlineData(DateTimeKind.Unspecified, DateTimeKind.Unspecified)]
    [InlineData(DateTimeKind.Utc, DateTimeKind.Utc)]
    public async Task SqliteReads_PreserveTicksAndConfiguredKind(DateTimeKind? configuredKind, DateTimeKind expectedKind)
    {
        await using var db = new OrmClient(new ConnectionConfig
        {
            DatabaseType = DatabaseType.Sqlite,
            ConnectionString = $"Data Source=utc-read-{Guid.NewGuid():N};Mode=Memory;Cache=Shared",
            UnspecifiedDateTimeKind = configuredKind
        });
        await db.CodeFirst!.InitTableAsync<UtcTimestampRecord>();
        var time = new DateTime(2026, 11, 23, 6, 30, 0, DateTimeKind.Utc).AddTicks(1234567);
        await db.InsertableRange(new[]
        {
            new UtcTimestampRecord { Id = 1, Timestamp = time, OptionalTimestamp = time },
            new UtcTimestampRecord { Id = 2, Timestamp = time.AddSeconds(1), OptionalTimestamp = null }
        }).ExecuteAsync();

        await using var copy = db.CopyNew();
        var page = await copy.Queryable<UtcTimestampRecord>().OrderBy(row => row.Id).ToPageListAsync(1, 10);
        Assert.Equal(2, page.Total);
        var first = page.Records[0];
        Assert.Equal(time.Ticks, first.Timestamp.Ticks);
        Assert.Equal(expectedKind, first.Timestamp.Kind);
        Assert.Equal(time.Ticks, first.OptionalTimestamp!.Value.Ticks);
        Assert.Equal(expectedKind, first.OptionalTimestamp.Value.Kind);
        Assert.Null(page.Records[1].OptionalTimestamp);

        var projected = Assert.Single(await copy.Queryable<UtcTimestampRecord>().Where(row => row.Id == 1)
            .Select(row => new UtcTimestampRecord { Timestamp = row.Timestamp, OptionalTimestamp = row.OptionalTimestamp }).ToListAsync());
        Assert.Equal(time.Ticks, projected.Timestamp.Ticks);
        Assert.Equal(expectedKind, projected.Timestamp.Kind);
        Assert.Equal(time.Ticks, projected.OptionalTimestamp!.Value.Ticks);
        Assert.Equal(expectedKind, projected.OptionalTimestamp!.Value.Kind);
        var scalar = Assert.Single(await copy.Queryable<UtcTimestampRecord>().Where(row => row.Id == 1).Select(row => row.Timestamp).ToListAsync());
        Assert.Equal(time.Ticks, scalar.Ticks);
        Assert.Equal(expectedKind, scalar.Kind);

        var minimum = await copy.Queryable<UtcTimestampRecord>().MinAsync(row => row.Timestamp);
        var maximum = await copy.Queryable<UtcTimestampRecord>().MaxAsync(row => row.Timestamp);
        Assert.Equal(time.Ticks, minimum!.Value.Ticks);
        Assert.Equal(time.AddSeconds(1).Ticks, maximum!.Value.Ticks);
        Assert.Equal(expectedKind, minimum.Value.Kind);
        Assert.Equal(expectedKind, maximum.Value.Kind);
        Assert.Null(await copy.Queryable<UtcTimestampRecord>().Where(row => row.Id == 99).MinAsync(row => row.Timestamp));
        Assert.Null(await copy.Queryable<UtcTimestampRecord>().Where(row => row.Id == 99).MaxAsync(row => row.Timestamp));
        var optionalValues = await copy.Queryable<UtcTimestampRecord>().OrderBy(row => row.Id).Select(row => row.OptionalTimestamp).ToListAsync();
        Assert.Equal(2, optionalValues.Count);
        Assert.Equal(time.Ticks, optionalValues[0]!.Value.Ticks);
        Assert.Equal(expectedKind, optionalValues[0]!.Value.Kind);
        Assert.Null(optionalValues[1]);

        var streamedRows = 0;
        await foreach (var row in copy.Queryable<UtcTimestampRecord>().Where(row => row.Id == 1).ToAsyncEnumerable())
        {
            streamedRows++;
            Assert.Equal(time.Ticks, row.Timestamp.Ticks);
            Assert.Equal(expectedKind, row.Timestamp.Kind);
        }
        Assert.Equal(1, streamedRows);
        var streamedValues = 0;
        await foreach (var value in copy.Queryable<UtcTimestampRecord>().Where(row => row.Id == 1).Select(row => row.Timestamp).ToAsyncEnumerable())
        {
            streamedValues++;
            Assert.Equal(time.Ticks, value.Ticks);
            Assert.Equal(expectedKind, value.Kind);
        }
        Assert.Equal(1, streamedValues);
        using var json = JsonDocument.Parse(JsonSerializer.Serialize(first));
        Assert.Equal(expectedKind == DateTimeKind.Utc, json.RootElement.GetProperty(nameof(UtcTimestampRecord.Timestamp)).GetString()!.EndsWith('Z'));
    }

    /// <summary>共用实体元数据的不同连接不得复用错误的日期读取计划，日期列和可空列均不应装箱后赋值。</summary>
    [Theory]
    [InlineData(DatabaseType.Sqlite)]
    [InlineData(DatabaseType.MySql)]
    [InlineData(DatabaseType.SqlServer)]
    [InlineData(DatabaseType.PostgreSql)]
    public void TypedReaders_IsolateUtcAndWallClockConnections(DatabaseType databaseType)
    {
        var time = new DateTime(2026, 11, 23, 6, 30, 0).AddTicks(1234567);
        using var table = new DataTable();
        table.Columns.Add(nameof(UtcTimestampRecord.Timestamp), typeof(DateTime)).DateTimeMode = DataSetDateTime.Unspecified;
        table.Columns.Add(nameof(UtcTimestampRecord.OptionalTimestamp), typeof(DateTime)).DateTimeMode = DataSetDateTime.Unspecified;
        table.Rows.Add(time, time);
        table.Rows.Add(time, DBNull.Value);
        foreach (var kind in new DateTimeKind?[] { DateTimeKind.Utc, DateTimeKind.Unspecified, null, DateTimeKind.Utc })
        {
            using var db = new OrmClient(new ConnectionConfig { DatabaseType = databaseType, UnspecifiedDateTimeKind = kind });
            using var reader = table.CreateDataReader();
            var columns = EntityInfo.GetEntityInfo<UtcTimestampRecord>().ColumnNameKeys;
            var readTime = db.DbBind!.CreateColumnReader(columns[nameof(UtcTimestampRecord.Timestamp)], reader, 0);
            var readOptional = db.DbBind.CreateColumnReader(columns[nameof(UtcTimestampRecord.OptionalTimestamp)], reader, 1);
            Assert.NotNull(readTime);
            Assert.NotNull(readOptional);
            Assert.True(reader.Read());
            var result = new UtcTimestampRecord();
            readTime(reader, result, 0);
            readOptional(reader, result, 1);
            Assert.Equal(time.Ticks, result.Timestamp.Ticks);
            Assert.Equal(kind ?? DateTimeKind.Unspecified, result.Timestamp.Kind);
            Assert.Equal(time.Ticks, result.OptionalTimestamp!.Value.Ticks);
            Assert.Equal(kind ?? DateTimeKind.Unspecified, result.OptionalTimestamp.Value.Kind);
            Assert.True(reader.Read());
            readOptional(reader, result, 1);
            Assert.Null(result.OptionalTimestamp);
        }
    }

    /// <summary>非动态代码转换路径应补齐无标记时间，保留已标记时间，并使数据库空值继续为空。</summary>
    [Theory]
    [InlineData(DatabaseType.Sqlite)]
    [InlineData(DatabaseType.MySql)]
    [InlineData(DatabaseType.SqlServer)]
    [InlineData(DatabaseType.PostgreSql)]
    public void Conversion_RestoresOnlyMissingKindAndPreservesNull(DatabaseType databaseType)
    {
        using var db = new OrmClient(new ConnectionConfig { DatabaseType = databaseType, UnspecifiedDateTimeKind = DateTimeKind.Utc });
        var bind = db.DbBind!;
        foreach (var sourceKind in new[] { DateTimeKind.Unspecified, DateTimeKind.Utc, DateTimeKind.Local })
        {
            var time = new DateTime(2026, 11, 23, 6, 30, 0, sourceKind).AddTicks(1234567);
            foreach (var targetType in new[] { typeof(DateTime), typeof(DateTime?) })
            {
                var result = Assert.IsType<DateTime>(bind.ConvertToClrValue(time, targetType));
                Assert.Equal(time.Ticks, result.Ticks);
                Assert.Equal(sourceKind == DateTimeKind.Unspecified ? DateTimeKind.Utc : sourceKind, result.Kind);
            }
        }
        var parsed = Assert.IsType<DateTime>(bind.ConvertToClrValue("2026-11-23 06:30:00.1234567", typeof(DateTime?)));
        Assert.Equal(new DateTime(2026, 11, 23, 6, 30, 0).AddTicks(1234567).Ticks, parsed.Ticks);
        Assert.Equal(DateTimeKind.Utc, parsed.Kind);
        Assert.Null(bind.ConvertToClrValue(DBNull.Value, typeof(DateTime?)));
        Assert.Null(bind.ConvertToClrValue(null, typeof(DateTime?)));
    }
}

/// <summary>以同一实体覆盖非空、可空时间和数据库空值，不参与业务模型定义。</summary>
[OrmTable("utc_timestamp_read")]
public sealed class UtcTimestampRecord
{
    /// <summary>区分两条具有不同空值形态的记录。</summary>
    [OrmColumn(IsPrimaryKey = true)]
    public long Id { get; set; }

    /// <summary>保存带子毫秒精度的必填时间。</summary>
    public DateTime Timestamp { get; set; }

    /// <summary>验证可空日期的值和数据库空值都使用相同物化计划。</summary>
    [OrmColumn(IsNullable = NullableState.Nullable)]
    public DateTime? OptionalTimestamp { get; set; }
}
