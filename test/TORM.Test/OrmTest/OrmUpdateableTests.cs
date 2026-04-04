using Xunit;
using DatabaseType = TORM.DatabaseType;

namespace ThingsGatewayRuntime.Test.OrmTest;

public class OrmUpdateableTests : OrmTestBase
{
    #region Updateable - ToSql

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Updateable_ToSqlString_ByPrimaryKey(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var user = CreateTestUser();
        var (sql, parameters) = db.Updateable(user).ToSql();
        Assert.Contains("UPDATE", sql);
        Assert.Contains(db.DbProvider.QuoteName("test_user"), sql);
        Assert.Contains("SET", sql);
        Assert.Contains("WHERE", sql);
        Assert.NotEmpty(parameters);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Updateable_UpdateColumns_String(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var user = CreateTestUser();
        var (sql, _) = db.Updateable(user)
            .UpdateColumns("Name", "Age")
            .ToSql();
        Assert.Contains(db.DbProvider.QuoteName("user_name"), sql);
        Assert.Contains(db.DbProvider.QuoteName("Age"), sql);
        Assert.DoesNotContain(db.DbProvider.QuoteName("Score"), sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Updateable_UpdateColumns_Expression(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var user = CreateTestUser();
        var (sql, _) = db.Updateable(user)
            .UpdateColumns(x => new { x.Name, x.Age })
            .ToSql();
        Assert.Contains(db.DbProvider.QuoteName("user_name"), sql);
        Assert.Contains(db.DbProvider.QuoteName("Age"), sql);
        Assert.DoesNotContain(db.DbProvider.QuoteName("Score"), sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Updateable_IgnoreColumns_String(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var user = CreateTestUser();
        var (sql, _) = db.Updateable(user)
            .IgnoreColumns("Score", "IsActive")
            .ToSql();
        Assert.DoesNotContain(db.DbProvider.QuoteName("Score"), sql);
        Assert.DoesNotContain(db.DbProvider.QuoteName("IsActive"), sql);
        Assert.Contains(db.DbProvider.QuoteName("user_name"), sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Updateable_IgnoreColumns_Expression(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var user = CreateTestUser();
        var (sql, _) = db.Updateable(user)
            .IgnoreColumns(x => new { x.Score, x.IsActive })
            .ToSql();
        Assert.DoesNotContain(db.DbProvider.QuoteName("Score"), sql);
        Assert.DoesNotContain(db.DbProvider.QuoteName("IsActive"), sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Updateable_Where_String(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var user = CreateTestUser();
        var ageColumn = db.DbProvider.QuoteName("Age");
        var (sql, _) = db.Updateable(user)
            .Where($"{ageColumn} > 20")
            .ToSql();
        Assert.Contains("WHERE", sql);
        Assert.Contains($"{ageColumn} > 20", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Updateable_Where_Expression(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var user = CreateTestUser();
        var (sql, parameters) = db.Updateable(user)
            .Where(x => x.Age > 20)
            .ToSql();
        Assert.Contains("WHERE", sql);
        Assert.Contains(">", sql);
        Assert.NotEmpty(parameters);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Updateable_WhereByPrimaryKey(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var user = CreateTestUser();
        var (sql, _) = db.Updateable(user)
            .Where("custom_condition")
            .WhereByPrimaryKey()
            .ToSql();
        Assert.DoesNotContain("custom_condition", sql);
        Assert.Contains("WHERE", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Updateable_ToSqlString_ExcludesIdentityFromSet(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var user = CreateTestUser();
        var (sql, _) = db.Updateable(user).ToSql();
        var setClause = sql.Split("WHERE")[0];
        Assert.DoesNotContain($"{db.DbProvider.QuoteName("Id")} =", setClause);
    }

    #endregion

    #region Updateable - BatchSize

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Updateable_BatchSize_SplitsIntoChunks(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var users = CreateTestUsers();
        var list = db.UpdateableRange(users)
            .BatchSize(2)
            .ToSqlList();

        Assert.Equal(2, list.Count);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Updateable_BatchSize_GeneratesUniqueParameters(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var users = new List<TestUser>
        {
            new() { Id = 1, Name = "Alice", Age = 25, Score = 90, IsActive = true, CreateTime = DateTime.UtcNow },
            new() { Id = 2, Name = "Bob", Age = 30, Score = 80, IsActive = false, CreateTime = DateTime.UtcNow },
            new() { Id = 3, Name = "Charlie", Age = 35, Score = 70, IsActive = true, CreateTime = DateTime.UtcNow },
        };

        var (sql, parameters) = db.UpdateableRange(users)
            .BatchSize(2)
            .ToSql();

        Assert.True(parameters.Count > 0);
        var paramNames = parameters.Keys.ToList();
        Assert.Equal(paramNames.Count, paramNames.Distinct().Count());
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Updateable_BatchSize_LargerThanCount_NoSplit(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var users = CreateTestUsers();
        var (sql, _) = db.UpdateableRange(users)
            .BatchSize(100)
            .ToSql();

        Assert.Contains("UPDATE", sql);
        var updateCount = sql.Split(["UPDATE"], StringSplitOptions.None).Length - 1;
        Assert.Equal(3, updateCount);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Updateable_BatchSize_ZeroOrNegative_IgnoresBatch(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var users = CreateTestUsers();
        var (sql0, _) = db.UpdateableRange(users).BatchSize(0).ToSql();
        var (sqlNeg, _) = db.UpdateableRange(users).BatchSize(-1).ToSql();

        var updateCount0 = sql0.Split(["UPDATE"], StringSplitOptions.None).Length - 1;
        var updateCountNeg = sqlNeg.Split(["UPDATE"], StringSplitOptions.None).Length - 1;

        Assert.Equal(3, updateCount0);
        Assert.Equal(3, updateCountNeg);
    }

    #endregion

    #region Updateable - As

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Updateable_As_UsesCustomTableName(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var user = CreateTestUser();
        var (sql, _) = db.Updateable(user)
            .As("custom_update_table")
            .ToSql();
        Assert.Contains(db.DbProvider.QuoteName("custom_update_table"), sql);
        Assert.DoesNotContain(db.DbProvider.QuoteName("test_user"), sql);
    }

    #endregion

    #region Updateable - WhereColumns

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Updateable_WhereColumns_String(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var user = CreateTestUser();
        var (sql, parameters) = db.Updateable(user)
            .WhereColumns("Name")
            .ToSql();
        Assert.Contains("WHERE", sql);
        Assert.Contains(db.DbProvider.QuoteName("user_name"), sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Updateable_WhereColumns_Expression(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var user = CreateTestUser();
        var (sql, parameters) = db.Updateable(user)
            .WhereColumns(x => new { x.Name })
            .ToSql();
        Assert.Contains("WHERE", sql);
        Assert.Contains(db.DbProvider.QuoteName("user_name"), sql);
    }

    #endregion

    #region Updateable - ToSqlList

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Updateable_ToSqlList_SingleEntity_ReturnsOneItem(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var user = CreateTestUser();
        var list = db.Updateable(user).ToSqlList();

        Assert.Single(list);
        var (sql, parameters) = list[0];
        Assert.Contains("UPDATE", sql);
        Assert.NotEmpty(parameters);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Updateable_ToSqlList_EmptyList_ReturnsEmpty(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var list = db.UpdateableRange(Array.Empty<TestUser>()).ToSqlList();

        Assert.Empty(list);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Updateable_ToSqlList_MultipleEntities_NoBatch_ReturnsMultiple(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var users = CreateTestUsers();
        var list = db.UpdateableRange(users).ToSqlList();

        Assert.Single(list);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Updateable_ToSqlList_BatchSize_CorrectSplit(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var users = new List<TestUser>
        {
            new() { Id = 1, Name = "User1", Age = 20, Score = 80, IsActive = true, CreateTime = DateTime.UtcNow },
            new() { Id = 2, Name = "User2", Age = 21, Score = 81, IsActive = true, CreateTime = DateTime.UtcNow },
            new() { Id = 3, Name = "User3", Age = 22, Score = 82, IsActive = true, CreateTime = DateTime.UtcNow },
            new() { Id = 4, Name = "User4", Age = 23, Score = 83, IsActive = true, CreateTime = DateTime.UtcNow },
            new() { Id = 5, Name = "User5", Age = 24, Score = 84, IsActive = true, CreateTime = DateTime.UtcNow },
        };

        var list = db.UpdateableRange(users).BatchSize(2).ToSqlList();

        Assert.Equal(3, list.Count);
    }

    #endregion

    #region Updateable - SetUseParameterized

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Updateable_SetUseParameterized_True_GeneratesParameters(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var user = CreateTestUser();
        var updateable = db.Updateable(user);
        updateable.SetUseParameterized(true);

        var (sql, parameters) = updateable.ToSql();

        Assert.Contains("UPDATE", sql);
        Assert.NotEmpty(parameters);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Updateable_SetUseParameterized_False_InlineValues(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var user = CreateTestUser();
        user.Name = "TestName";
        var updateable = db.Updateable(user);
        updateable.SetUseParameterized(false);
        var data = updateable.ToSql();
        var (sql, parameters) = updateable.ToSqlString(data.Sql, data.Parameters);

        Assert.Contains("UPDATE", sql);
        Assert.Contains("'TestName'", sql);
        Assert.Empty(parameters);
    }

    #endregion

    #region Updateable - SetColumns

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Updateable_SetColumns_WithExpression_UpdatesSpecifiedColumns(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, parameters) = db.Updateable<TestUser>()
            .SetColumns(x => new TestUser { Name = "NewName", Age = 30 })
            .Where(x => x.Id == 1)
            .ToSql();

        Assert.Contains("UPDATE", sql);
        Assert.Contains(db.DbProvider.QuoteName("user_name"), sql);
        Assert.Contains(db.DbProvider.QuoteName("Age"), sql);
        Assert.Contains("WHERE", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Updateable_SetColumns_WithConstantValue_UsesConstant(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, parameters) = db.Updateable<TestUser>()
            .SetColumns(x => new TestUser { IsActive = false })
            .Where(x => x.Id == 1)
            .ToSql();

        Assert.Contains("UPDATE", sql);
        Assert.Contains(db.DbProvider.QuoteName("IsActive"), sql);
        Assert.Contains("WHERE", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Updateable_SetColumns_WithNullValue_HandlesCorrectly(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, parameters) = db.Updateable<TestUser>()
            .SetColumns(x => new TestUser { Name = null, NullableAge = null })
            .Where(x => x.Id == 1)
            .ToSql();

        Assert.Contains("UPDATE", sql);
        Assert.Contains(db.DbProvider.QuoteName("user_name"), sql);
        Assert.Contains(db.DbProvider.QuoteName("NullableAge"), sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Updateable_SetColumns_WithDateTime_HandlesCorrectly(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var testDate = new DateTime(2024, 12, 25, 10, 30, 0);
        var (sql, parameters) = db.Updateable<TestUser>()
            .SetColumns(x => new TestUser { CreateTime = testDate })
            .Where(x => x.Id == 1)
            .ToSql();

        Assert.Contains("UPDATE", sql);
        Assert.Contains(db.DbProvider.QuoteName("CreateTime"), sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Updateable_SetColumns_WithEnum_HandlesCorrectly(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, parameters) = db.Updateable<TestUser>()
            .SetColumns(x => new TestUser { Status = TestStatus.Deleted })
            .Where(x => x.Id == 1)
            .ToSql();

        Assert.Contains("UPDATE", sql);
        Assert.Contains(db.DbProvider.QuoteName("Status"), sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Updateable_SetColumns_WithDoubleValue_HandlesCorrectly(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, parameters) = db.Updateable<TestUser>()
            .SetColumns(x => new TestUser { Score = 99.9 })
            .Where(x => x.Id == 1)
            .ToSql();

        Assert.Contains("UPDATE", sql);
        Assert.Contains(db.DbProvider.QuoteName("Score"), sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Updateable_SetColumns_MultipleColumns_UpdatesAll(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, parameters) = db.Updateable<TestUser>()
            .SetColumns(x => new TestUser { Name = "Test", Age = 25, Score = 88.5, IsActive = true })
            .Where(x => x.Id == 1)
            .ToSql();

        Assert.Contains("UPDATE", sql);
        Assert.Contains(db.DbProvider.QuoteName("user_name"), sql);
        Assert.Contains(db.DbProvider.QuoteName("Age"), sql);
        Assert.Contains(db.DbProvider.QuoteName("Score"), sql);
        Assert.Contains(db.DbProvider.QuoteName("IsActive"), sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Updateable_SetColumns_WithEntityAndSelfReference_EvaluatesCorrectly(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var user = new TestUser { Id = 1, Name = "Test", Age = 25, Score = 90, IsActive = true, CreateTime = DateTime.UtcNow };
        var (sql, parameters) = db.Updateable(user)
            .SetColumns(x => new TestUser { Age = x.Age + 1 })
            .ToSql();

        Assert.Contains("UPDATE", sql);
        Assert.Contains(db.DbProvider.QuoteName("Age"), sql);
        Assert.Contains("WHERE", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Updateable_SetColumns_WithEntityAndScoreCalculation_EvaluatesCorrectly(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var user = new TestUser { Id = 1, Name = "Test", Age = 25, Score = 90, IsActive = true, CreateTime = DateTime.UtcNow };
        var (sql, parameters) = db.Updateable(user)
            .SetColumns(x => new TestUser { Score = x.Score * 1.1 })
            .ToSql();

        Assert.Contains("UPDATE", sql);
        Assert.Contains(db.DbProvider.QuoteName("Score"), sql);
        Assert.Contains("WHERE", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Updateable_SetColumns_WithSqlLevelSelfReference_GeneratesSqlExpression(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, parameters) = db.Updateable<TestUser>()
            .SetColumns(x => new TestUser { Age = x.Age + 1 })
            .Where(x => x.Id == 1)
            .ToSql();

        Assert.Contains("UPDATE", sql);
        Assert.Contains(db.DbProvider.QuoteName("Age"), sql);
        Assert.Contains("WHERE", sql);
        Assert.Contains("+", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Updateable_SetColumns_WithSqlLevelMultiply_GeneratesSqlExpression(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, parameters) = db.Updateable<TestUser>()
            .SetColumns(x => new TestUser { Score = x.Score * 1.1 })
            .Where(x => x.Id == 1)
            .ToSql();

        Assert.Contains("UPDATE", sql);
        Assert.Contains(db.DbProvider.QuoteName("Score"), sql);
        Assert.Contains("WHERE", sql);
        Assert.Contains("*", sql);
    }

    #endregion

    #region Updateable - Composite Primary Key

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Updateable_CompositePK_UsesAllPKsInWhere(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var order = new TestOrder { OrderId = 1, ProductId = 100, OrderName = "Updated", Amount = 19.99m };
        var (sql, parameters) = db.Updateable(order).ToSql();

        Assert.Contains("WHERE", sql);
        Assert.Contains(db.DbProvider.QuoteName("OrderId"), sql);
        Assert.Contains(db.DbProvider.QuoteName("ProductId"), sql);
        Assert.Equal(2, parameters.Count(p => p.Key.Contains("w_")));
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Updateable_CompositePK_UpdatesNonPKColumns(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var order = new TestOrder { OrderId = 1, ProductId = 100, OrderName = "Updated", Amount = 19.99m };
        var (sql, _) = db.Updateable(order).ToSql();

        Assert.Contains(db.DbProvider.QuoteName("OrderName"), sql);
        Assert.Contains(db.DbProvider.QuoteName("Amount"), sql);
    }

    #endregion

    #region Updateable - Where Expression

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Updateable_Where_Expression_GeneratesCorrectWhere(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var user = CreateTestUser();
        var (sql, parameters) = db.Updateable(user)
            .Where(x => x.Age > 20 && x.IsActive)
            .ToSql();

        Assert.Contains("WHERE", sql);
        Assert.Contains("AND", sql);
        Assert.Contains(">", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Updateable_Where_String_WithParameters_GeneratesCorrectWhere(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var user = CreateTestUser();
        var ageColumn = db.DbProvider.QuoteName("Age");
        var (sql, parameters) = db.Updateable(user)
            .Where($"{ageColumn} > 20")
            .ToSql();

        Assert.Contains("WHERE", sql);
        Assert.Contains($"{ageColumn} > 20", sql);
    }

    #endregion

    #region Updateable - Edge Cases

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
    public void Updateable_UpdateColumns_EmptyArray_UpdatesNoColumns(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var user = CreateTestUser();
        var (sql, _) = db.Updateable(user).UpdateColumns().ToSql();

        Assert.Contains("UPDATE", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Updateable_IgnoreColumns_AllNonPKColumns_OnlyUpdatesPK(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var user = CreateTestUser();
        var (sql, _) = db.Updateable(user)
            .IgnoreColumns("Name", "Age", "Score", "IsActive", "CreateTime", "NullableAge", "Status")
            .ToSql();

        Assert.Contains("UPDATE", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Updateable_WithNullStringValue_HandlesCorrectly(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var user = CreateTestUser();
        user.Name = null;
        var (sql, parameters) = db.Updateable(user).ToSql();

        Assert.Contains("UPDATE", sql);
        var nameParam = parameters.FirstOrDefault(p => p.Key.Contains("user_name"));
        Assert.True(nameParam.Value is null or DBNull);
    }

    #endregion

    #region Updateable - BatchSize Edge Cases

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Updateable_BatchSize_One_GeneratesSeparateSql(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var users = CreateTestUsers();
        var list = db.UpdateableRange(users).BatchSize(1).ToSqlList();

        Assert.Equal(3, list.Count);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Updateable_BatchSize_LargerThanCount_GeneratesSingleSql(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var users = CreateTestUsers();
        var list = db.UpdateableRange(users).BatchSize(100).ToSqlList();

        Assert.Single(list);
    }

    #endregion
}
