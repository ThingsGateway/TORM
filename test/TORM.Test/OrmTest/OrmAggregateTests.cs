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

    #region 聚合方法 ToSql 测试

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_Select_Sum_ToSql_ContainsSumFunction(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Queryable<TestUser>()
            .Select<int>("Age")
            .Sum<int>()
            .ToSql();

        Assert.Contains("SUM", sql.ToUpper());
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_Select_Avg_ToSql_ContainsAvgFunction(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Queryable<TestUser>()
            .Select<double>("Score")
            .Avg<double>()
            .ToSql();

        Assert.Contains("AVG", sql.ToUpper());
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_Select_Max_ToSql_ContainsMaxFunction(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Queryable<TestUser>()
            .Select<int>("Age")
            .Max<int>()
            .ToSql();

        Assert.Contains("MAX", sql.ToUpper());
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_Select_Min_ToSql_ContainsMinFunction(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Queryable<TestUser>()
            .Select<int>("Age")
            .Min<int>()
            .ToSql();

        Assert.Contains("MIN", sql.ToUpper());
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_Select_Count_ToSql_ContainsCountFunction(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Queryable<TestUser>()
            .Select<int>("Age")
            .Count()
            .ToSql();

        Assert.Contains("COUNT", sql.ToUpper());
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_Select_Sum_WithWhere_ToSql_ContainsWhereClause(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, parameters) = db.Queryable<TestUser>()
            .Where("Age > @Age", ("@Age", 25))
            .Select<int>("Age")
            .Sum<int>()
            .ToSql();

        Assert.Contains("SUM", sql.ToUpper());
        Assert.Contains("WHERE", sql.ToUpper());
        Assert.NotEmpty(parameters);
    }

    #endregion

    #region 聚合方法边界情况测试

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Queryable_Select_Avg_EmptyTable_ReturnsNull(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var avg = await db.Queryable<TestUser>()
                .Select<double>("Age")
                .Avg<double>()
                .FirstAsync();

            Assert.Equal(0, avg);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Queryable_Select_Max_EmptyTable_ReturnsDefault(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var max = await db.Queryable<TestUser>()
                .Select<int>("Age")
                .Max<int>()
                .FirstAsync();

            Assert.Equal(0, max);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Queryable_Select_Min_EmptyTable_ReturnsDefault(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var min = await db.Queryable<TestUser>()
                .Select<int>("Age")
                .Min<int>()
                .FirstAsync();

            Assert.Equal(0, min);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Queryable_Select_Count_EmptyTable_ReturnsZero(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var count = await db.Queryable<TestUser>()
                .Select<int>("Age")
                .Count()
                .FirstAsync();

            Assert.Equal(0, count);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Queryable_Select_Sum_Decimal_ReturnsCorrectSum(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestOrder>();

            var orders = new List<TestOrder>
            {
                new() { OrderId = 1, ProductId = 1, OrderName = "Order1", Amount = 100.50m },
                new() { OrderId = 2, ProductId = 2, OrderName = "Order2", Amount = 200.75m },
                new() { OrderId = 3, ProductId = 3, OrderName = "Order3", Amount = 300.25m },
            };
            await db.InsertableRange(orders).ExecuteAsync();

            var sum = await db.Queryable<TestOrder>()
                .Select<decimal>("Amount")
                .Sum<decimal>()
                .FirstAsync();

            Assert.Equal(601.50m, sum);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Queryable_Select_Max_String_ReturnsCorrectMax(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = CreateTestUsers();
            await db.InsertableRange(users).ExecuteAsync();

            var max = await db.Queryable<TestUser>()
                .Select<string>("Name")
                .Max<string>()
                .FirstAsync();

            Assert.NotNull(max);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Queryable_Select_Min_String_ReturnsCorrectMin(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = CreateTestUsers();
            await db.InsertableRange(users).ExecuteAsync();

            var min = await db.Queryable<TestUser>()
                .Select<string>("Name")
                .Min<string>()
                .FirstAsync();

            Assert.NotNull(min);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    #endregion

    #region 聚合方法链式调用测试

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Queryable_Select_Sum_WithOrderBy_ReturnsCorrectSum(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = CreateTestUsers();
            await db.InsertableRange(users).ExecuteAsync();

            var sum = await db.Queryable<TestUser>()
                .OrderBy("Age DESC")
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
    public async Task Queryable_Select_Sum_WithTake_ReturnsCorrectSum(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = CreateTestUsers();
            await db.InsertableRange(users).ExecuteAsync();

            var sum = await db.Queryable<TestUser>()
                .OrderBy("Age ASC")
                .Take(2)
                .Select<int>("Age")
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
    public async Task Queryable_Select_Sum_WithSkip_ReturnsCorrectSum(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = CreateTestUsers();
            await db.InsertableRange(users).ExecuteAsync();

            var sum = await db.Queryable<TestUser>()
                .OrderBy("Age ASC")
                .Skip(1)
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
    public async Task Queryable_Select_Avg_WithDistinct_ReturnsCorrectAverage(DatabaseType dbType, string connectionString)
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

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Queryable_Select_Max_WithDistinct_ReturnsCorrectMax(DatabaseType dbType, string connectionString)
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
            };
            await db.InsertableRange(users).ExecuteAsync();

            var max = await db.Queryable<TestUser>()
                .Select<int>("Age")
                .Distinct()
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
    public async Task Queryable_Select_Min_WithDistinct_ReturnsCorrectMin(DatabaseType dbType, string connectionString)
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
            };
            await db.InsertableRange(users).ExecuteAsync();

            var min = await db.Queryable<TestUser>()
                .Select<int>("Age")
                .Distinct()
                .Min<int>()
                .FirstAsync();

            Assert.Equal(25, min);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    #endregion

    #region 聚合方法类型转换测试

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Queryable_Select_Sum_Long_ReturnsCorrectSum(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = CreateTestUsers();
            await db.InsertableRange(users).ExecuteAsync();

            var sum = await db.Queryable<TestUser>()
                .Select<long>("Age")
                .Sum<long>()
                .FirstAsync();

            Assert.Equal(90L, sum);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Queryable_Select_Sum_Float_ReturnsCorrectSum(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = CreateTestUsers();
            await db.InsertableRange(users).ExecuteAsync();

            var sum = await db.Queryable<TestUser>()
                .Select<float>("Score")
                .Sum<float>()
                .FirstAsync();

            Assert.Equal(240.5f, sum, 0);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Queryable_Select_Avg_Decimal_ReturnsCorrectAverage(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestOrder>();

            var orders = new List<TestOrder>
            {
                new() { OrderId = 1, ProductId = 1, OrderName = "Order1", Amount = 100.50m },
                new() { OrderId = 2, ProductId = 2, OrderName = "Order2", Amount = 200.75m },
                new() { OrderId = 3, ProductId = 3, OrderName = "Order3", Amount = 300.25m },
            };
            await db.InsertableRange(orders).ExecuteAsync();

            var avg = await db.Queryable<TestOrder>()
                .Select<decimal>("Amount")
                .Avg<decimal>()
                .FirstAsync();

            Assert.Equal(200.50m, avg);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    #endregion

    #region 聚合方法与 Skip+Take 组合测试

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Queryable_Select_Sum_WithSkipAndTake_ReturnsCorrectSum(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = CreateTestUsers();
            await db.InsertableRange(users).ExecuteAsync();

            var sum = await db.Queryable<TestUser>()
                .OrderBy("Age ASC")
                .Skip(1)
                .Take(1)
                .Select<int>("Age")
                .Sum<int>()
                .FirstAsync();

            Assert.Equal(30, sum);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Queryable_Select_Avg_WithSkipAndTake_ReturnsCorrectAverage(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = CreateTestUsers();
            await db.InsertableRange(users).ExecuteAsync();

            var avg = await db.Queryable<TestUser>()
                .OrderBy("Age ASC")
                .Skip(1)
                .Take(2)
                .Select<double>("Age")
                .Avg<double>()
                .FirstAsync();

            Assert.Equal(32.5, avg);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Queryable_Select_Max_WithSkipAndTake_ReturnsCorrectMax(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = CreateTestUsers();
            await db.InsertableRange(users).ExecuteAsync();

            var max = await db.Queryable<TestUser>()
                .OrderBy("Age ASC")
                .Skip(1)
                .Take(2)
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
    public async Task Queryable_Select_Min_WithSkipAndTake_ReturnsCorrectMin(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = CreateTestUsers();
            await db.InsertableRange(users).ExecuteAsync();

            var min = await db.Queryable<TestUser>()
                .OrderBy("Age ASC")
                .Skip(1)
                .Take(2)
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
    public async Task Queryable_Select_Count_WithSkipAndTake_ReturnsCorrectCount(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = CreateTestUsers();
            await db.InsertableRange(users).ExecuteAsync();

            var count = await db.Queryable<TestUser>()
                .OrderBy("Age ASC")
                .Skip(1)
                .Take(2)
                .Select<int>("Age")
                .Count()
                .FirstAsync();

            Assert.Equal(2, count);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    #endregion

    #region 聚合方法与复杂条件组合测试

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Queryable_Select_Sum_WithWhereAndSkipAndTake_ReturnsCorrectSum(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = new List<TestUser>
            {
                new() { Id = 1, Name = "Alice", Age = 20, Score = 90, IsActive = true, CreateTime = DateTime.UtcNow },
                new() { Id = 2, Name = "Bob", Age = 25, Score = 80, IsActive = true, CreateTime = DateTime.UtcNow },
                new() { Id = 3, Name = "Charlie", Age = 30, Score = 70, IsActive = true, CreateTime = DateTime.UtcNow },
                new() { Id = 4, Name = "David", Age = 35, Score = 60, IsActive = true, CreateTime = DateTime.UtcNow },
                new() { Id = 5, Name = "Eve", Age = 40, Score = 50, IsActive = false, CreateTime = DateTime.UtcNow },
            };
            await db.InsertableRange(users).ExecuteAsync();

            var sum = await db.Queryable<TestUser>()
                .Where(x => x.IsActive)
                .OrderBy("Age ASC")
                .Skip(1)
                .Take(2)
                .Select<int>("Age")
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
    public async Task Queryable_Select_Avg_WithWhereAndDistinct_ReturnsCorrectAverage(DatabaseType dbType, string connectionString)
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
                .Where(x => x.IsActive)
                .Select<double>("Age")
                .Distinct()
                .Avg<double>()
                .FirstAsync();

            Assert.Equal(25, avg);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Queryable_Select_Max_WithWhereAndOrderBy_ReturnsCorrectMax(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = CreateTestUsers();
            await db.InsertableRange(users).ExecuteAsync();

            var max = await db.Queryable<TestUser>()
                .Where(x => x.Age < 35)
                .OrderBy("Age DESC")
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
    public async Task Queryable_Select_Count_WithWhereAndDistinct_ReturnsCorrectCount(DatabaseType dbType, string connectionString)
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
                .Where(x => x.IsActive)
                .Select<int>("Age")
                .Distinct()
                .Count()
                .FirstAsync();

            Assert.Equal(1, count);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    #endregion

    #region 聚合方法 ToSql 子查询测试

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_Select_Sum_WithTake_ToSql_ContainsSubquery(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Queryable<TestUser>()
            .OrderBy("Age ASC")
            .Take(2)
            .Select<int>("Age")
            .Sum<int>()
            .ToSql();

        Assert.Contains("SUM", sql.ToUpper());
        Assert.Contains("SELECT", sql.ToUpper());
        Assert.Contains("FROM", sql.ToUpper());
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_Select_Avg_WithSkip_ToSql_ContainsSubquery(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Queryable<TestUser>()
            .OrderBy("Age ASC")
            .Skip(1)
            .Select<double>("Age")
            .Avg<double>()
            .ToSql();

        Assert.Contains("AVG", sql.ToUpper());
        Assert.Contains("SELECT", sql.ToUpper());
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_Select_Max_WithSkipAndTake_ToSql_ContainsSubquery(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Queryable<TestUser>()
            .OrderBy("Age ASC")
            .Skip(1)
            .Take(2)
            .Select<int>("Age")
            .Max<int>()
            .ToSql();

        Assert.Contains("MAX", sql.ToUpper());
        Assert.Contains("SELECT", sql.ToUpper());
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_Select_Min_WithTake_ToSql_ContainsSubquery(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Queryable<TestUser>()
            .OrderBy("Age ASC")
            .Take(3)
            .Select<int>("Age")
            .Min<int>()
            .ToSql();

        Assert.Contains("MIN", sql.ToUpper());
        Assert.Contains("SELECT", sql.ToUpper());
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_Select_Count_WithSkip_ToSql_ContainsSubquery(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Queryable<TestUser>()
            .OrderBy("Age ASC")
            .Skip(2)
            .Select<int>("Age")
            .Count()
            .ToSql();

        Assert.Contains("COUNT", sql.ToUpper());
        Assert.Contains("SELECT", sql.ToUpper());
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_Select_Distinct_Sum_WithTake_ToSql_ContainsDistinct(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Queryable<TestUser>()
            .OrderBy("Age ASC")
            .Take(2)
            .Select<int>("Age")
            .Distinct()
            .Sum<int>()
            .ToSql();

        Assert.Contains("SUM", sql.ToUpper());
        Assert.Contains("DISTINCT", sql.ToUpper());
    }

    #endregion

    #region 聚合方法边界值测试

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Queryable_Select_Sum_ZeroValues_ReturnsZero(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = new List<TestUser>
            {
                new() { Id = 1, Name = "Alice", Age = 0, Score = 0, IsActive = true, CreateTime = DateTime.UtcNow },
                new() { Id = 2, Name = "Bob", Age = 0, Score = 0, IsActive = false, CreateTime = DateTime.UtcNow },
            };
            await db.InsertableRange(users).ExecuteAsync();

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
    public async Task Queryable_Select_Sum_NegativeValues_ReturnsCorrectSum(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = new List<TestUser>
            {
                new() { Id = 1, Name = "Alice", Age = -10, Score = 90, IsActive = true, CreateTime = DateTime.UtcNow },
                new() { Id = 2, Name = "Bob", Age = -20, Score = 80, IsActive = false, CreateTime = DateTime.UtcNow },
                new() { Id = 3, Name = "Charlie", Age = 30, Score = 70, IsActive = true, CreateTime = DateTime.UtcNow },
            };
            await db.InsertableRange(users).ExecuteAsync();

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
    public async Task Queryable_Select_Max_AllNegativeValues_ReturnsCorrectMax(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = new List<TestUser>
            {
                new() { Id = 1, Name = "Alice", Age = -10, Score = 90, IsActive = true, CreateTime = DateTime.UtcNow },
                new() { Id = 2, Name = "Bob", Age = -5, Score = 80, IsActive = false, CreateTime = DateTime.UtcNow },
                new() { Id = 3, Name = "Charlie", Age = -20, Score = 70, IsActive = true, CreateTime = DateTime.UtcNow },
            };
            await db.InsertableRange(users).ExecuteAsync();

            var max = await db.Queryable<TestUser>()
                .Select<int>("Age")
                .Max<int>()
                .FirstAsync();

            Assert.Equal(-5, max);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Queryable_Select_Min_AllNegativeValues_ReturnsCorrectMin(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = new List<TestUser>
            {
                new() { Id = 1, Name = "Alice", Age = -10, Score = 90, IsActive = true, CreateTime = DateTime.UtcNow },
                new() { Id = 2, Name = "Bob", Age = -5, Score = 80, IsActive = false, CreateTime = DateTime.UtcNow },
                new() { Id = 3, Name = "Charlie", Age = -20, Score = 70, IsActive = true, CreateTime = DateTime.UtcNow },
            };
            await db.InsertableRange(users).ExecuteAsync();

            var min = await db.Queryable<TestUser>()
                .Select<int>("Age")
                .Min<int>()
                .FirstAsync();

            Assert.Equal(-20, min);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Queryable_Select_Sum_SingleRecord_ReturnsCorrectSum(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = new List<TestUser>
            {
                new() { Id = 1, Name = "Alice", Age = 42, Score = 90, IsActive = true, CreateTime = DateTime.UtcNow },
            };
            await db.InsertableRange(users).ExecuteAsync();

            var sum = await db.Queryable<TestUser>()
                .Select<int>("Age")
                .Sum<int>()
                .FirstAsync();

            Assert.Equal(42, sum);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Queryable_Select_Avg_SingleRecord_ReturnsCorrectAverage(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = new List<TestUser>
            {
                new() { Id = 1, Name = "Alice", Age = 42, Score = 90, IsActive = true, CreateTime = DateTime.UtcNow },
            };
            await db.InsertableRange(users).ExecuteAsync();

            var avg = await db.Queryable<TestUser>()
                .Select<double>("Age")
                .Avg<double>()
                .FirstAsync();

            Assert.Equal(42, avg);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    #endregion

    #region 聚合方法与 Distinct + Skip/Take 组合测试

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Queryable_Select_Distinct_Sum_WithTake_ReturnsCorrectSum(DatabaseType dbType, string connectionString)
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

            var query = db.Queryable<TestUser>()
                .OrderBy("Age ASC")
                .Take(2)
                .Select<int>("Age")
                .Distinct()
                .Sum<int>();

            var (sql, _) = query.ToSql();
            Console.WriteLine($"Generated SQL: {sql}");

            var sum = await query.FirstAsync();

            Assert.Equal(55, sum);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Queryable_Select_Distinct_Count_WithSkip_ReturnsCorrectCount(DatabaseType dbType, string connectionString)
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

            var count = await db.Queryable<TestUser>()
                .OrderBy("Age ASC")
                .Skip(1)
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

    #endregion

    #region 聚合方法与 OrderByDescending 组合测试

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Queryable_Select_Sum_WithOrderByDescending_ReturnsCorrectSum(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = CreateTestUsers();
            await db.InsertableRange(users).ExecuteAsync();

            var sum = await db.Queryable<TestUser>()
                .OrderByDescending("Age")
                .Take(2)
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
    public async Task Queryable_Select_Max_WithOrderByDescending_ReturnsCorrectMax(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = CreateTestUsers();
            await db.InsertableRange(users).ExecuteAsync();

            var max = await db.Queryable<TestUser>()
                .OrderByDescending("Age")
                .Take(2)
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

    #endregion

    #region 聚合方法与 Raw Where 组合测试

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Queryable_Select_Sum_WithRawWhere_ReturnsCorrectSum(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = CreateTestUsers();
            await db.InsertableRange(users).ExecuteAsync();

            var ageCol = db.DbProvider.QuoteName("Age");
            var sum = await db.Queryable<TestUser>()
                .Where($"{ageCol} > @MinAge", ("@MinAge", 25))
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
    public async Task Queryable_Select_Avg_WithRawWhere_ReturnsCorrectAverage(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = CreateTestUsers();
            await db.InsertableRange(users).ExecuteAsync();

            var ageCol = db.DbProvider.QuoteName("Age");
            var avg = await db.Queryable<TestUser>()
                .Where($"{ageCol} >= @MinAge", ("@MinAge", 30))
                .Select<double>("Age")
                .Avg<double>()
                .FirstAsync();

            Assert.Equal(32.5, avg);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Queryable_Select_Count_WithRawWhere_ReturnsCorrectCount(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = CreateTestUsers();
            await db.InsertableRange(users).ExecuteAsync();

            var isActiveCol = db.DbProvider.QuoteName("IsActive");
            var count = await db.Queryable<TestUser>()
                .Where($"{isActiveCol} = @Active", ("@Active", true))
                .Select<int>("Age")
                .Count()
                .FirstAsync();

            Assert.Equal(2, count);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    #endregion

    #region 聚合方法与 ToListAsync 测试

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Queryable_Select_Sum_ToListAsync_ReturnsSingleValueList(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = CreateTestUsers();
            await db.InsertableRange(users).ExecuteAsync();

            var results = await db.Queryable<TestUser>()
                .Select<int>("Age")
                .Sum<int>()
                .ToListAsync();

            Assert.Single(results);
            Assert.Equal(90, results[0]);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Queryable_Select_Count_ToListAsync_ReturnsSingleValueList(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = CreateTestUsers();
            await db.InsertableRange(users).ExecuteAsync();

            var results = await db.Queryable<TestUser>()
                .Select<int>("Age")
                .Count()
                .ToListAsync();

            Assert.Single(results);
            Assert.Equal(3, results[0]);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    #endregion

    #region Select Expression 聚合方法测试

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Queryable_Select_Expression_Sum_ReturnsCorrectSum(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = CreateTestUsers();
            await db.InsertableRange(users).ExecuteAsync();

            var sum = await db.Queryable<TestUser>()
                .Select<int>(u => u.Age)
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
    public async Task Queryable_Select_Expression_Avg_ReturnsCorrectAverage(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = CreateTestUsers();
            await db.InsertableRange(users).ExecuteAsync();

            var avg = await db.Queryable<TestUser>()
                .Select<double>(u => u.Age)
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
    public async Task Queryable_Select_Expression_Max_ReturnsCorrectMax(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = CreateTestUsers();
            await db.InsertableRange(users).ExecuteAsync();

            var max = await db.Queryable<TestUser>()
                .Select<int>(u => u.Age)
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
    public async Task Queryable_Select_Expression_Min_ReturnsCorrectMin(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = CreateTestUsers();
            await db.InsertableRange(users).ExecuteAsync();

            var min = await db.Queryable<TestUser>()
                .Select<int>(u => u.Age)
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
    public async Task Queryable_Select_Expression_Count_ReturnsCorrectCount(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = CreateTestUsers();
            await db.InsertableRange(users).ExecuteAsync();

            var count = await db.Queryable<TestUser>()
                .Select<int>(u => u.Age)
                .Count()
                .FirstAsync();

            Assert.Equal(3, count);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Queryable_Select_Expression_Sum_WithWhere_ReturnsCorrectSum(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = CreateTestUsers();
            await db.InsertableRange(users).ExecuteAsync();

            var sum = await db.Queryable<TestUser>()
                .Where(u => u.Age > 25)
                .Select<int>(u => u.Age)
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
    public async Task Queryable_Select_Expression_Sum_WithTake_ReturnsCorrectSum(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = CreateTestUsers();
            await db.InsertableRange(users).ExecuteAsync();

            var sum = await db.Queryable<TestUser>()
                .OrderBy("Age ASC")
                .Take(2)
                .Select<int>(u => u.Age)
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
    public async Task Queryable_Select_Expression_Sum_WithSkip_ReturnsCorrectSum(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = CreateTestUsers();
            await db.InsertableRange(users).ExecuteAsync();

            var sum = await db.Queryable<TestUser>()
                .OrderBy("Age ASC")
                .Skip(1)
                .Select<int>(u => u.Age)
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
    public async Task Queryable_Select_Expression_Sum_WithDistinct_ReturnsCorrectSum(DatabaseType dbType, string connectionString)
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
            };
            await db.InsertableRange(users).ExecuteAsync();

            var sum = await db.Queryable<TestUser>()
                .Select<int>(u => u.Age)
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
    public async Task Queryable_Select_Expression_Sum_Double_ReturnsCorrectSum(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = CreateTestUsers();
            await db.InsertableRange(users).ExecuteAsync();

            var sum = await db.Queryable<TestUser>()
                .Select<double>(u => u.Score)
                .Sum<double>()
                .FirstAsync();

            Assert.Equal(240.5, sum, 1);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Queryable_Select_Expression_Avg_Double_ReturnsCorrectAverage(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var users = CreateTestUsers();
            await db.InsertableRange(users).ExecuteAsync();

            var avg = await db.Queryable<TestUser>()
                .Select<double>(u => u.Score)
                .Avg<double>()
                .FirstAsync();

            Assert.Equal(80.166, avg, 2);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Queryable_Select_Expression_EmptyTable_ReturnsDefault(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var sum = await db.Queryable<TestUser>()
                .Select<int>(u => u.Age)
                .Sum<int>()
                .FirstAsync();

            Assert.Equal(0, sum);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    #endregion

    #region Select Expression ToSql 测试

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_Select_Expression_Sum_ToSql_ContainsSumFunction(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Queryable<TestUser>()
            .Select<int>(u => u.Age)
            .Sum<int>()
            .ToSql();

        Assert.Contains("SUM", sql.ToUpper());
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_Select_Expression_Avg_ToSql_ContainsAvgFunction(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Queryable<TestUser>()
            .Select<double>(u => u.Score)
            .Avg<double>()
            .ToSql();

        Assert.Contains("AVG", sql.ToUpper());
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_Select_Expression_Max_ToSql_ContainsMaxFunction(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Queryable<TestUser>()
            .Select<int>(u => u.Age)
            .Max<int>()
            .ToSql();

        Assert.Contains("MAX", sql.ToUpper());
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_Select_Expression_Min_ToSql_ContainsMinFunction(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Queryable<TestUser>()
            .Select<int>(u => u.Age)
            .Min<int>()
            .ToSql();

        Assert.Contains("MIN", sql.ToUpper());
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_Select_Expression_Count_ToSql_ContainsCountFunction(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Queryable<TestUser>()
            .Select<int>(u => u.Age)
            .Count()
            .ToSql();

        Assert.Contains("COUNT", sql.ToUpper());
    }

    #endregion

    #region Scalar Aggregate Tests (MaxAsync/MinAsync/SumAsync)

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Queryable_MaxAsync_ReturnsColumnMaximum(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();
            await db.InsertableRange(CreateTestUsers()).ExecuteAsync();

            var maxId = await db.Queryable<TestUser>().MaxAsync(u => u.Id);

            Assert.Equal(3, maxId);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Queryable_MaxAsync_WithWhere_RespectsFilter(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();
            await db.InsertableRange(CreateTestUsers()).ExecuteAsync();

            var maxAge = await db.Queryable<TestUser>().Where(u => u.IsActive).MaxAsync(u => u.Age);

            Assert.Equal(35, maxAge);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Queryable_MinAsync_ReturnsColumnMinimum(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();
            await db.InsertableRange(CreateTestUsers()).ExecuteAsync();

            var minAge = await db.Queryable<TestUser>().MinAsync(u => u.Age);

            Assert.Equal(25, minAge);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Queryable_SumAsync_ReturnsColumnTotal(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();
            await db.InsertableRange(CreateTestUsers()).ExecuteAsync();

            var totalAge = await db.Queryable<TestUser>().SumAsync(u => u.Age);

            Assert.Equal(90, totalAge);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Queryable_MaxAsync_EmptyTable_ReturnsColumnDefault(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var maxId = await db.Queryable<TestUser>().MaxAsync(u => u.Id);
            var filteredMaxAge = await db.Queryable<TestUser>().Where(u => u.Age > 100).MaxAsync(u => u.Age);

            Assert.Null(maxId);
            Assert.Null(filteredMaxAge);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Queryable_Aggregate_ToAsyncEnumerable_EmptySet_YieldsNoRow(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            // 空表 SUM 返回 NULL，按 SQL 语义 ToAsyncEnumerable 必须不产出任何行，而不是一行 default。
            var sumRows = new List<int>();
            await foreach (var row in db.Queryable<TestUser>().Select<int>("Age").Sum<int>().ToAsyncEnumerable())
                sumRows.Add(row);
            Assert.Empty(sumRows);

            // 空分组 MIN 同理；COUNT 语义不同，空表必须产出一行 0。
            var minRows = new List<int>();
            await foreach (var row in db.Queryable<TestUser>().Where(u => u.Age > 100).Select<int>("Age").Min<int>().ToAsyncEnumerable())
                minRows.Add(row);
            Assert.Empty(minRows);

            var countRows = new List<int>();
            await foreach (var row in db.Queryable<TestUser>().Select<int>("Age").Count().ToAsyncEnumerable())
                countRows.Add(row);
            Assert.Equal([0], countRows);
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




