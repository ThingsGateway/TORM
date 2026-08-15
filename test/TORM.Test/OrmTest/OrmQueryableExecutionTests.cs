using Xunit;

using DatabaseType = TORM.DatabaseType;

namespace ThingsGatewayRuntime.Test.OrmTest;

public class OrmQueryableExecutionTests : OrmTestBase
{
    #region ToListAsync

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Queryable_ToListAsync_ReturnsAllEntities(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = CreateTestUsers();
            await db.InsertableRange(users).ExecuteAsync();

            var results = await db.Queryable<TestUser>().ToListAsync();

            Assert.Equal(3, results.Count);
            Assert.All(results, result => Assert.NotNull(result));
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Queryable_ToListAsync_WithWhereCondition_ReturnsFilteredEntities(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = CreateTestUsers();
            await db.InsertableRange(users).ExecuteAsync();

            var results = await db.Queryable<TestUser>()
                .Where(x => x.Age > 30)
                .ToListAsync();

            Assert.Single(results);
            Assert.Equal(35, results[0].Age);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Queryable_ToListAsync_EmptyTable_ReturnsEmptyList(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var results = await db.Queryable<TestUser>().ToListAsync();

            Assert.Empty(results);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    #endregion

    #region ToHashSetAsync

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Queryable_ToHashSetAsync_ReturnsAllEntities(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = CreateTestUsers();
            await db.InsertableRange(users).ExecuteAsync();

            var results = await db.Queryable<TestUser>().ToHashSetAsync();

            Assert.Equal(3, results.Count);
            Assert.All(results, result => Assert.NotNull(result));
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Queryable_ToHashSetAsync_WithWhereCondition_ReturnsFilteredEntities(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = CreateTestUsers();
            await db.InsertableRange(users).ExecuteAsync();

            var results = await db.Queryable<TestUser>()
                .Where(x => x.Age > 30)
                .ToHashSetAsync();

            Assert.Single(results);
            Assert.Equal(35, results.First().Age);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Queryable_ToHashSetAsync_EmptyTable_ReturnsEmptyHashSet(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var results = await db.Queryable<TestUser>().ToHashSetAsync();

            Assert.Empty(results);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    #endregion

    #region FirstOrDefaultAsync

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Queryable_FirstOrDefaultAsync_ReturnsFirstEntity(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = CreateTestUsers();
            await db.InsertableRange(users).ExecuteAsync();

            var result = await db.Queryable<TestUser>()
                .OrderBy(x => x.Id)
                .FirstAsync();

            Assert.NotNull(result);
            Assert.Equal(1, result.Id);
            Assert.Equal("Alice", result.Name);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Queryable_FirstOrDefaultAsync_NoMatch_ReturnsNull(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = CreateTestUsers();
            await db.InsertableRange(users).ExecuteAsync();

            var result = await db.Queryable<TestUser>()
                .Where(x => x.Id > 100)
                .FirstAsync();

            Assert.Null(result);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Queryable_FirstOrDefaultAsync_EmptyTable_ReturnsNull(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var result = await db.Queryable<TestUser>().FirstAsync();

            Assert.Null(result);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    #endregion

    #region CountAsync

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Queryable_CountAsync_ReturnsCorrectCount(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = CreateTestUsers();
            await db.InsertableRange(users).ExecuteAsync();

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
    public async Task Queryable_CountAsync_WithWhereCondition_ReturnsFilteredCount(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = CreateTestUsers();
            await db.InsertableRange(users).ExecuteAsync();

            var count = await db.Queryable<TestUser>()
                .Where(x => x.IsActive)
                .CountAsync();

            Assert.Equal(2, count);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Queryable_CountAsync_EmptyTable_ReturnsZero(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var count = await db.Queryable<TestUser>().CountAsync();

            Assert.Equal(0, count);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    #endregion

    #region AnyAsync

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Queryable_AnyAsync_WithData_ReturnsTrue(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = CreateTestUsers();
            await db.InsertableRange(users).ExecuteAsync();

            var exists = await db.Queryable<TestUser>().AnyAsync();

            Assert.True(exists);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Queryable_AnyAsync_WithMatchingCondition_ReturnsTrue(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = CreateTestUsers();
            await db.InsertableRange(users).ExecuteAsync();

            var exists = await db.Queryable<TestUser>()
                .Where(x => x.Name == "Alice")
                .AnyAsync();

            Assert.True(exists);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Queryable_AnyAsync_WithNonMatchingCondition_ReturnsFalse(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = CreateTestUsers();
            await db.InsertableRange(users).ExecuteAsync();

            var exists = await db.Queryable<TestUser>()
                .Where(x => x.Name == "Nonexistent")
                .AnyAsync();

            Assert.False(exists);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Queryable_AnyAsync_EmptyTable_ReturnsFalse(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var exists = await db.Queryable<TestUser>().AnyAsync();

            Assert.False(exists);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    #endregion

    #region ToPageListAsync

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Queryable_ToPageListAsync_ReturnsPagedResults(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            // 插入10条测试数据
            var users = Enumerable.Range(1, 10).Select(i => new TestUser
            {
                Id = i,
                Name = $"User_{i}",
                Age = 20 + i,
                Score = 80 + i,
                IsActive = true,
                CreateTime = DateTime.UtcNow,
                Status = TestStatus.Active
            }).ToList();

            await db.InsertableRange(users).ExecuteAsync();

            // 测试第一页，每页3条
            var page1 = await db.Queryable<TestUser>()
                .OrderBy(x => x.Id)
                .ToPageListAsync(1, 3);

            Assert.Equal(10, page1.Total);
            var records1 = page1.Records.ToList();
            Assert.Equal(3, records1.Count);
            Assert.Equal(1, records1[0].Id);
            Assert.Equal(2, records1[1].Id);
            Assert.Equal(3, records1[2].Id);

            // 测试第二页
            var page2 = await db.Queryable<TestUser>()
                .OrderBy(x => x.Id)
                .ToPageListAsync(2, 3);

            Assert.Equal(10, page2.Total);
            var records2 = page2.Records.ToList();
            Assert.Equal(3, records2.Count);
            Assert.Equal(4, records2[0].Id);
            Assert.Equal(5, records2[1].Id);
            Assert.Equal(6, records2[2].Id);

            // 测试最后一页
            var page4 = await db.Queryable<TestUser>()
                .OrderBy(x => x.Id)
                .ToPageListAsync(4, 3);

            Assert.Equal(10, page4.Total);
            var records4 = page4.Records.ToList();
            Assert.Single(records4);
            Assert.Equal(10, records4[0].Id);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Queryable_ToPageListAsync_EmptyTable_ReturnsEmptyPage(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var page = await db.Queryable<TestUser>()
                .ToPageListAsync(1, 10);

            Assert.Equal(0, page.Total);
            Assert.Empty(page.Records);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    #endregion

    #region ToAsyncEnumerable

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Queryable_ToAsyncEnumerable_EnumeratesAllEntities(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = CreateTestUsers();
            await db.InsertableRange(users).ExecuteAsync();

            var results = new List<TestUser>();
            await foreach (var user in db.Queryable<TestUser>().ToAsyncEnumerable())
            {
                results.Add(user);
            }

            Assert.Equal(3, results.Count);
            Assert.All(results, result => Assert.NotNull(result));
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Queryable_ToAsyncEnumerable_WithWhereCondition_EnumeratesFilteredEntities(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = CreateTestUsers();
            await db.InsertableRange(users).ExecuteAsync();

            var results = new List<TestUser>();
            await foreach (var user in db.Queryable<TestUser>()
                .Where(x => x.Age > 30)
                .ToAsyncEnumerable())
            {
                results.Add(user);
            }

            Assert.Single(results);
            Assert.Equal(35, results[0].Age);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Queryable_ToAsyncEnumerable_EmptyTable_EnumeratesNothing(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var results = new List<TestUser>();
            await foreach (var user in db.Queryable<TestUser>().ToAsyncEnumerable())
            {
                results.Add(user);
            }

            Assert.Empty(results);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    #endregion
}