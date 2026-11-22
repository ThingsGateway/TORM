using System.Data.Common;

using Xunit;

namespace TGateway.Test.OrmTest;

/// <summary>通过四种真实数据库验证批量输入的单次消费、字段转换和失败时事务所有权。</summary>
public sealed class BulkCopyStreamingTests : OrmTestBase
{
    /// <summary>选列更新不能读取未更新正文，自增键和可空自定义键均可匹配，调用方事务仍支持回滚。</summary>
    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task SelectedUpdateColumnsDoNotReadUnselectedPayload(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        var table = "bulk_columns_" + Guid.NewGuid().ToString("N");
        try
        {
            await db.CodeFirst!.As(table).InitTableAsync<BulkUpdateColumnProbe>();
            var records = new[]
            {
                new BulkUpdateColumnProbe { Match = "first", Value = 1, Payload = [0, 255, 92] },
                new BulkUpdateColumnProbe { Match = null, Value = 2, Payload = [] }
            };
            foreach (var record in records)
            {
                record.Id = checked((int)await db.Insertable(record).As(table).ExecuteReturnIdentityAsync());
                record.RejectPayloadRead = true;
                record.Value += 10;
            }
            var source = new SingleUseBulkEnumerable<BulkUpdateColumnProbe>(records);
            Assert.Equal(2, await db.BulkCopy<BulkUpdateColumnProbe>().As(table).UpdateColumns(row => row.Value).BulkUpdateAsync(source));
            Assert.Equal(1, source.EnumerationCount);
            Assert.Equal(1, source.DisposeCount);
            var actual = await db.Queryable<BulkUpdateColumnProbe>().As(table).OrderBy(row => row.Id).ToListAsync();
            Assert.Equal(new int?[] { 11, 12 }, actual.Select(row => row.Value));
            Assert.Equal(new byte[] { 0, 255, 92 }, actual[0].Payload);
            Assert.Empty(actual[1].Payload!);
            await db.Ado.BeginTransactionAsync();
            try
            {
                records[0].Value = null;
                records[1].Value = 22;
                Assert.Equal(2, await db.BulkCopy<BulkUpdateColumnProbe>().As(table).WhereColumns(row => row.Match).UpdateColumns(row => row.Value).BulkUpdateAsync(records));
                actual = await db.Queryable<BulkUpdateColumnProbe>().As(table).OrderBy(row => row.Id).ToListAsync();
                Assert.Null(actual[0].Value);
                Assert.Equal(22, actual[1].Value);
            }
            finally { await db.Ado.RollbackTransactionAsync(); }
            actual = await db.Queryable<BulkUpdateColumnProbe>().As(table).OrderBy(row => row.Id).ToListAsync();
            Assert.Equal(new int?[] { 11, 12 }, actual.Select(row => row.Value));
        }
        finally { await db.DbMaintenance!.DropTableAsync(table); }
    }

    /// <summary>更换原生批量接口不应改变 DATETIME 的墙钟时间，也不能受连接日期种类限制或损坏跨天时长。</summary>
    [Fact]
    [Trait("Category", "ExternalDatabase")]
    public async Task MySqlBulkTemporalValuesPreserveWallClockTime()
    {
        var connection = Environment.GetEnvironmentVariable("ORM_TEST_MYSQL");
        Assert.False(string.IsNullOrWhiteSpace(connection), "ORM_TEST_MYSQL is required for this integration test.");
        var builder = new MySqlConnector.MySqlConnectionStringBuilder(connection) { DateTimeKind = MySqlConnector.MySqlDateTimeKind.Utc };
        using var db = new OrmClient(new ConnectionConfig { DatabaseType = DatabaseType.MySql, ConnectionString = builder.ConnectionString });
        using var budget = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var table = "bulk_temporal_" + Guid.NewGuid().ToString("N");
        try
        {
            await db.CodeFirst!.As(table).InitTableAsync<BulkTemporalRecord>(budget.Token);
            var rows = new List<BulkTemporalRecord>
            {
                new() { Id = 1, Offset = new DateTimeOffset(2026, 11, 21, 12, 34, 56, TimeSpan.FromHours(8)).AddTicks(1234560), Timestamp = new DateTime(2026, 11, 21, 1, 2, 3, DateTimeKind.Local), Duration = TimeSpan.FromHours(26).Add(TimeSpan.FromTicks(1234560)) },
                new() { Id = 2 }
            };
            for (var operation = 0; operation < 3; operation++)
            {
                if (operation > 0)
                {
                    rows[0].Offset = rows[0].Offset!.Value.AddHours(1).ToOffset(TimeSpan.FromHours(-7));
                    rows[0].Timestamp = rows[0].Timestamp!.Value.AddMinutes(1);
                    rows[0].Duration = -rows[0].Duration!.Value;
                }
                var bulk = db.BulkCopy<BulkTemporalRecord>().As(table);
                if (operation == 0) await bulk.BulkInsertAsync(rows, budget.Token);
                else if (operation == 1) await bulk.BulkUpdateAsync(rows, budget.Token);
                else await bulk.BulkMergeAsync(rows, budget.Token);
                await using var reader = await db.Ado.ExecuteReaderAsync($"SELECT `Offset`,`Timestamp`,`Duration` FROM `{table}` ORDER BY Id", null, budget.Token);
                Assert.True(await reader.ReadAsync(budget.Token));
                Assert.True(rows[0].Offset!.Value.DateTime.Ticks == reader.GetDateTime(0).Ticks, $"Operation {operation}: DATETIME wall clock or precision changed.");
                Assert.Equal(rows[0].Timestamp!.Value.Ticks, reader.GetDateTime(1).Ticks);
                Assert.Equal(rows[0].Duration!.Value, (TimeSpan)reader.GetValue(2));
                Assert.True(await reader.ReadAsync(budget.Token));
                Assert.True(reader.IsDBNull(0));
                Assert.True(reader.IsDBNull(1));
                Assert.True(reader.IsDBNull(2));
                Assert.False(await reader.ReadAsync(budget.Token));
            }
        }
        finally { await db.DbMaintenance!.DropTableAsync(table, CancellationToken.None); }
    }

    /// <summary>三种批量入口均支持一次性输入，长二进制、JSON、枚举及空值可以完整往返。</summary>
    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task BulkWrites_ConsumeInputOnceAndPreserveValues(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        foreach (var enumAsString in new[] { false, true })
        {
            db.DbProvider.DbBind.EnumAsString = enumAsString;
            var table = "bulk_stream_" + Guid.NewGuid().ToString("N");
            try
            {
                await db.CodeFirst!.As(table).InitTableAsync<BulkStreamingRecord>();
                var rows = new List<BulkStreamingRecord>
                {
                    new() { Id = 1, Payload = Enumerable.Range(0, 18000).Select(i => (byte)(i % 251)).ToArray(), Text = "中文😀\t\\N\r\n'\"", State = BulkStreamingState.Initial, Labels = ["中文", "\t\n\"\\"] },
                    new() { Id = 2, Payload = [], Text = null, State = null, Labels = [] },
                    new() { Id = 3, Payload = null, Text = "empty", State = BulkStreamingState.Initial, Labels = null }
                };
                for (var operation = 0; operation < 3; operation++)
                {
                    if (operation > 0)
                    {
                        rows[0].Payload = operation == 1 ? null : [];
                        rows[0].State = BulkStreamingState.Changed;
                        rows[0].Labels = operation == 1 ? null : ["changed"];
                        rows[0].Text = "updated\t中文";
                        rows[1].Payload = [0, 255, 92];
                    }
                    if (operation == 2) rows.Add(new() { Id = 4, State = BulkStreamingState.Changed, Labels = ["inserted"] });
                    var source = new SingleUseBulkEnumerable<BulkStreamingRecord>(rows);
                    var bulk = db.BulkCopy<BulkStreamingRecord>().As(table);
                    if (operation == 0) await bulk.BulkInsertAsync(source);
                    else if (operation == 1) await bulk.BulkUpdateAsync(source);
                    else await bulk.BulkMergeAsync(source);
                    Assert.Equal(1, source.EnumerationCount);
                    Assert.Equal(1, source.DisposeCount);
                    var actual = await db.Queryable<BulkStreamingRecord>().As(table).OrderBy(row => row.Id).ToListAsync();
                    Assert.Equal(rows.Count, actual.Count);
                    for (var i = 0; i < rows.Count; i++)
                    {
                        Assert.Equal(rows[i].Id, actual[i].Id);
                        Assert.Equal(rows[i].Payload, actual[i].Payload);
                        Assert.Equal(rows[i].Text, actual[i].Text);
                        Assert.Equal(rows[i].State, actual[i].State);
                        Assert.Equal(rows[i].Labels, actual[i].Labels);
                    }
                }
            }
            finally { await db.DbMaintenance!.DropTableAsync(table); }
        }
    }

    /// <summary>重复主键必须可观察为失败，调用者的事务仍可显式回滚，输入枚举器必须释放。</summary>
    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task BulkFailure_PreservesCallerRollbackAndDisposesInput(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        var table = "bulk_error_" + Guid.NewGuid().ToString("N");
        try
        {
            await db.CodeFirst!.As(table).InitTableAsync<BulkStreamingRecord>();
            var source = new SingleUseBulkEnumerable<BulkStreamingRecord>([
                new() { Id = 1, Text = "first" }, new() { Id = 1, Text = "duplicate" }
            ]);
            await db.Ado.BeginTransactionAsync();
            await Assert.ThrowsAnyAsync<DbException>(() => db.BulkCopy<BulkStreamingRecord>().As(table).BulkInsertAsync(source));
            Assert.NotNull(db.Ado.Transaction);
            await db.Ado.RollbackTransactionAsync();
            Assert.Empty(await db.Queryable<BulkStreamingRecord>().As(table).ToListAsync());
            Assert.Equal(1, source.EnumerationCount);
            Assert.Equal(1, source.DisposeCount);
        }
        finally
        {
            if (db.Ado.Transaction != null) await db.Ado.RollbackTransactionAsync();
            await db.DbMaintenance!.DropTableAsync(table);
        }
    }
}
