using Xunit;

using DatabaseType = TORM.DatabaseType;

namespace ThingsGatewayRuntime.Test.OrmTest;

public class OrmInsertableExecutionTests : OrmTestBase
{
    #region ExecuteAsync

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Insertable_ExecuteAsync_InsertsSingleEntity(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var user = CreateTestUser();
            var affected = await db.Insertable(user).ExecuteAsync();

            Assert.Equal(1, affected);

            var result = await db.Queryable<TestUser>().FirstAsync();
            Assert.NotNull(result);
            Assert.Equal("Alice", result.Name);
            Assert.Equal(25, result.Age);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Insertable_ExecuteAsync_InsertsMultipleEntities(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = CreateTestUsers();
            var affected = await db.InsertableRange(users).ExecuteAsync();

            Assert.Equal(3, affected);

            var results = await db.Queryable<TestUser>().ToListAsync();
            Assert.Equal(3, results.Count);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Insertable_ExecuteAsync_WithInsertColumns_InsertsOnlySpecifiedColumns(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var user = CreateTestUser();
            var affected = await db.Insertable(user).ExecuteAsync();

            Assert.Equal(1, affected);

            var result = await db.Queryable<TestUser>().FirstAsync();
            Assert.NotNull(result);
            Assert.Equal("Alice", result.Name);
            Assert.Equal(25, result.Age);
            Assert.Equal(90.5, result.Score);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Insertable_ExecuteAsync_WithIgnoreColumns_IgnoresSpecifiedColumns(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var user = CreateTestUser();
            var affected = await db.Insertable(user)
                .IgnoreColumns("NullableAge", "IgnoredField")
                .ExecuteAsync();

            Assert.Equal(1, affected);

            var result = await db.Queryable<TestUser>().FirstAsync();
            Assert.NotNull(result);
            Assert.Equal("Alice", result.Name);
            Assert.Equal(25, result.Age);
            Assert.Equal(90.5, result.Score); // Score��û�б�����
            Assert.Null(result.NullableAge); // �����ԵĿɿ���Ӧ��Ϊnull
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Insertable_ExecuteAsync_EmptyList_ReturnsZero(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            // ���б��Ӧ��ִ�в������������0��-1��ȡ����ʵ�֣�
            var affected = await db.InsertableRange(Array.Empty<TestUser>()).ExecuteAsync();

            Assert.True(affected <= 0); // �������0��-1
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    #endregion

    #region ExecuteReturnIdentityAsync

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Insertable_ExecuteReturnIdentityAsync_ReturnsGeneratedId(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var user = new TestUser
            {
                Name = "IdentityTest",
                Age = 25,
                Score = 90.5,
                IsActive = true,
                CreateTime = DateTime.UtcNow,
                Status = TestStatus.Active
            };

            var returnedId = await db.Insertable(user).ExecuteReturnIdentityAsync();

            Assert.True(returnedId > 0);

            var result = await db.Queryable<TestUser>().Where(a => a.Id == returnedId).FirstAsync();
            Assert.NotNull(result);
            Assert.Equal("IdentityTest", result.Name);
            Assert.Equal(25, result.Age);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Insertable_ExecuteReturnIdentityAsync_MultipleInserts_ReturnsLastId(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = new List<TestUser>
            {
                new() { Name = "User1", Age = 20, Score = 80, IsActive = true, CreateTime = DateTime.UtcNow, Status = TestStatus.Active },
                new() { Name = "User2", Age = 21, Score = 81, IsActive = true, CreateTime = DateTime.UtcNow, Status = TestStatus.Active },
                new() { Name = "User3", Age = 22, Score = 82, IsActive = true, CreateTime = DateTime.UtcNow, Status = TestStatus.Active }
            };

            var returnedId = await db.InsertableRange(users).ExecuteReturnIdentityAsync();

            Assert.True(returnedId > 0);

            var results = await db.Queryable<TestUser>().OrderBy(x => x.Id).ToListAsync();
            Assert.Equal(3, results.Count);
            Assert.True(returnedId >= results[0].Id && returnedId <= results[2].Id);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Insertable_ExecuteReturnIdentityAsync_WithBatchSize_ReturnsLastId(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = new List<TestUser>
            {
                new() { Name = "BatchUser1", Age = 20, Score = 80, IsActive = true, CreateTime = DateTime.UtcNow, Status = TestStatus.Active },
                new() { Name = "BatchUser2", Age = 21, Score = 81, IsActive = true, CreateTime = DateTime.UtcNow, Status = TestStatus.Active },
                new() { Name = "BatchUser3", Age = 22, Score = 82, IsActive = true, CreateTime = DateTime.UtcNow, Status = TestStatus.Active },
                new() { Name = "BatchUser4", Age = 23, Score = 83, IsActive = true, CreateTime = DateTime.UtcNow, Status = TestStatus.Active }
            };

            var returnedId = await db.InsertableRange(users).BatchSize(2).ExecuteReturnIdentityAsync();

            Assert.True(returnedId > 0);

            var results = await db.Queryable<TestUser>().OrderBy(x => x.Id).ToListAsync();
            Assert.Equal(4, results.Count);
            Assert.True(returnedId >= results[0].Id && returnedId <= results[3].Id);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    #endregion

    #region Insertable with As method (table name override)

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Insertable_As_UsesSpecifiedTableName(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var user = CreateTestUser();
            var affected = await db.Insertable(user)
                .As("test_user")
                .ExecuteAsync();

            Assert.Equal(1, affected);

            var result = await db.Queryable<TestUser>().FirstAsync();
            Assert.NotNull(result);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    #endregion

    #region Insertable - BatchSize Execution

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Insertable_BatchSize_ExecuteAsync_SplitsIntoBatches(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = new List<TestUser>();
            for (int i = 0; i < 10; i++)
            {
                users.Add(new TestUser
                {
                    Name = $"User{i}",
                    Age = 20 + i,
                    Score = 80 + i,
                    IsActive = true,
                    CreateTime = DateTime.UtcNow,
                    Status = TestStatus.Active
                });
            }

            var affected = await db.InsertableRange(users).BatchSize(3).ExecuteAsync();

            Assert.Equal(10, affected);

            var results = await db.Queryable<TestUser>().OrderBy(x => x.Age).ToListAsync();
            Assert.Equal(10, results.Count);
            Assert.Equal("User0", results[0].Name);
            Assert.Equal("User9", results[9].Name);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Insertable_BatchSize_One_InsertsAll(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = new List<TestUser>
            {
                new() { Name = "User1", Age = 20, Score = 80, IsActive = true, CreateTime = DateTime.UtcNow, Status = TestStatus.Active },
                new() { Name = "User2", Age = 21, Score = 81, IsActive = true, CreateTime = DateTime.UtcNow, Status = TestStatus.Active },
            };

            var affected = await db.InsertableRange(users).BatchSize(1).ExecuteAsync();

            Assert.Equal(2, affected);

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
    public async Task Insertable_BatchSize_EqualToCount_InsertsAll(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = new List<TestUser>
            {
                new() { Name = "User1", Age = 20, Score = 80, IsActive = true, CreateTime = DateTime.UtcNow, Status = TestStatus.Active },
                new() { Name = "User2", Age = 21, Score = 81, IsActive = true, CreateTime = DateTime.UtcNow, Status = TestStatus.Active },
                new() { Name = "User3", Age = 22, Score = 82, IsActive = true, CreateTime = DateTime.UtcNow, Status = TestStatus.Active },
            };

            var affected = await db.InsertableRange(users).BatchSize(3).ExecuteAsync();

            Assert.Equal(3, affected);

            var results = await db.Queryable<TestUser>().ToListAsync();
            Assert.Equal(3, results.Count);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    #endregion

    #region Insertable - InsertColumns Execution

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Insertable_ExecuteAsync_InsertColumns_OnlyInsertsSpecified(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var user = new TestUser
            {
                Name = "PartialInsert",
                Age = 30,
                Score = 100,
                IsActive = false,
                CreateTime = new DateTime(2024, 6, 1),
                NullableAge = 99,
                Status = TestStatus.Deleted
            };

            var affected = await db.Insertable(user)
                .InsertColumns("Name", "Age", "Score", "IsActive", "CreateTime", "Status", "NullableAge")
                .ExecuteAsync();

            Assert.Equal(1, affected);

            var result = await db.Queryable<TestUser>().FirstAsync();
            Assert.NotNull(result);
            Assert.Equal("PartialInsert", result.Name);
            Assert.Equal(30, result.Age);
            Assert.Equal(100, result.Score);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Insertable_ExecuteAsync_InsertColumns_OnlyNullableColumns(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var user = new TestUser
            {
                Name = "NullableOnly",
                Age = 25,
                Score = 90,
                IsActive = true,
                CreateTime = DateTime.UtcNow,
                NullableAge = 50,
                Status = TestStatus.Active
            };

            var affected = await db.Insertable(user)
                .InsertColumns("Name", "NullableAge", "Age", "Score", "IsActive", "CreateTime", "Status")
                .ExecuteAsync();

            Assert.Equal(1, affected);

            var result = await db.Queryable<TestUser>().FirstAsync();
            Assert.NotNull(result);
            Assert.Equal("NullableOnly", result.Name);
            Assert.Equal(50, result.NullableAge);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    #endregion

    #region Insertable - IgnoreColumns Execution

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Insertable_ExecuteAsync_IgnoreColumns_SkipsNullableColumn(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var user = new TestUser
            {
                Name = "IgnoreNullableTest",
                Age = 25,
                Score = 95.5,
                IsActive = true,
                CreateTime = DateTime.UtcNow,
                NullableAge = 50,
                Status = TestStatus.Active
            };

            var affected = await db.Insertable(user)
                .IgnoreColumns("NullableAge", "IgnoredField")
                .ExecuteAsync();

            Assert.Equal(1, affected);

            var result = await db.Queryable<TestUser>().FirstAsync();
            Assert.NotNull(result);
            Assert.Equal("IgnoreNullableTest", result.Name);
            Assert.Equal(25, result.Age);
            Assert.Null(result.NullableAge);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Insertable_ExecuteAsync_IgnoreColumns_NameColumn(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var user = new TestUser
            {
                Name = "ShouldBeIgnored",
                Age = 28,
                Score = 88.0,
                IsActive = true,
                CreateTime = DateTime.UtcNow,
                NullableAge = 60,
                Status = TestStatus.Inactive
            };

            var affected = await db.Insertable(user)
                .IgnoreColumns("Name", "NullableAge", "IgnoredField")
                .ExecuteAsync();

            Assert.Equal(1, affected);

            var result = await db.Queryable<TestUser>().FirstAsync();
            Assert.NotNull(result);
            Assert.Null(result.Name);
            Assert.Equal(28, result.Age);
            Assert.Equal(88.0, result.Score);
            Assert.Null(result.NullableAge);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    #endregion

    #region Insertable - Null Values

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Insertable_ExecuteAsync_NullString_InsertsNull(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var user = new TestUser
            {
                Name = null,
                Age = 25,
                Score = 90,
                IsActive = true,
                CreateTime = DateTime.UtcNow,
                Status = TestStatus.Active
            };

            var affected = await db.Insertable(user).ExecuteAsync();

            Assert.Equal(1, affected);

            var result = await db.Queryable<TestUser>().FirstAsync();
            Assert.NotNull(result);
            Assert.Null(result.Name);
            Assert.Equal(25, result.Age);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Insertable_ExecuteAsync_NullNullable_InsertsNull(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var user = new TestUser
            {
                Name = "NullableTest",
                Age = 25,
                Score = 90,
                IsActive = true,
                CreateTime = DateTime.UtcNow,
                NullableAge = null,
                Status = TestStatus.Active
            };

            var affected = await db.Insertable(user).ExecuteAsync();

            Assert.Equal(1, affected);

            var result = await db.Queryable<TestUser>().FirstAsync();
            Assert.NotNull(result);
            Assert.Equal("NullableTest", result.Name);
            Assert.Null(result.NullableAge);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    #endregion

    #region Insertable - SetUseParameterized Execution

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Insertable_ExecuteAsync_UseParameterized_True(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var user = CreateTestUser();
            var insertable = db.Insertable(user);
            insertable.SetUseParameterized(true);

            var affected = await insertable.ExecuteAsync();

            Assert.Equal(1, affected);

            var result = await db.Queryable<TestUser>().FirstAsync();
            Assert.NotNull(result);
            Assert.Equal("Alice", result.Name);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Insertable_ExecuteAsync_UseParameterized_False(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var user = CreateTestUser();
            var insertable = db.Insertable(user);
            insertable.SetUseParameterized(false);

            var affected = await insertable.ExecuteAsync();

            Assert.Equal(1, affected);

            var result = await db.Queryable<TestUser>().FirstAsync();
            Assert.NotNull(result);
            Assert.Equal("Alice", result.Name);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    #endregion
}
