using Xunit;
using DatabaseType = TORM.DatabaseType;

namespace ThingsGatewayRuntime.Test.OrmTest;

public class OrmAggregateTests : OrmTestBase
{
    #region Sum Tests

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Queryable_Select_Sum_FirstOrDefault_ReturnsCorrectSum(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = CreateTestUsers();
            await db.InsertableRange(users).ExecuteAsync();

            var sum = await db.Queryable<TestUser>()
                .Select<int>("Age")
                .Sum<int>()
                .FirstAsync();

            Assert.Equal(90, sum);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Queryable_Select_Sum_WithWhere_ReturnsFilteredSum(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = CreateTestUsers();
            await db.InsertableRange(users).ExecuteAsync();

            var sum = await db.Queryable<TestUser>()
                .Where(x => x.Age > 25)
                .Select<int>("Age")
                .Sum<int>()
                .FirstAsync();

            Assert.Equal(65, sum);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Queryable_Select_Sum_EmptyTable_ReturnsZero(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var sum = await db.Queryable<TestUser>()
                .Select<int>("Age")
                .Sum<int>()
                .FirstAsync();

            Assert.Equal(0, sum);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Queryable_Select_Sum_Double_ReturnsCorrectSum(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = CreateTestUsers();
            await db.InsertableRange(users).ExecuteAsync();

            var sum = await db.Queryable<TestUser>()
                .Select<double>("Score")
                .Sum<double>()
                .FirstAsync();

            Assert.Equal(240.5, sum, 1);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    #endregion

    #region Avg Tests

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Queryable_Select_Avg_FirstOrDefault_ReturnsCorrectAverage(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = CreateTestUsers();
            await db.InsertableRange(users).ExecuteAsync();

            var avg = await db.Queryable<TestUser>()
                .Select<double>("Age")
                .Avg<double>()
                .FirstAsync();

            Assert.Equal(30.0, avg, 1);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Queryable_Select_Avg_WithWhere_ReturnsFilteredAverage(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = CreateTestUsers();
            await db.InsertableRange(users).ExecuteAsync();

            var avg = await db.Queryable<TestUser>()
                .Where(x => x.Age > 25)
                .Select<double>("Age")
                .Avg<double>()
                .FirstAsync();

            Assert.Equal(32.5, avg, 1);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Queryable_Select_Avg_Double_ReturnsCorrectAverage(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = CreateTestUsers();
            await db.InsertableRange(users).ExecuteAsync();

            var avg = await db.Queryable<TestUser>()
                .Select<double>("Score")
                .Avg<double>()
                .FirstAsync();

            Assert.Equal(80.166, avg, 2);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    #endregion

    #region Max Tests

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Queryable_Select_Max_FirstOrDefault_ReturnsCorrectMax(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = CreateTestUsers();
            await db.InsertableRange(users).ExecuteAsync();

            var max = await db.Queryable<TestUser>()
                .Select<int>("Age")
                .Max<int>()
                .FirstAsync();

            Assert.Equal(35, max);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Queryable_Select_Max_WithWhere_ReturnsFilteredMax(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = CreateTestUsers();
            await db.InsertableRange(users).ExecuteAsync();

            var max = await db.Queryable<TestUser>()
                .Where(x => x.Age < 35)
                .Select<int>("Age")
                .Max<int>()
                .FirstAsync();

            Assert.Equal(30, max);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Queryable_Select_Max_Double_ReturnsCorrectMax(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = CreateTestUsers();
            await db.InsertableRange(users).ExecuteAsync();

            var max = await db.Queryable<TestUser>()
                .Select<double>("Score")
                .Max<double>()
                .FirstAsync();

            Assert.Equal(90.5, max, 1);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    #endregion

    #region Min Tests

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Queryable_Select_Min_FirstOrDefault_ReturnsCorrectMin(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = CreateTestUsers();
            await db.InsertableRange(users).ExecuteAsync();

            var min = await db.Queryable<TestUser>()
                .Select<int>("Age")
                .Min<int>()
                .FirstAsync();

            Assert.Equal(25, min);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Queryable_Select_Min_WithWhere_ReturnsFilteredMin(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = CreateTestUsers();
            await db.InsertableRange(users).ExecuteAsync();

            var min = await db.Queryable<TestUser>()
                .Where(x => x.Age > 25)
                .Select<int>("Age")
                .Min<int>()
                .FirstAsync();

            Assert.Equal(30, min);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Queryable_Select_Min_Double_ReturnsCorrectMin(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = CreateTestUsers();
            await db.InsertableRange(users).ExecuteAsync();

            var min = await db.Queryable<TestUser>()
                .Select<double>("Score")
                .Min<double>()
                .FirstAsync();

            Assert.Equal(70.0, min, 1);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    #endregion

    #region Count Tests

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Queryable_Select_Count_FirstOrDefault_ReturnsCorrectCount(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = CreateTestUsers();
            await db.InsertableRange(users).ExecuteAsync();

            var count = await db.Queryable<TestUser>()
                .Select<int>("Age")
                .Count()
                .FirstAsync();

            Assert.Equal(3, count);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    #endregion

    #region Distinct Tests

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Queryable_Distinct_ReturnsUniqueRecords(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = new List<TestUser>
            {
                new() { Id = 1, Name = "Alice", Age = 25, Score = 90, IsActive = true, CreateTime = DateTime.UtcNow },
                new() { Id = 2, Name = "Alice", Age = 25, Score = 90, IsActive = true, CreateTime = DateTime.UtcNow },
                new() { Id = 3, Name = "Bob", Age = 30, Score = 80, IsActive = false, CreateTime = DateTime.UtcNow },
            };
            await db.InsertableRange(users).ExecuteAsync();

            var results = await db.Queryable<TestUser>()
                .Select("Name", "Age", "Score", "IsActive")
                .Distinct()
                .ToListAsync();

            Assert.Equal(2, results.Count);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_Distinct_ToSql_ContainsDistinct(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Queryable<TestUser>()
            .Select("Name", "Age")
            .Distinct()
            .ToSql();

        Assert.Contains("SELECT DISTINCT", sql);
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Queryable_Distinct_WithWhere_ReturnsFilteredUniqueRecords(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = new List<TestUser>
            {
                new() { Id = 1, Name = "Alice", Age = 25, Score = 90, IsActive = true, CreateTime = DateTime.UtcNow },
                new() { Id = 2, Name = "Alice", Age = 25, Score = 90, IsActive = true, CreateTime = DateTime.UtcNow },
                new() { Id = 3, Name = "Bob", Age = 30, Score = 80, IsActive = false, CreateTime = DateTime.UtcNow },
                new() { Id = 4, Name = "Bob", Age = 35, Score = 85, IsActive = false, CreateTime = DateTime.UtcNow },
            };
            await db.InsertableRange(users).ExecuteAsync();

            var results = await db.Queryable<TestUser>()
                .Where(x => x.Age >= 25)
                .Select("Name", "Age")
                .Distinct()
                .ToListAsync();

            Assert.True(results.Count >= 2);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    #endregion

    #region Aggregate ToSql Tests

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_Sum_ToSql_ContainsSelect(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Queryable<TestUser>().ToSql();
        Assert.Contains("SELECT", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_DistinctSelect_ToSql_ContainsDistinct(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Queryable<TestUser>()
            .Select("Name", "Age")
            .Distinct()
            .ToSql();

        Assert.Contains("SELECT DISTINCT", sql);
    }

    #endregion

    #region 聚合 Distinct Tests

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
    public async Task Queryable_Select_Distinct_Avg_ReturnsUniqueAverage(DatabaseType dbType, string connectionString)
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
}

public class UserDto
{
    public string? Name { get; set; }
    public int Age { get; set; }
}
