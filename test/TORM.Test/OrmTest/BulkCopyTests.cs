using Xunit;

using DatabaseType = TORM.DatabaseType;

namespace TGateway.Test.OrmTest;

public class BulkCopyTests : OrmTestBase
{
    #region BulkInsertAsync

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task BulkCopy_BulkInsertAsync_InsertsEntities(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.DbMaintenance.CreateDatabaseAsync();
            await db.DbMaintenance.DropTableAsync(EntityInfo.GetEntityInfo<TestSavableEntity>().TableName);
            await db.CodeFirst!.InitTableAsync<TestSavableEntity>();

            var entities = Enumerable.Range(1, 50).Select(i => new TestSavableEntity
            {
                Id = i,
                Name = $"user_{i}",
                Score = i * 10,
            }).ToList();

            var affected = await db.BulkCopy<TestSavableEntity>().BulkInsertAsync(entities);
            Assert.Equal(50, affected);

            var results = await db.Queryable<TestSavableEntity>().ToListAsync();
            Assert.Equal(50, results.Count);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task BulkCopy_BulkInsertAsync_EmptyList_ReturnsZero(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.DbMaintenance.CreateDatabaseAsync();
            await db.DbMaintenance.DropTableAsync(EntityInfo.GetEntityInfo<TestJsonEntity>().TableName);
            await db.CodeFirst!.InitTableAsync<TestSavableEntity>();

            var affected = await db.BulkCopy<TestSavableEntity>().BulkInsertAsync([]);
            Assert.Equal(0, affected);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    #endregion

    #region BulkUpdateAsync

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task BulkCopy_BulkUpdateAsync_UpdatesEntities(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.DbMaintenance.CreateDatabaseAsync();
            await db.DbMaintenance.DropTableAsync(EntityInfo.GetEntityInfo<TestSavableEntity>().TableName);
            await db.CodeFirst!.InitTableAsync<TestSavableEntity>();

            var entities = Enumerable.Range(1, 10).Select(i => new TestSavableEntity
            {
                Id = i,
                Name = $"user_{i}",
                Score = i * 10,
            }).ToList();
            await db.BulkCopy<TestSavableEntity>().BulkInsertAsync(entities);

            foreach (var e in entities)
            {
                e.Name = $"updated_{e.Id}";
                e.Score = e.Score + 1;
            }
            var affected = await db.BulkCopy<TestSavableEntity>().BulkUpdateAsync(entities);
            Assert.Equal(10, affected);

            var results = await db.Queryable<TestSavableEntity>().ToListAsync();
            Assert.All(results, r => Assert.StartsWith("updated_", r.Name));
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task BulkCopy_BulkUpdateAsync_EmptyList_ReturnsZero(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.DbMaintenance.CreateDatabaseAsync();
            await db.DbMaintenance.DropTableAsync(EntityInfo.GetEntityInfo<TestSavableEntity>().TableName);
            await db.CodeFirst!.InitTableAsync<TestSavableEntity>();

            var affected = await db.BulkCopy<TestSavableEntity>().BulkUpdateAsync([]);
            Assert.Equal(0, affected);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    #endregion

    #region BulkCopy with IsJson

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task BulkCopy_BulkInsert_WithJsonColumns(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.DbMaintenance.CreateDatabaseAsync();
            await db.DbMaintenance.DropTableAsync(EntityInfo.GetEntityInfo<TestJsonEntity>().TableName);
            await db.CodeFirst!.InitTableAsync<TestJsonEntity>();

            var entities = new List<TestJsonEntity>
            {
                new() { Id = 1, Name = "a", Payload = new JsonPayload { Key = "k1", Value = 1 }, Tags = [1] },
                new() { Id = 2, Name = "b", Payload = new JsonPayload { Key = "k2", Value = 2 }, Tags = [2, 3] },
                new() { Id = 3, Name = "c", Payload = null, Tags = null },
            };

            var affected = await db.BulkCopy<TestJsonEntity>().BulkInsertAsync(entities);
            Assert.Equal(3, affected);

            var results = await db.Queryable<TestJsonEntity>().ToListAsync();
            Assert.Equal(3, results.Count);

            var first = results.First(r => r.Id == 1);
            Assert.Equal("k1", first.Payload!.Key);
            Assert.Equal([1], first.Tags);

            var third = results.First(r => r.Id == 3);
            Assert.Null(third.Payload);
            Assert.Null(third.Tags);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    #endregion

    #region BulkCopy large batch

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task BulkCopy_BulkInsertAsync_LargeBatch_VerifiesBatching(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.DbMaintenance.CreateDatabaseAsync();
            await db.DbMaintenance.DropTableAsync(EntityInfo.GetEntityInfo<TestSavableEntity>().TableName);
            await db.CodeFirst!.InitTableAsync<TestSavableEntity>();

            var entities = Enumerable.Range(1, 1500).Select(i => new TestSavableEntity
            {
                Id = i,
                Name = $"user_{i}",
                Score = i,
            }).ToList();

            var affected = await db.BulkCopy<TestSavableEntity>().BulkInsertAsync(entities);
            Assert.Equal(1500, affected);

            var count = await db.Queryable<TestSavableEntity>().CountAsync();
            Assert.Equal(1500, count);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    #endregion

    #region BulkMergeAsync

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task BulkCopy_BulkMergeAsync_InsertsAndUpdates(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.DbMaintenance.CreateDatabaseAsync();
            await db.DbMaintenance.DropTableAsync(EntityInfo.GetEntityInfo<TestSavableEntity>().TableName);
            await db.CodeFirst!.InitTableAsync<TestSavableEntity>();
            await db.Insertable(new TestSavableEntity { Id = 1, Name = "alice", Score = 90 }).ExecuteAsync();
            await db.Insertable(new TestSavableEntity { Id = 2, Name = "bob", Score = 80 }).ExecuteAsync();

            var entities = new List<TestSavableEntity>
            {
                new() { Id = 1, Name = "alice_v2", Score = 95 },
                new() { Id = 2, Name = "bob_v2", Score = 85 },
                new() { Id = 3, Name = "charlie", Score = 70 },
            };
            var affected = await db.BulkCopy<TestSavableEntity>().BulkMergeAsync(entities);
            Assert.True(affected > 0);

            var results = await db.Queryable<TestSavableEntity>().ToListAsync();
            Assert.Equal(3, results.Count);
            Assert.Equal("alice_v2", results.First(r => r.Id == 1).Name);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    /// <summary>
    /// 验证批量合并为新增记录写入全部列，同时仅更新已有记录的指定列。
    /// </summary>
    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task BulkCopy_BulkMergeAsync_UpdateColumnsPreservesOtherColumns(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.DbMaintenance.CreateDatabaseAsync();
            await db.DbMaintenance.DropTableAsync(EntityInfo.GetEntityInfo<TestSavableEntity>().TableName);
            await db.CodeFirst!.InitTableAsync<TestSavableEntity>();
            await db.Insertable(new TestSavableEntity { Id = 1, Name = "original", Score = 10 }).ExecuteAsync();

            var entities = new List<TestSavableEntity>
            {
                new() { Id = 1, Name = "changed", Score = 20 },
                new() { Id = 2, Name = "inserted", Score = 30 },
            };
            var affected = await db.BulkCopy<TestSavableEntity>()
                .UpdateColumns(a => new { a.Score })
                .BulkMergeAsync(entities);

            Assert.True(affected > 0);
            var results = await db.Queryable<TestSavableEntity>().OrderBy(a => a.Id).ToListAsync();
            Assert.Equal(2, results.Count);
            Assert.Equal("original", results[0].Name);
            Assert.Equal(20, results[0].Score);
            Assert.Equal("inserted", results[1].Name);
            Assert.Equal(30, results[1].Score);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    #endregion

    /// <summary>普通参数插入、更新及二进制条件查询真实往返，防止只修复COPY而仍将bytea参数绑定成SQL文本。</summary>
    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Parameters_ShouldPreserveBinaryAcrossInsertUpdateAndQuery(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        var table = "parameter_binary_" + Guid.NewGuid().ToString("N");
        try
        {
            await db.DbMaintenance.CreateDatabaseAsync();
            await db.CodeFirst.As(table).InitTableAsync<BinaryBulkRecord>();
            var records = new List<BinaryBulkRecord>
            {
                new() { Id = 1, Payload = [0, 0x27, 0x5C, 0x86, 0xFF], Text = "中文与引号'\\" },
                new() { Id = 2, Payload = [], Text = "空字节" },
                new() { Id = 3, Payload = null, Text = "空值" }
            };
            foreach (var record in records)
                Assert.Equal(1, await db.Insertable(record).As(table).ExecuteAsync());
            await AssertBinaryRowsAsync(db, table, records);

            records[0].Payload = [0x8A, 0x03, 0xE4, 0xB8, 0xAD];
            records[1].Payload = null;
            records[2].Payload = [];
            foreach (var record in records)
                Assert.Equal(1, await db.Updatable(record).As(table).ExecuteAsync());
            await AssertBinaryRowsAsync(db, table, records);

            var expected = records[0].Payload;
            var matched = await db.Queryable<BinaryBulkRecord>().As(table).Where(row => row.Payload == expected).ToListAsync();
            Assert.Equal(records[0].Id, Assert.Single(matched).Id);
        }
        finally
        {
            await db.DbMaintenance.DropTableAsync(table);
            CleanupDbFile(connectionString);
        }
    }

    /// <summary>真实数据库验证批量插入、临时表更新及合并均保留二进制、空值和文本转义，不把传输用的 Base64 当成 BLOB。</summary>
    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task BulkCopy_ShouldPreserveBinaryAcrossInsertUpdateAndMerge(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        var table = "bulk_binary_" + Guid.NewGuid().ToString("N");
        try
        {
            await db.DbMaintenance.CreateDatabaseAsync();
            await db.CodeFirst.As(table).InitTableAsync<BinaryBulkRecord>();
            var records = new List<BinaryBulkRecord>
            {
                new() { Id = 1, Payload = [0x86, 0x05, 0x08, 0x47, 0x47, 0x3A, 0x00], Text = "中文\t字段\n换行\\N" },
                new() { Id = 2, Payload = [], Text = "空字节" },
                new() { Id = 3, Payload = null, Text = "空值" },
                new() { Id = 4, Payload = [0, 0x09, 0x0A, 0x0D, 0x1A, 0x5C, 0x80, 0xFF], Text = "控制字节" }
            };
            await db.BulkCopy<BinaryBulkRecord>().As(table).BulkInsertAsync(records);
            await AssertBinaryRowsAsync(db, table, records);

            records[0].Payload = [0xFF, 0, 0x5C, 0x09];
            records[1].Payload = null;
            records[2].Payload = [];
            records[3].Payload = [0x8A, 0x03, 0xE4, 0xB8, 0xAD];
            await db.BulkCopy<BinaryBulkRecord>().As(table).BulkUpdateAsync(records);
            await AssertBinaryRowsAsync(db, table, records);

            records[0].Payload = [];
            records[2].Payload = null;
            records.Add(new() { Id = 5, Payload = [0, 0xFF, 0x0D, 0x0A], Text = "合并新增\t中文" });
            await db.BulkCopy<BinaryBulkRecord>().As(table).BulkMergeAsync(records);
            await AssertBinaryRowsAsync(db, table, records);
        }
        finally
        {
            await db.DbMaintenance.DropTableAsync(table);
            CleanupDbFile(connectionString);
        }
    }

    /// <summary>逐行比较数据库恢复的原始字节，区分 null 与零长度并同时验证非二进制列。</summary>
    private static async Task AssertBinaryRowsAsync(OrmClient db, string table, IReadOnlyList<BinaryBulkRecord> expected)
    {
        var actual = await db.Queryable<BinaryBulkRecord>().As(table).OrderBy(row => row.Id).ToListAsync();
        Assert.Equal(expected.Count, actual.Count);
        for (var index = 0; index < expected.Count; index++)
        {
            Assert.Equal(expected[index].Id, actual[index].Id);
            Assert.Equal(expected[index].Payload, actual[index].Payload);
            Assert.Equal(expected[index].Text, actual[index].Text);
        }
    }

    /// <summary>同时携带可空二进制和普通文本，覆盖原生批量载入的列映射边界。</summary>
    [OrmTable("bulk_binary_record")]
    public sealed class BinaryBulkRecord
    {
        /// <summary>供临时表关联更新与冲突合并定位的稳定主键。</summary>
        [OrmColumn(IsPrimaryKey = true)]
        public int Id { get; set; }

        /// <summary>必须原样落入物理二进制列，null 与空字节使用不同语义。</summary>
        [OrmColumn(IsNullable = NullableState.Nullable)]
        public byte[]? Payload { get; set; }

        /// <summary>带中文及 TSV 分隔符的文本用于确认二进制映射不影响普通列。</summary>
        public string Text { get; set; } = string.Empty;
    }
}
