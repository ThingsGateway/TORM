using Xunit;
using DatabaseType = TORM.DatabaseType;

namespace ThingsGatewayRuntime.Test.OrmTest;

public class OrmDeleteableExecutionTests : OrmTestBase
{
    #region ExecuteAsync

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Deleteable_ExecuteAsync_DeletesSingleEntityByPrimaryKey(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var user = CreateTestUser();
            await db.Insertable(user).ExecuteAsync();

            var affected = await db.Deleteable(user).ExecuteAsync();

            Assert.Equal(1, affected);

            var count = await db.Queryable<TestUser>().CountAsync();
            Assert.Equal(0, count);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Deleteable_ExecuteAsync_DeletesMultipleEntities(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = CreateTestUsers();
            await db.InsertableRange(users).ExecuteAsync();

            var affected = await db.DeleteableRange(users).ExecuteAsync();

            Assert.Equal(3, affected);

            var count = await db.Queryable<TestUser>().CountAsync();
            Assert.Equal(0, count);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Deleteable_ExecuteAsync_WithWhereCondition_DeletesMatchingEntities(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = CreateTestUsers();
            await db.InsertableRange(users).ExecuteAsync();

            var affected = await db.Deleteable<TestUser>()
                .Where(x => x.Age > 30)
                .ExecuteAsync();

            Assert.Equal(1, affected);

            var results = await db.Queryable<TestUser>().ToListAsync();
            Assert.Equal(2, results.Count);
            Assert.All(results, result => Assert.True(result.Age <= 30));
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Deleteable_ExecuteAsync_WithStringWhereCondition_DeletesMatchingEntities(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = CreateTestUsers();
            await db.InsertableRange(users).ExecuteAsync();

            var ageColumn = db.DbProvider.QuoteName("Age");
            var affected = await db.Deleteable<TestUser>()
                .Where($"{ageColumn} > @age", ("@age", 30))
                .ExecuteAsync();

            Assert.Equal(1, affected);

            var results = await db.Queryable<TestUser>().ToListAsync();
            Assert.Equal(2, results.Count);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Deleteable_ExecuteAsync_NoCondition_DeletesAllEntities(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = CreateTestUsers();
            await db.InsertableRange(users).ExecuteAsync();

            var affected = await db.Deleteable<TestUser>().ExecuteAsync();

            Assert.Equal(3, affected);

            var count = await db.Queryable<TestUser>().CountAsync();
            Assert.Equal(0, count);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Deleteable_ExecuteAsync_NoMatchingEntities_ReturnsZero(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = CreateTestUsers();
            await db.InsertableRange(users).ExecuteAsync();

            var affected = await db.Deleteable<TestUser>()
                .Where(x => x.Id > 100)
                .ExecuteAsync();

            Assert.Equal(0, affected);

            var count = await db.Queryable<TestUser>().CountAsync();
            Assert.Equal(3, count);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    #endregion

    #region In method

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Deleteable_In_DeletesEntitiesByPrimaryKeyValues(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = CreateTestUsers();
            await db.InsertableRange(users).ExecuteAsync();

            var affected = await db.Deleteable<TestUser>()
                .In(1, 2)
                .ExecuteAsync();

            Assert.Equal(2, affected);

            var results = await db.Queryable<TestUser>().ToListAsync();
            Assert.Single(results);
            Assert.Equal(3, results[0].Id);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Deleteable_In_EmptyValues_ReturnsZero(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();


            var users = CreateTestUsers();
            await db.InsertableRange(users).ExecuteAsync();
            var affected = await db.DeleteableRange<TestUser>(users)
                .ExecuteAsync();

            Assert.Equal(3, affected);

            var count = await db.Queryable<TestUser>().CountAsync();
            Assert.Equal(0, count);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Deleteable_In_NonExistingValues_ReturnsZero(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = CreateTestUsers();
            await db.InsertableRange(users).ExecuteAsync();

            var affected = await db.Deleteable<TestUser>()
                .In(100, 200)
                .ExecuteAsync();

            Assert.Equal(0, affected);

            var count = await db.Queryable<TestUser>().CountAsync();
            Assert.Equal(3, count);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    #endregion

    #region Deleteable with As method (table name override)

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Deleteable_As_UsesSpecifiedTableName(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var user = CreateTestUser();
            await db.Insertable(user).ExecuteAsync();

            var affected = await db.Deleteable<TestUser>()
                .As("test_user") // 使用实体的默认表名
                .Where(x => x.Id == 1)
                .ExecuteAsync();

            Assert.Equal(1, affected);

            var count = await db.Queryable<TestUser>().CountAsync();
            Assert.Equal(0, count);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    #endregion

    #region Deleteable with Empty List

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Deleteable_ExecuteAsync_EmptyList_ReturnsZero(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            // 空列表不应该执行删除操作，返回0
            var affected = await db.Deleteable<TestUser>()
                .Where(x => x.Id > 100) // 永远不会匹配的条件
                .ExecuteAsync();

            Assert.Equal(0, affected);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    #endregion
}