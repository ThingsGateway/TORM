using Xunit;
using DatabaseType = TORM.DatabaseType;

namespace ThingsGatewayRuntime.Test.OrmTest;

public class OrmSaveableExecutionTests : OrmTestBase
{
    #region SplitAsync

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Saveable_SplitAsync_SplitsEntitiesCorrectly(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestSaveableEntity>();

            // 插入一些初始数据
            await db.Insertable(new TestSaveableEntity { Id = 1, Name = "alice", Score = 90 }).ExecuteAsync();
            await db.Insertable(new TestSaveableEntity { Id = 2, Name = "bob", Score = 80 }).ExecuteAsync();

            // 准备要保存的实体列表（包含已存在和不存在的）
            var entities = new List<TestSaveableEntity>
            {
                new() { Id = 1, Name = "alice_updated", Score = 95 }, // 已存在，应该更新
                new() { Id = 2, Name = "bob_updated", Score = 85 }, // 已存在，应该更新
                new() { Id = 3, Name = "charlie", Score = 70 }, // 不存在，应该插入
                new() { Id = 4, Name = "david", Score = 60 }, // 不存在，应该插入
            };

            var (toInsert, toUpdate) = await db.Saveable(entities).SplitAsync();

            Assert.Equal(2, toInsert.Count);
            Assert.Equal(2, toUpdate.Count);

            // 验证要插入的实体
            Assert.Contains(toInsert, e => e.Id == 3);
            Assert.Contains(toInsert, e => e.Id == 4);

            // 验证要更新的实体
            Assert.Contains(toUpdate, e => e.Id == 1);
            Assert.Contains(toUpdate, e => e.Id == 2);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Saveable_SplitAsync_EmptyList_ReturnsEmptyLists(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestSaveableEntity>();

            var (toInsert, toUpdate) = await db.Saveable(new List<TestSaveableEntity>()).SplitAsync();

            Assert.Empty(toInsert);
            Assert.Empty(toUpdate);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Saveable_SplitAsync_AllNewEntities_ReturnsAllToInsert(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestSaveableEntity>();

            var entities = new List<TestSaveableEntity>
            {
                new() { Id = 1, Name = "new1", Score = 90 },
                new() { Id = 2, Name = "new2", Score = 80 }
            };

            var (toInsert, toUpdate) = await db.Saveable(entities).SplitAsync();

            Assert.Equal(2, toInsert.Count);
            Assert.Empty(toUpdate);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Saveable_SplitAsync_AllExistingEntities_ReturnsAllToUpdate(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestSaveableEntity>();

            // 插入初始数据
            await db.Insertable(new TestSaveableEntity { Id = 1, Name = "existing1", Score = 90 }).ExecuteAsync();
            await db.Insertable(new TestSaveableEntity { Id = 2, Name = "existing2", Score = 80 }).ExecuteAsync();

            var entities = new List<TestSaveableEntity>
            {
                new() { Id = 1, Name = "updated1", Score = 95 },
                new() { Id = 2, Name = "updated2", Score = 85 }
            };

            var (toInsert, toUpdate) = await db.Saveable(entities).SplitAsync();

            Assert.Empty(toInsert);
            Assert.Equal(2, toUpdate.Count);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Saveable_SplitAsync_WithWhereColumns_SplitsByCustomColumns(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestSaveableEntity>();

            // 插入初始数据
            await db.Insertable(new TestSaveableEntity { Id = 1, Name = "alice", Score = 90 }).ExecuteAsync();

            // 使用Name列作为匹配条件
            var entities = new List<TestSaveableEntity>
            {
                new() { Id = 99, Name = "alice", Score = 95 }, // 应该更新（Name匹配）
                new() { Id = 2, Name = "bob", Score = 80 } // 应该插入（Name不匹配）
            };

            var (toInsert, toUpdate) = await db.Saveable(entities)
                .WhereColumns("Name")
                .SplitAsync();

            Assert.Single(toInsert);
            Assert.Single(toUpdate);

            Assert.Contains(toInsert, e => e.Name == "bob");
            Assert.Contains(toUpdate, e => e.Name == "alice");
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    #endregion

    #region ExecuteAsync

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Saveable_ExecuteAsync_InsertsNewEntities(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestSaveableEntity>();

            var entity = new TestSaveableEntity { Id = 1, Name = "new_entity", Score = 90 };
            var affected = await db.Saveable(entity).ExecuteAsync();

            Assert.True(affected > 0);

            var result = await db.Queryable<TestSaveableEntity>().FirstAsync();
            Assert.NotNull(result);
            Assert.Equal("new_entity", result.Name);
            Assert.Equal(90, result.Score);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Saveable_ExecuteAsync_UpdatesExistingEntities(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestSaveableEntity>();

            // 插入初始数据
            await db.Insertable(new TestSaveableEntity { Id = 1, Name = "original", Score = 80 }).ExecuteAsync();

            // 更新实体
            var entity = new TestSaveableEntity { Id = 1, Name = "updated", Score = 95 };
            var affected = await db.Saveable(entity).ExecuteAsync();

            Assert.True(affected > 0);

            var result = await db.Queryable<TestSaveableEntity>().FirstAsync();
            Assert.NotNull(result);
            Assert.Equal("updated", result.Name);
            Assert.Equal(95, result.Score);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Saveable_ExecuteAsync_BulkUpsert_InsertsAndUpdates(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestSaveableEntity>();

            // 插入初始数据
            await db.Insertable(new TestSaveableEntity { Id = 1, Name = "alice", Score = 90 }).ExecuteAsync();
            await db.Insertable(new TestSaveableEntity { Id = 2, Name = "bob", Score = 80 }).ExecuteAsync();

            // 准备要保存的实体列表（包含已存在和不存在的）
            var entities = new List<TestSaveableEntity>
            {
                new() { Id = 1, Name = "alice_updated", Score = 95 }, // 更新
                new() { Id = 2, Name = "bob_updated", Score = 85 }, // 更新
                new() { Id = 3, Name = "charlie", Score = 70 }, // 插入
            };

            var affected = await db.Saveable(entities).ExecuteAsync();

            Assert.True(affected > 0);

            var results = await db.Queryable<TestSaveableEntity>().ToListAsync();
            Assert.Equal(3, results.Count);

            // 验证更新
            var alice = results.First(r => r.Id == 1);
            Assert.Equal("alice_updated", alice.Name);
            Assert.Equal(95, alice.Score);

            var bob = results.First(r => r.Id == 2);
            Assert.Equal("bob_updated", bob.Name);
            Assert.Equal(85, bob.Score);

            // 验证插入
            var charlie = results.First(r => r.Id == 3);
            Assert.Equal("charlie", charlie.Name);
            Assert.Equal(70, charlie.Score);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Saveable_ExecuteAsync_WithUpdateColumns_UpdatesOnlySpecifiedColumns(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestSaveableEntity>();

            // 插入初始数据
            await db.Insertable(new TestSaveableEntity { Id = 1, Name = "original", Score = 100 }).ExecuteAsync();

            // 只更新Score列
            var entity = new TestSaveableEntity { Id = 1, Name = "should_not_change", Score = 95 };
            var affected = await db.Saveable(entity)
                .UpdateColumns("Score")
                .ExecuteAsync();

            Assert.True(affected > 0);

            var result = await db.Queryable<TestSaveableEntity>().FirstAsync();
            Assert.NotNull(result);
            Assert.Equal("original", result.Name); // Name保持不变
            Assert.Equal(95, result.Score); // Score被更新
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Saveable_ExecuteAsync_WithIgnoreColumns_IgnoresSpecifiedColumns(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestSaveableNullableEntity>();

            await db.Insertable(new TestSaveableNullableEntity { Id = 1, Name = "original", Score = 100 }).ExecuteAsync();

            var entity = new TestSaveableNullableEntity { Id = 1, Name = "updated_name", Score = 0 };
            var affected = await db.Saveable(entity)
                .IgnoreColumns("Score")
                .ExecuteAsync();

            Assert.True(affected > 0);

            var result = await db.Queryable<TestSaveableNullableEntity>().FirstAsync();
            Assert.NotNull(result);
            Assert.Equal("updated_name", result.Name);
            Assert.Equal(100, result.Score);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    #endregion

    #region Saveable with As method (table name override)

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Saveable_As_UsesSpecifiedTableName(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestSaveableEntity>();

            var entity = new TestSaveableEntity { Id = 1, Name = "table_override", Score = 90 };
            var affected = await db.Saveable(entity)
                .As("TestSaveableEntity") // 使用实体的默认表名
                .ExecuteAsync();

            Assert.True(affected > 0);

            var result = await db.Queryable<TestSaveableEntity>().FirstAsync();
            Assert.NotNull(result);
            Assert.Equal("table_override", result.Name);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    #endregion

    #region Test Models

    [OrmTable(TableName = "TestSaveableEntity")]
    public class TestSaveableEntity
    {
        [OrmColumn(IsPrimaryKey = true)]
        public int Id { get; set; }

        public string? Name { get; set; }

        public int Score { get; set; }
    }

    #endregion
}