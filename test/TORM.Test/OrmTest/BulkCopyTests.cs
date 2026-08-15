using Xunit;

using DatabaseType = TORM.DatabaseType;

namespace ThingsGatewayRuntime.Test.OrmTest;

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
}
