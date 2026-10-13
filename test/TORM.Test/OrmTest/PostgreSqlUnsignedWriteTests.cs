using Xunit;

namespace TGateway.Test.OrmTest;

/// <summary>在真实PostgreSQL验证超出有符号范围的协议数值，防止普通参数和COPY写入拒绝或截断。</summary>
public sealed class PostgreSqlUnsignedWriteTests
{
    /// <summary>插入、COPY插入、COPY更新和COPY合并都保存完整无符号范围，可空列同时验证实际数据库空值。</summary>
    [Fact]
    [Trait("Category", "ExternalDatabase")]
    public async Task UnsignedRange_AllWriteModes_PreservesValuesAndNull()
    {
        var connection = Environment.GetEnvironmentVariable("ORM_TEST_PGSQL");
        Assert.False(string.IsNullOrWhiteSpace(connection), "该集成回归需要明确的ORM_TEST_PGSQL隔离数据库。");
        using var budget = new CancellationTokenSource(TimeSpan.FromMinutes(2));
        using var db = new OrmClient(new ConnectionConfig { DatabaseType = DatabaseType.PostgreSql, ConnectionString = connection });
        var table = "video_unsigned_" + Guid.NewGuid().ToString("N");
        await db.CodeFirst.As(table).InitTableAsync(typeof(UnsignedRecord), budget.Token);
        try
        {
            await db.Insertable(new UnsignedRecord { Id = 1, Revision = uint.MaxValue, Counter = ulong.MaxValue, Channel = ushort.MaxValue, OptionalRevision = uint.MaxValue })
                .As(table).ExecuteAsync(budget.Token);
            await db.BulkCopy<UnsignedRecord>().As(table).BulkInsertAsync([
                new() { Id = 2, Revision = uint.MaxValue, Counter = ulong.MaxValue, Channel = ushort.MaxValue, OptionalRevision = null }
            ], budget.Token);
            var inserted = await db.Queryable<UnsignedRecord>().As(table).OrderBy(row => row.Id).ToListAsync(budget.Token);
            Assert.Equal(2, inserted.Count);
            Assert.All(inserted, row => { Assert.Equal(uint.MaxValue, row.Revision); Assert.Equal(ulong.MaxValue, row.Counter); Assert.Equal(ushort.MaxValue, row.Channel); });
            Assert.Equal(uint.MaxValue, inserted[0].OptionalRevision);
            Assert.Null(inserted[1].OptionalRevision);
            await db.BulkCopy<UnsignedRecord>().As(table).BulkUpdateAsync([
                new() { Id = 1, Revision = 2147483648u, Counter = 9223372036854775808ul, Channel = 32768, OptionalRevision = null }
            ], budget.Token);
            await db.BulkCopy<UnsignedRecord>().As(table).BulkMergeAsync([
                new() { Id = 2, Revision = 2147483648u, Counter = 9223372036854775808ul, Channel = 32768, OptionalRevision = uint.MaxValue },
                new() { Id = 3, Revision = uint.MaxValue, Counter = ulong.MaxValue, Channel = ushort.MaxValue, OptionalRevision = null }
            ], budget.Token);
            var final = await db.Queryable<UnsignedRecord>().As(table).OrderBy(row => row.Id).ToListAsync(budget.Token);
            Assert.Equal(3, final.Count);
            Assert.All(final.Take(2), row => { Assert.Equal(2147483648u, row.Revision); Assert.Equal(9223372036854775808ul, row.Counter); Assert.Equal((ushort)32768, row.Channel); });
            Assert.Null(final[0].OptionalRevision);
            Assert.Equal(uint.MaxValue, final[1].OptionalRevision);
            Assert.Equal(uint.MaxValue, final[2].Revision);
            Assert.Equal(ulong.MaxValue, final[2].Counter);
            Assert.Equal(ushort.MaxValue, final[2].Channel);
            Assert.Null(final[2].OptionalRevision);
        }
        finally
        {
            using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            await db.DbMaintenance.DropTableAsync(table, cleanup.Token);
        }
    }

    /// <summary>最小表复现SOE的uint配置修订，同时覆盖其他当前无符号列映射的完整范围。</summary>
    [OrmTable("video_unsigned_record")]
    public sealed class UnsignedRecord
    {
        /// <summary>主键使更新与合并精确对应同一记录。</summary>
        [OrmColumn(IsPrimaryKey = true)]
        public int Id { get; set; }
        /// <summary>IEC报告ConfRev使用相同uint类型，最大值不能转换为负数。</summary>
        public uint Revision { get; set; }
        /// <summary>完整ulong超出bigint范围，应保存到精确numeric列。</summary>
        public ulong Counter { get; set; }
        /// <summary>ushort上半区需要integer，不应缩小为有符号short。</summary>
        public ushort Channel { get; set; }
        /// <summary>可空uint列与普通uint使用相同值转换，null仍保存实际数据库空值。</summary>
        [OrmColumn(IsNullable = NullableState.Nullable)]
        public uint? OptionalRevision { get; set; }
    }
}
