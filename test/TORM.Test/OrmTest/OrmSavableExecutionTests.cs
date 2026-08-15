using Xunit;

using DatabaseType = TORM.DatabaseType;

namespace ThingsGatewayRuntime.Test.OrmTest;

public class OrmSavableExecutionTests : OrmTestBase
{
    #region SplitAsync

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Savable_SplitAsync_SplitsEntitiesCorrectly(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestSavableEntity>();

            // 插入一些初始数据
            await db.Insertable(new TestSavableEntity { Id = 1, Name = "alice", Score = 90 }).ExecuteAsync();
            await db.Insertable(new TestSavableEntity { Id = 2, Name = "bob", Score = 80 }).ExecuteAsync();

            // 准备要保存的实体列表（包含已存在和不存在的）
            var entities = new List<TestSavableEntity>
            {
                new() { Id = 1, Name = "alice_updated", Score = 95 }, // 已存在，应该更新
                new() { Id = 2, Name = "bob_updated", Score = 85 }, // 已存在，应该更新
                new() { Id = 3, Name = "charlie", Score = 70 }, // 不存在，应该插入
                new() { Id = 4, Name = "david", Score = 60 }, // 不存在，应该插入
            };

            var (toInsert, toUpdate) = await db.Savable(entities).SplitAsync();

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
    public async Task Savable_SplitAsync_EmptyList_ReturnsEmptyLists(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestSavableEntity>();

            var (toInsert, toUpdate) = await db.Savable(new List<TestSavableEntity>()).SplitAsync();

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
    public async Task Savable_SplitAsync_AllNewEntities_ReturnsAllToInsert(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestSavableEntity>();

            var entities = new List<TestSavableEntity>
            {
                new() { Id = 1, Name = "new1", Score = 90 },
                new() { Id = 2, Name = "new2", Score = 80 }
            };

            var (toInsert, toUpdate) = await db.Savable(entities).SplitAsync();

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
    public async Task Savable_SplitAsync_AllExistingEntities_ReturnsAllToUpdate(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestSavableEntity>();

            // 插入初始数据
            await db.Insertable(new TestSavableEntity { Id = 1, Name = "existing1", Score = 90 }).ExecuteAsync();
            await db.Insertable(new TestSavableEntity { Id = 2, Name = "existing2", Score = 80 }).ExecuteAsync();

            var entities = new List<TestSavableEntity>
            {
                new() { Id = 1, Name = "updated1", Score = 95 },
                new() { Id = 2, Name = "updated2", Score = 85 }
            };

            var (toInsert, toUpdate) = await db.Savable(entities).SplitAsync();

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
    public async Task Savable_SplitAsync_WithWhereColumns_SplitsByCustomColumns(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestSavableEntity>();

            // 插入初始数据
            await db.Insertable(new TestSavableEntity { Id = 1, Name = "alice", Score = 90 }).ExecuteAsync();

            // 使用Name列作为匹配条件
            var entities = new List<TestSavableEntity>
            {
                new() { Id = 99, Name = "alice", Score = 95 }, // 应该更新（Name匹配）
                new() { Id = 2, Name = "bob", Score = 80 } // 应该插入（Name不匹配）
            };

            var (toInsert, toUpdate) = await db.Savable(entities)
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
    public async Task Savable_ExecuteAsync_InsertsNewEntities(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestSavableEntity>();

            var entity = new TestSavableEntity { Id = 1, Name = "new_entity", Score = 90 };
            var affected = await db.Savable(entity).ExecuteAsync();

            Assert.True(affected > 0);

            var result = await db.Queryable<TestSavableEntity>().FirstAsync();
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
    public async Task Savable_ExecuteAsync_UpdatesExistingEntities(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestSavableEntity>();

            // 插入初始数据
            await db.Insertable(new TestSavableEntity { Id = 1, Name = "original", Score = 80 }).ExecuteAsync();

            // 更新实体
            var entity = new TestSavableEntity { Id = 1, Name = "updated", Score = 95 };
            var affected = await db.Savable(entity).ExecuteAsync();

            Assert.True(affected > 0);

            var result = await db.Queryable<TestSavableEntity>().FirstAsync();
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
    public async Task Savable_ExecuteAsync_BulkUpsert_InsertsAndUpdates(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestSavableEntity>();

            // 插入初始数据
            await db.Insertable(new TestSavableEntity { Id = 1, Name = "alice", Score = 90 }).ExecuteAsync();
            await db.Insertable(new TestSavableEntity { Id = 2, Name = "bob", Score = 80 }).ExecuteAsync();

            // 准备要保存的实体列表（包含已存在和不存在的）
            var entities = new List<TestSavableEntity>
            {
                new() { Id = 1, Name = "alice_updated", Score = 95 }, // 更新
                new() { Id = 2, Name = "bob_updated", Score = 85 }, // 更新
                new() { Id = 3, Name = "charlie", Score = 70 }, // 插入
            };

            var affected = await db.Savable(entities).ExecuteAsync();

            Assert.True(affected > 0);

            var results = await db.Queryable<TestSavableEntity>().ToListAsync();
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
    public async Task Savable_ExecuteAsync_WithUpdateColumns_UpdatesOnlySpecifiedColumns(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestSavableEntity>();

            // 插入初始数据
            await db.Insertable(new TestSavableEntity { Id = 1, Name = "original", Score = 100 }).ExecuteAsync();

            // 只更新Score列
            var entity = new TestSavableEntity { Id = 1, Name = "should_not_change", Score = 95 };
            var affected = await db.Savable(entity)
                .UpdateColumns("Score")
                .ExecuteAsync();

            Assert.True(affected > 0);

            var result = await db.Queryable<TestSavableEntity>().FirstAsync();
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
    public async Task Savable_ExecuteAsync_WithIgnoreColumns_IgnoresSpecifiedColumns(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestSavableNullableEntity>();

            await db.Insertable(new TestSavableNullableEntity { Id = 1, Name = "original", Score = 100 }).ExecuteAsync();

            var entity = new TestSavableNullableEntity { Id = 1, Name = "updated_name", Score = 0 };
            var affected = await db.Savable(entity)
                .IgnoreColumns("Score")
                .ExecuteAsync();

            Assert.True(affected > 0);

            var result = await db.Queryable<TestSavableNullableEntity>().FirstAsync();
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

    #region Savable with As method (table name override)

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Savable_As_UsesSpecifiedTableName(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestSavableEntity>();

            var entity = new TestSavableEntity { Id = 1, Name = "table_override", Score = 90 };
            var affected = await db.Savable(entity)
                .As("TestSavableEntity") // 使用实体的默认表名
                .ExecuteAsync();

            Assert.True(affected > 0);

            var result = await db.Queryable<TestSavableEntity>().FirstAsync();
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

    [OrmTable(TableName = "TestSavableEntity")]
    public class TestSavableEntity
    {
        [OrmColumn(IsPrimaryKey = true)]
        public int Id { get; set; }

        public string? Name { get; set; }

        public int Score { get; set; }
    }

    #endregion
}