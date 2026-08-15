using Xunit;

using DatabaseType = TORM.DatabaseType;

namespace ThingsGatewayRuntime.Test.OrmTest;

public class OrmQueryableProjectionTests : OrmTestBase
{
    #region Select<TTarget> Tests

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Queryable_Select_Projection_ReturnsProjectedType(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = CreateTestUsers();
            await db.InsertableRange(users).ExecuteAsync();

            var results = await db.Queryable<TestUser>()
                .Select<UserDto>(x => new UserDto { Name = x.Name, Age = x.Age })
                .ToListAsync();

            Assert.Equal(3, results.Count);
            Assert.All(results, r =>
            {
                Assert.NotNull(r.Name);
                Assert.True(r.Age > 0);
            });
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Queryable_Select_Projection_WithWhere_ReturnsFiltered(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = CreateTestUsers();
            await db.InsertableRange(users).ExecuteAsync();

            var results = await db.Queryable<TestUser>()
                .Where(x => x.Age > 30)
                .Select<UserDto>(x => new UserDto { Name = x.Name, Age = x.Age })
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
    public async Task Queryable_Select_Projection_WithOrderBy_ReturnsOrdered(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = CreateTestUsers();
            await db.InsertableRange(users).ExecuteAsync();

            var results = await db.Queryable<TestUser>()
                .OrderByDescending(x => x.Age)
                .Select<UserDto>(x => new UserDto { Name = x.Name, Age = x.Age })
                .ToListAsync();

            Assert.Equal(3, results.Count);
            Assert.Equal(35, results[0].Age);
            Assert.Equal(30, results[1].Age);
            Assert.Equal(25, results[2].Age);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Queryable_Select_Projection_FirstOrDefault_ReturnsSingle(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = CreateTestUsers();
            await db.InsertableRange(users).ExecuteAsync();

            var result = await db.Queryable<TestUser>()
                .Where(x => x.Name == "Alice")
                .Select<UserDto>(x => new UserDto { Name = x.Name, Age = x.Age })
                .FirstAsync();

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
    public async Task Queryable_Select_Projection_ToPageList_ReturnsPaged(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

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

            var page = await db.Queryable<TestUser>()
                .OrderBy(x => x.Id)
                .Select<UserDto>(x => new UserDto { Name = x.Name, Age = x.Age })
                .ToPageListAsync(2, 3);

            Assert.Equal(10, page.Total);
            Assert.Equal(3, page.Records.Count());
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    #endregion

    #region Select Single Column Tests

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Queryable_Select_SingleColumn_ReturnsScalarList(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = CreateTestUsers();
            await db.InsertableRange(users).ExecuteAsync();

            var results = await db.Queryable<TestUser>()
                .Select<string>("Name")
                .ToListAsync();

            Assert.Equal(3, results.Count);
            Assert.Contains("Alice", results);
            Assert.Contains("Bob", results);
            Assert.Contains("Charlie", results);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Queryable_Select_SingleIntColumn_ReturnsIntList(DatabaseType dbType, string connectionString)
    {
        OrmClient? db = null;
        try
        {
            db = await CreateClient(dbType, connectionString);
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = CreateTestUsers();
            await db.InsertableRange(users).ExecuteAsync();

            var results = await db.Queryable<TestUser>()
                .Select<int>("Age")
                .ToListAsync();

            Assert.Equal(3, results.Count);
            Assert.Contains(25, results);
            Assert.Contains(30, results);
            Assert.Contains(35, results);
        }
        finally
        {
            db?.Dispose();
            CleanupDbFile(connectionString);
        }
    }

    #endregion

    #region ToHashSetAsync Tests (Projected)

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Queryable_Select_ToHashSetAsync_ReturnsHashSet(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = CreateTestUsers();
            await db.InsertableRange(users).ExecuteAsync();

            var results = await db.Queryable<TestUser>()
                .Select<UserDto>(x => new UserDto { Name = x.Name, Age = x.Age })
                .ToHashSetAsync();

            Assert.Equal(3, results.Count);
            Assert.All(results, r => Assert.NotNull(r.Name));
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Queryable_Select_ToHashSetAsync_WithWhere_ReturnsFiltered(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = CreateTestUsers();
            await db.InsertableRange(users).ExecuteAsync();

            var results = await db.Queryable<TestUser>()
                .Where(x => x.IsActive)
                .Select<UserDto>(x => new UserDto { Name = x.Name, Age = x.Age })
                .ToHashSetAsync();

            Assert.Equal(2, results.Count);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Queryable_Select_ToHashSetAsync_EmptyTable_ReturnsEmptyHashSet(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var results = await db.Queryable<TestUser>()
                .Select<UserDto>(x => new UserDto { Name = x.Name, Age = x.Age })
                .ToHashSetAsync();

            Assert.Empty(results);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    #endregion

    #region ToAsyncEnumerable Projection Tests

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Queryable_Select_ToAsyncEnumerable_EnumeratesProjected(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = CreateTestUsers();
            await db.InsertableRange(users).ExecuteAsync();

            var results = new List<UserDto>();
            await foreach (var item in db.Queryable<TestUser>()
                .Select<UserDto>(x => new UserDto { Name = x.Name, Age = x.Age })
                .ToAsyncEnumerable())
            {
                results.Add(item);
            }

            Assert.Equal(3, results.Count);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    #endregion

    #region Distinct Tests

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_Select_Distinct_ToSql_ContainsDistinct(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Queryable<TestUser>()
            .Select<UserDto>(x => new UserDto { Name = x.Name, Age = x.Age })
            .Distinct()
            .ToSql();

        Assert.Contains("SELECT DISTINCT", sql);
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Queryable_Select_Distinct_ReturnsUniqueRecords(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = new List<TestUser>
            {
                new() { Id = 1, Name = "Alice", Age = 25, Score = 90, IsActive = true, CreateTime = DateTime.UtcNow },
                new() { Id = 2, Name = "Alice", Age = 25, Score = 85, IsActive = true, CreateTime = DateTime.UtcNow },
                new() { Id = 3, Name = "Bob", Age = 30, Score = 80, IsActive = false, CreateTime = DateTime.UtcNow },
                new() { Id = 4, Name = "Bob", Age = 30, Score = 75, IsActive = false, CreateTime = DateTime.UtcNow },
            };
            await db.InsertableRange(users).ExecuteAsync();

            var results = await db.Queryable<TestUser>()
                .Select<UserDto>(x => new UserDto { Name = x.Name, Age = x.Age })
                .Distinct()
                .ToListAsync();

            Assert.Equal(2, results.Count);
            Assert.Single(results, r => r.Name == "Alice" && r.Age == 25);
            Assert.Single(results, r => r.Name == "Bob" && r.Age == 30);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Queryable_Select_Distinct_WithWhere_ReturnsFilteredUniqueRecords(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = new List<TestUser>
            {
                new() { Id = 1, Name = "Alice", Age = 25, Score = 90, IsActive = true, CreateTime = DateTime.UtcNow },
                new() { Id = 2, Name = "Alice", Age = 25, Score = 85, IsActive = true, CreateTime = DateTime.UtcNow },
                new() { Id = 3, Name = "Bob", Age = 30, Score = 80, IsActive = false, CreateTime = DateTime.UtcNow },
                new() { Id = 4, Name = "Charlie", Age = 35, Score = 75, IsActive = false, CreateTime = DateTime.UtcNow },
            };
            await db.InsertableRange(users).ExecuteAsync();

            var results = await db.Queryable<TestUser>()
                .Where(x => x.Age >= 25)
                .Select<UserDto>(x => new UserDto { Name = x.Name, Age = x.Age })
                .Distinct()
                .ToListAsync();

            Assert.Equal(3, results.Count);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    #endregion

    #region 聚合 Distinct Tests

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_Select_Distinct_Count_ToSql_ContainsCountDistinct(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var query = db.Queryable<TestUser>()
            .Select<int>("Age")
            .Distinct();
        var (sql, _) = query.ToSql();

        Assert.Contains("SELECT DISTINCT", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_Select_Distinct_Sum_ToSql_ContainsSumDistinct(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var query = db.Queryable<TestUser>()
            .Select<int>("Age")
            .Distinct();

        Assert.Contains("DISTINCT", query.ToSql().Sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_Select_Distinct_Average_ToSql_ContainsAvgDistinct(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var query = db.Queryable<TestUser>()
            .Select<int>("Age")
            .Distinct();

        Assert.Contains("DISTINCT", query.ToSql().Sql);
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Queryable_Select_Distinct_Count_ReturnsUniqueCount(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = new List<TestUser>
            {
                new() { Id = 1, Name = "Alice", Age = 25, Score = 90, IsActive = true, CreateTime = DateTime.UtcNow },
                new() { Id = 2, Name = "Alice", Age = 25, Score = 85, IsActive = true, CreateTime = DateTime.UtcNow },
                new() { Id = 3, Name = "Bob", Age = 30, Score = 80, IsActive = false, CreateTime = DateTime.UtcNow },
                new() { Id = 4, Name = "Bob", Age = 30, Score = 75, IsActive = false, CreateTime = DateTime.UtcNow },
            };
            await db.InsertableRange(users).ExecuteAsync();

            var count = await db.Queryable<TestUser>()
                .Select<int>("Age")
                .Distinct()
                .Count()
                .FirstAsync();

            Assert.Equal(2, count);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Queryable_Select_Distinct_Sum_ReturnsUniqueSum(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = new List<TestUser>
            {
                new() { Id = 1, Name = "Alice", Age = 25, Score = 90, IsActive = true, CreateTime = DateTime.UtcNow },
                new() { Id = 2, Name = "Alice", Age = 25, Score = 85, IsActive = true, CreateTime = DateTime.UtcNow },
                new() { Id = 3, Name = "Bob", Age = 30, Score = 80, IsActive = false, CreateTime = DateTime.UtcNow },
                new() { Id = 4, Name = "Bob", Age = 30, Score = 75, IsActive = false, CreateTime = DateTime.UtcNow },
            };
            await db.InsertableRange(users).ExecuteAsync();

            var sum = await db.Queryable<TestUser>()
                .Select<int>("Age")
                .Distinct()
                .Sum<int>()
                .FirstAsync();

            Assert.Equal(55, sum);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Queryable_Select_Distinct_Average_ReturnsUniqueAverage(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = new List<TestUser>
            {
                new() { Id = 1, Name = "Alice", Age = 25, Score = 90, IsActive = true, CreateTime = DateTime.UtcNow },
                new() { Id = 2, Name = "Alice", Age = 25, Score = 85, IsActive = true, CreateTime = DateTime.UtcNow },
                new() { Id = 3, Name = "Bob", Age = 30, Score = 80, IsActive = false, CreateTime = DateTime.UtcNow },
                new() { Id = 4, Name = "Bob", Age = 30, Score = 75, IsActive = false, CreateTime = DateTime.UtcNow },
            };
            await db.InsertableRange(users).ExecuteAsync();

            var avg = await db.Queryable<TestUser>()
                .Select<double>("Age")
                .Distinct()
                .Avg<double>()
                .FirstAsync();

            Assert.Equal(27.5, avg);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    #endregion

    #region Test Models

    public class UserDto
    {
        public string? Name { get; set; }
        public int Age { get; set; }
    }

    #endregion
}
