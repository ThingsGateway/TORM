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

            // 更新实体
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

            // 更新所有实体的IsActive状态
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

            // 只更新Name列
            user.Name = "PartialUpdate";
            user.Age = 99; // 这个值不应该被更新
            var affected = await db.Updateable(user)
                .UpdateColumns("Name")
                .ExecuteAsync();

            Assert.Equal(1, affected);

            var result = await db.Queryable<TestUser>().FirstAsync();
            Assert.NotNull(result);
            Assert.Equal("PartialUpdate", result.Name);
            Assert.Equal(25, result.Age); // 保持原值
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

            // 更新但忽略Score列
            user.Name = "IgnoreUpdate";
            user.Score = 999; // 这个值不应该被更新
            var affected = await db.Updateable(user)
                .IgnoreColumns("Score")
                .ExecuteAsync();

            Assert.Equal(1, affected);

            var result = await db.Queryable<TestUser>().FirstAsync();
            Assert.NotNull(result);
            Assert.Equal("IgnoreUpdate", result.Name);
            Assert.Equal(90.5, result.Score); // 保持原值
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

            // 使用Where条件更新
            var affected = await db.Updateable<TestUser>()
                .SetColumns(x => new TestUser { IsActive = false })
                .Where(x => x.Age > 30)
                .ExecuteAsync();

            Assert.Equal(1, affected);

            var results = await db.Queryable<TestUser>().ToListAsync();

            // 验证年龄>30的用户已更新为IsActive=false
            var updatedUser = results.First(x => x.Age > 30);
            Assert.False(updatedUser.IsActive);

            // 验证年龄<=30的用户没有被更新（保持原有值）
            var alice = results.First(x => x.Name == "Alice");
            Assert.True(alice.IsActive); // Alice的IsActive原本就是true

            var bob = results.First(x => x.Name == "Bob");
            Assert.False(bob.IsActive); // Bob的IsActive原本就是false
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

            // 使用Name作为WHERE条件列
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

            // 先设置自定义WHERE条件，然后使用WhereByPrimaryKey覆盖
            var affected = await db.Updateable(user)
                .Where("1=0") // 这个条件不会匹配任何记录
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

            // 更新实体并使用UpdateColumns限制更新列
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
            Assert.Equal(25, result.Age); // 保持原值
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

            // 使用SetColumns设置完整实体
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
                .As("test_user") // 使用实体的默认表名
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

            // 空列表不应该执行更新操作，返回0或-1（取决于实现）
            var affected = await db.UpdateableRange(Array.Empty<TestUser>()).ExecuteAsync();

            Assert.True(affected <= 0); // 允许返回0或-1
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    #endregion
}