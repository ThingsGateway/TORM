using Xunit;
using DatabaseType = TORM.DatabaseType;

namespace ThingsGatewayRuntime.Test.OrmTest;

public class OrmUpdateableExecutionTests : OrmTestBase
{
    #region ExecuteAsync

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Updateable_ExecuteAsync_UpdatesSingleEntityByPrimaryKey(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var user = CreateTestUser();
            await db.Insertable(user).ExecuteAsync();

            user.Name = "UpdatedAlice";
            user.Age = 26;
            var affected = await db.Updateable(user).ExecuteAsync();

            Assert.Equal(1, affected);

            var result = await db.Queryable<TestUser>().FirstAsync();
            Assert.NotNull(result);
            Assert.Equal("UpdatedAlice", result.Name);
            Assert.Equal(26, result.Age);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Updateable_ExecuteAsync_UpdatesMultipleEntities(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = CreateTestUsers();
            await db.InsertableRange(users).ExecuteAsync();

            foreach (var user in users)
            {
                user.IsActive = false;
            }

            var affected = await db.UpdateableRange(users).ExecuteAsync();

            Assert.Equal(3, affected);

            var results = await db.Queryable<TestUser>().ToListAsync();
            Assert.All(results, result => Assert.False(result.IsActive));
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Updateable_ExecuteAsync_WithUpdateColumns_UpdatesOnlySpecifiedColumns(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var user = CreateTestUser();
            await db.Insertable(user).ExecuteAsync();

            user.Name = "PartialUpdate";
            user.Age = 99;
            var affected = await db.Updateable(user)
                .UpdateColumns("Name")
                .ExecuteAsync();

            Assert.Equal(1, affected);

            var result = await db.Queryable<TestUser>().FirstAsync();
            Assert.NotNull(result);
            Assert.Equal("PartialUpdate", result.Name);
            Assert.Equal(25, result.Age);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Updateable_ExecuteAsync_WithIgnoreColumns_IgnoresSpecifiedColumns(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var user = CreateTestUser();
            await db.Insertable(user).ExecuteAsync();

            user.Name = "IgnoreUpdate";
            user.Score = 999;
            var affected = await db.Updateable(user)
                .IgnoreColumns("Score")
                .ExecuteAsync();

            Assert.Equal(1, affected);

            var result = await db.Queryable<TestUser>().FirstAsync();
            Assert.NotNull(result);
            Assert.Equal("IgnoreUpdate", result.Name);
            Assert.Equal(90.5, result.Score);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Updateable_ExecuteAsync_WithWhereCondition_UpdatesMatchingEntities(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = CreateTestUsers();
            await db.InsertableRange(users).ExecuteAsync();

            var affected = await db.Updateable<TestUser>()
                .SetColumns(x => new TestUser { IsActive = false })
                .Where(x => x.Age > 30)
                .ExecuteAsync();

            Assert.Equal(1, affected);

            var results = await db.Queryable<TestUser>().ToListAsync();

            var updatedUser = results.First(x => x.Age > 30);
            Assert.False(updatedUser.IsActive);

            var alice = results.First(x => x.Name == "Alice");
            Assert.True(alice.IsActive);

            var bob = results.First(x => x.Name == "Bob");
            Assert.False(bob.IsActive);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Updateable_ExecuteAsync_WithWhereColumns_UsesCustomWhereColumns(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var user = CreateTestUser();
            await db.Insertable(user).ExecuteAsync();

            var newUser = new TestUser { Name = "Alice", Age = 30 };
            var affected = await db.Updateable(newUser)
                .WhereColumns("Name")
                .ExecuteAsync();

            Assert.Equal(1, affected);

            var result = await db.Queryable<TestUser>().FirstAsync();
            Assert.NotNull(result);
            Assert.Equal(30, result.Age);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Updateable_ExecuteAsync_WithWhereByPrimaryKey_OverridesCustomWhere(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var user = CreateTestUser();
            await db.Insertable(user).ExecuteAsync();

            var affected = await db.Updateable(user)
                .Where("1=0")
                .WhereByPrimaryKey()
                .ExecuteAsync();

            Assert.Equal(1, affected);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    #endregion

    #region SetColumns

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Updateable_SetColumns_WithAnonymousType_UpdatesSpecifiedColumns(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var user = CreateTestUser();
            await db.Insertable(user).ExecuteAsync();

            user.Name = "SetColumnsTest";
            user.Score = 95.5;

            var affected = await db.Updateable(user)
                .UpdateColumns("Name", "Score")
                .ExecuteAsync();

            Assert.Equal(1, affected);

            var result = await db.Queryable<TestUser>().FirstAsync();
            Assert.NotNull(result);
            Assert.Equal("SetColumnsTest", result.Name);
            Assert.Equal(95.5, result.Score);
            Assert.Equal(25, result.Age);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Updateable_SetColumns_WithEntityType_UpdatesAllColumnsExceptPrimaryKey(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var user = CreateTestUser();
            await db.Insertable(user).ExecuteAsync();

            var affected = await db.Updateable<TestUser>()
                .SetColumns(x => new TestUser { Name = "FullUpdate", Age = 30, Score = 85.0 })
                .Where(x => x.Id == 1)
                .ExecuteAsync();

            Assert.Equal(1, affected);

            var result = await db.Queryable<TestUser>().FirstAsync();
            Assert.NotNull(result);
            Assert.Equal("FullUpdate", result.Name);
            Assert.Equal(30, result.Age);
            Assert.Equal(85.0, result.Score);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    #endregion

    #region Updateable with As method (table name override)

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Updateable_As_UsesSpecifiedTableName(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var user = CreateTestUser();
            await db.Insertable(user).ExecuteAsync();

            user.Name = "TableNameOverride";
            var affected = await db.Updateable(user)
                .As("test_user")
                .ExecuteAsync();

            Assert.Equal(1, affected);

            var result = await db.Queryable<TestUser>().FirstAsync();
            Assert.NotNull(result);
            Assert.Equal("TableNameOverride", result.Name);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    #endregion

    #region Updateable with Empty List

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Updateable_ExecuteAsync_EmptyList_ReturnsZero(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var affected = await db.UpdateableRange(Array.Empty<TestUser>()).ExecuteAsync();

            Assert.True(affected <= 0);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    #endregion
}
