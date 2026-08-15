using Xunit;

using DatabaseType = TORM.DatabaseType;

namespace ThingsGatewayRuntime.Test.OrmTest;

public class OrmDeletableExecutionTests : OrmTestBase
{
    #region ExecuteAsync

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Deletable_ExecuteAsync_DeletesSingleEntityByPrimaryKey(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var user = CreateTestUser();
            await db.Insertable(user).ExecuteAsync();

            var affected = await db.Deletable(user).ExecuteAsync();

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
    public async Task Deletable_ExecuteAsync_DeletesMultipleEntities(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = CreateTestUsers();
            await db.InsertableRange(users).ExecuteAsync();

            var affected = await db.DeletableRange(users).ExecuteAsync();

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
    public async Task Deletable_ExecuteAsync_WithWhereCondition_DeletesMatchingEntities(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = CreateTestUsers();
            await db.InsertableRange(users).ExecuteAsync();

            var affected = await db.Deletable<TestUser>()
                .Where(x => x.Age > 30)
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
    public async Task Deletable_ExecuteAsync_WithStringWhereCondition_DeletesMatchingEntities(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = CreateTestUsers();
            await db.InsertableRange(users).ExecuteAsync();

            var ageColumn = db.DbProvider.QuoteName("Age");
            var affected = await db.Deletable<TestUser>()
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
    public async Task Deletable_ExecuteAsync_NoCondition_DeletesAllEntities(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = CreateTestUsers();
            await db.InsertableRange(users).ExecuteAsync();

            var affected = await db.Deletable<TestUser>().ExecuteAsync();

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
    public async Task Deletable_ExecuteAsync_NoMatchingEntities_ReturnsZero(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = CreateTestUsers();
            await db.InsertableRange(users).ExecuteAsync();

            var affected = await db.Deletable<TestUser>()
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
    public async Task Deletable_In_DeletesEntitiesByPrimaryKeyValues(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = CreateTestUsers();
            await db.InsertableRange(users).ExecuteAsync();

            var affected = await db.Deletable<TestUser>()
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
    public async Task Deletable_In_EmptyValues_ReturnsZero(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = CreateTestUsers();
            await db.InsertableRange(users).ExecuteAsync();

            var affected = await db.Deletable<TestUser>()
                .In(Array.Empty<int>())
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

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Deletable_In_NonExistingValues_ReturnsZero(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = CreateTestUsers();
            await db.InsertableRange(users).ExecuteAsync();

            var affected = await db.Deletable<TestUser>()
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

    #region Deletable with As method (table name override)

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Deletable_As_UsesSpecifiedTableName(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var user = CreateTestUser();
            await db.Insertable(user).ExecuteAsync();

            var affected = await db.Deletable<TestUser>()
                .As("test_user")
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

    #region Deletable with Empty List

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Deletable_ExecuteAsync_EmptyList_ReturnsZero(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var affected = await db.Deletable<TestUser>()
                .Where(x => x.Id > 100)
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
