using Xunit;
using DatabaseType = TORM.DatabaseType;

namespace ThingsGatewayRuntime.Test.OrmTest;

public class OrmEdgeCaseTests : OrmTestBase
{
    #region Queryable Edge Cases

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_SkipZero_ReturnsAll(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Queryable<TestUser>()
            .Skip(0)
            .Take(10)
            .ToSql();

        Assert.Contains("SELECT", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_TakeZero_HandlesGracefully(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Queryable<TestUser>()
            .Take(0)
            .ToSql();

        Assert.Contains("SELECT", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_NegativeSkip_HandlesGracefully(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Queryable<TestUser>()
            .Skip(-1)
            .ToSql();

        Assert.Contains("SELECT", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_NegativeTake_HandlesGracefully(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Queryable<TestUser>()
            .Take(-1)
            .ToSql();

        Assert.Contains("SELECT", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_EmptySelectColumns_HandlesGracefully(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Queryable<TestUser>()
            .Select()
            .ToSql();

        Assert.Contains("SELECT", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_MultipleOrderBy_AppliesAll(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Queryable<TestUser>()
            .OrderBy("Age")
            .OrderByDescending("Name")
            .ToSql();

        Assert.Contains("ORDER BY", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_WhereWithEmptyString_HandlesGracefully(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Queryable<TestUser>()
            .Where("")
            .ToSql();

        Assert.Contains("SELECT", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_MultipleWhere_CombinesWithAnd(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Queryable<TestUser>()
            .Where(x => x.Age > 20)
            .Where(x => x.IsActive)
            .ToSql();

        Assert.Contains("WHERE", sql);
        Assert.Contains("AND", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_WhereWithNullParameter_HandlesGracefully(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, parameters) = db.Queryable<TestUser>()
            .Where(x => x.Name == null)
            .ToSql();

        Assert.Contains("WHERE", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_ComplexWhereExpression_GeneratesCorrectSql(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Queryable<TestUser>()
            .Where(x => (x.Age > 20 && x.Age < 50) || x.IsActive == false)
            .ToSql();

        Assert.Contains("WHERE", sql);
        Assert.Contains("OR", sql);
    }

    #endregion

    #region Insertable Edge Cases

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Insertable_EmptyList_ReturnsZero(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var list = db.InsertableRange(Array.Empty<TestUser>()).ToSqlList();

        Assert.Empty(list);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Insertable_WithAllNullProperties_HandlesGracefully(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var user = new TestUser { Id = 1 };
        var (sql, parameters) = db.Insertable(user).ToSql();

        Assert.Contains("INSERT INTO", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Insertable_WithMaxLengthString_HandlesGracefully(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var longString = new string('A', 1000);
        var user = new TestUser { Id = 1, Name = longString };
        var (sql, parameters) = db.Insertable(user).ToSql();

        Assert.Contains("INSERT INTO", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Insertable_SingleItem_InsertableRangeWorks(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var user = CreateTestUser();
        var list = db.InsertableRange(new[] { user }).ToSqlList();

        Assert.Single(list);
    }

    #endregion

    #region Updateable Edge Cases

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Updateable_EmptyList_ReturnsEmptySqlList(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var list = db.UpdateableRange(Array.Empty<TestUser>()).ToSqlList();

        Assert.Empty(list);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Updateable_WithAllNullProperties_HandlesGracefully(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var user = new TestUser { Id = 1 };
        var (sql, parameters) = db.Updateable(user).ToSql();

        Assert.Contains("UPDATE", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Updateable_WithSpecialCharacters_HandlesGracefully(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var user = new TestUser { Id = 1, Name = "Test'; DROP TABLE --" };
        var (sql, parameters) = db.Updateable(user).ToSql();

        Assert.Contains("UPDATE", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Updateable_SetColumnsWithEmptyExpression_HandlesGracefully(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Updateable<TestUser>()
            .SetColumns(x => new TestUser { })
            .Where(x => x.Id == 1)
            .ToSql();

        Assert.Contains("UPDATE", sql);
    }

    #endregion

    #region Deletable Edge Cases

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Deleteable_WhereWithComplexExpression_GeneratesCorrectSql(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Deleteable<TestUser>()
            .Where(x => (x.Age < 18 || x.Age > 65) && !x.IsActive)
            .ToSql();

        Assert.Contains("DELETE FROM", sql);
        Assert.Contains("WHERE", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Deleteable_WhereWithInExpression_GeneratesCorrectSql(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var ids = new[] { 1, 2, 3 };
        var (sql, _) = db.Deleteable<TestUser>()
            .Where(x => ids.Contains(x.Id))
            .ToSql();

        Assert.Contains("DELETE FROM", sql);
        Assert.Contains("WHERE", sql);
    }

    #endregion

    #region Saveable Edge Cases

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Saveable_WithValidEntity_GeneratesSql(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var user = CreateTestUser();
        var saveable = db.Saveable(user);
        Assert.NotNull(saveable);
    }

    #endregion

    #region Transaction Edge Cases

    [Theory]
    [MemberData(nameof(SqliteOnly))]
    public async Task Transaction_Commit_PersistsChanges(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            await db.Ado.BeginTransactionAsync();
            await db.Insertable(CreateTestUser()).ExecuteAsync();
            await db.Insertable(CreateTestUser(2)).ExecuteAsync();
            await db.Ado.CommitTransactionAsync();

            var count = await db.Queryable<TestUser>().CountAsync();
            Assert.Equal(2, count);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(SqliteOnly))]
    public async Task Transaction_Rollback_RollsbackAllChanges(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            await db.Insertable(CreateTestUser()).ExecuteAsync();

            await db.Ado.BeginTransactionAsync();
            await db.Insertable(CreateTestUser(2)).ExecuteAsync();
            await db.Ado.RollbackTransactionAsync();

            var count = await db.Queryable<TestUser>().CountAsync();
            Assert.Equal(1, count);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    #endregion

    #region Null and Default Value Tests

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Insertable_WithNullableInt_HandlesNullCorrectly(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var user = new TestUser { Id = 1, NullableAge = null };
        var (sql, parameters) = db.Insertable(user).ToSql();

        Assert.Contains("INSERT INTO", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Insertable_WithNullableInt_HandlesValueCorrectly(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var user = new TestUser { Id = 1, NullableAge = 25 };
        var (sql, parameters) = db.Insertable(user).ToSql();

        Assert.Contains("INSERT INTO", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_WhereNullableProperty_HandlesCorrectly(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Queryable<TestUser>()
            .Where(x => x.NullableAge == null)
            .ToSql();

        Assert.Contains("WHERE", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_WhereNullablePropertyWithValue_HandlesCorrectly(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Queryable<TestUser>()
            .Where(x => x.NullableAge.HasValue && x.NullableAge > 20)
            .ToSql();

        Assert.Contains("WHERE", sql);
    }

    #endregion

    #region Enum Tests

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Insertable_WithEnum_StoresIntValue(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var user = new TestUser { Id = 1, Status = TestStatus.Active };
        var (sql, parameters) = db.Insertable(user).ToSql();

        Assert.Contains("INSERT INTO", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_WhereEnum_HandlesCorrectly(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Queryable<TestUser>()
            .Where(x => x.Status == TestStatus.Active)
            .ToSql();

        Assert.Contains("WHERE", sql);
    }

    #endregion

    #region Large Data Tests

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void InsertableRange_LargeBatch_GeneratesCorrectSql(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var users = Enumerable.Range(1, 1000)
            .Select(i => new TestUser { Id = i, Name = $"User{i}", Age = i % 100, Score = i, IsActive = true, CreateTime = DateTime.UtcNow })
            .ToList();

        var list = db.InsertableRange(users).ToSqlList();

        Assert.NotEmpty(list);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void UpdateableRange_LargeBatch_GeneratesCorrectSql(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var users = Enumerable.Range(1, 100)
            .Select(i => new TestUser { Id = i, Name = $"User{i}", Age = i % 100, Score = i, IsActive = true, CreateTime = DateTime.UtcNow })
            .ToList();

        var list = db.UpdateableRange(users).BatchSize(10).ToSqlList();

        Assert.NotEmpty(list);
    }

    #endregion
}
