using Xunit;
using DatabaseType = TORM.DatabaseType;

namespace ThingsGatewayRuntime.Test.OrmTest;

public class OrmDeleteableTests : OrmTestBase
{
    #region Deleteable - ToSql

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Deleteable_ToSqlString_ByEntity(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var user = CreateTestUser();
        var (sql, parameters) = db.Deleteable(user).ToSql();
        Assert.Contains("DELETE FROM", sql);
        Assert.Contains(db.DbProvider.QuoteName("test_user"), sql);
        Assert.Contains("WHERE", sql);
        Assert.NotEmpty(parameters);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Deleteable_ToSqlString_NoCondition(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, parameters) = db.Deleteable<TestUser>().ToSql();
        Assert.Contains("DELETE FROM", sql);
        Assert.Contains(db.DbProvider.QuoteName("test_user"), sql);
        Assert.DoesNotContain("WHERE", sql);
        Assert.Empty(parameters);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Deleteable_Where_String(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var ageColumn = db.DbProvider.QuoteName("Age");
        var (sql, parameters) = db.Deleteable<TestUser>()
            .Where($"{ageColumn} > @age", ("@age", 20))
            .ToSql();
        Assert.Contains("WHERE", sql);
        Assert.Contains($"{ageColumn} > @age", sql);
        Assert.Single(parameters);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Deleteable_Where_Expression(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, parameters) = db.Deleteable<TestUser>()
            .Where(x => x.Age > 20)
            .ToSql();
        Assert.Contains("WHERE", sql);
        Assert.Contains(">", sql);
        Assert.NotEmpty(parameters);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Deleteable_In_SinglePK(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, parameters) = db.Deleteable<TestUser>()
            .In(1, 2, 3)
            .ToSql();
        Assert.Contains("IN", sql);
        Assert.Equal(3, parameters.Count);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Deleteable_Where_Expression_Like(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Deleteable<TestUser>()
            .Where(x => x.Name!.Contains("test"))
            .ToSql();
        Assert.Contains("LIKE", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Deleteable_Where_Expression_Complex(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Deleteable<TestUser>()
            .Where(x => x.Age > 20 && x.IsActive)
            .ToSql();
        Assert.Contains("AND", sql);
    }

    #endregion

    #region Deleteable - As

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Deleteable_As_UsesCustomTableName(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Deleteable<TestUser>()
            .As("custom_delete_table")
            .Where(x => x.Id == 1)
            .ToSql();
        Assert.Contains(db.DbProvider.QuoteName("custom_delete_table"), sql);
        Assert.DoesNotContain(db.DbProvider.QuoteName("test_user"), sql);
    }

    #endregion

    #region Deleteable - SetUseParameterized

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Deleteable_SetUseParameterized_True_GeneratesParameters(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var deleteable = db.Deleteable<TestUser>().Where(x => x.Age > 20);
        deleteable.SetUseParameterized(true);

        var (sql, parameters) = deleteable.ToSql();

        Assert.Contains("DELETE FROM", sql);
        Assert.NotEmpty(parameters);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Deleteable_SetUseParameterized_False_InlineValues(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var deleteable = db.Deleteable<TestUser>().Where(x => x.Age > 20);
        deleteable.SetUseParameterized(false);
        var data = deleteable.ToSql();
        var (sql, parameters) = deleteable.ToSqlString(data.Sql, data.Parameters);

        Assert.Contains("DELETE FROM", sql);
        Assert.Empty(parameters);
    }

    #endregion

    #region Deleteable - Composite Primary Key

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Deleteable_CompositePK_ByEntity_UsesAllPKs(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var order = new TestOrder { OrderId = 1, ProductId = 100, OrderName = "Test", Amount = 9.99m };
        var (sql, parameters) = db.Deleteable(order).ToSql();

        Assert.Contains("DELETE FROM", sql);
        Assert.Contains("WHERE", sql);
        Assert.Contains(db.DbProvider.QuoteName("OrderId"), sql);
        Assert.Contains(db.DbProvider.QuoteName("ProductId"), sql);
        Assert.Equal(2, parameters.Count);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Deleteable_CompositePK_WhereExpression_UsesAllPKs(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, parameters) = db.Deleteable<TestOrder>()
            .Where(x => x.OrderId == 1 && x.ProductId == 100)
            .ToSql();

        Assert.Contains("DELETE FROM", sql);
        Assert.Contains("WHERE", sql);
        Assert.Contains("AND", sql);
    }

    #endregion

    #region Deleteable - In with Different Types

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Deleteable_In_EmptyList_GeneratesFalseCondition(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var emptyIds = Array.Empty<int>();
        var (sql, _) = db.Deleteable<TestUser>()
            .In(emptyIds)
            .ToSql();

        Assert.Contains("1=0", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Deleteable_In_SingleValue(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, parameters) = db.Deleteable<TestUser>()
            .In(1)
            .ToSql();

        Assert.Contains("=", sql);
        Assert.Single(parameters);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Deleteable_In_LargeList_GeneratesInClause(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var ids = Enumerable.Range(1, 100).ToArray();
        var (sql, parameters) = db.Deleteable<TestUser>()
            .In(ids)
            .ToSql();

        Assert.Contains("IN", sql);
        Assert.Equal(100, parameters.Count);
    }

    #endregion

    #region Deleteable - Where Expression Variations

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Deleteable_Where_Expression_Or(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Deleteable<TestUser>()
            .Where(x => x.Age < 20 || x.Age > 50)
            .ToSql();

        Assert.Contains("OR", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Deleteable_Where_Expression_StartsWith(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Deleteable<TestUser>()
            .Where(x => x.Name!.StartsWith("Test"))
            .ToSql();

        Assert.Contains("LIKE", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Deleteable_Where_Expression_EndsWith(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Deleteable<TestUser>()
            .Where(x => x.Name!.EndsWith("Test"))
            .ToSql();

        Assert.Contains("LIKE", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Deleteable_Where_Expression_Equality(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, parameters) = db.Deleteable<TestUser>()
            .Where(x => x.Id == 5)
            .ToSql();

        Assert.Contains("=", sql);
        Assert.Single(parameters);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Deleteable_Where_Expression_NotEqual(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Deleteable<TestUser>()
            .Where(x => x.Id != 5)
            .ToSql();

        Assert.Contains("<>", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Deleteable_Where_Expression_LessThanOrEqual(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Deleteable<TestUser>()
            .Where(x => x.Age <= 30)
            .ToSql();

        Assert.Contains("<=", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Deleteable_Where_Expression_GreaterThanOrEqual(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Deleteable<TestUser>()
            .Where(x => x.Age >= 30)
            .ToSql();

        Assert.Contains(">=", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Deleteable_Where_Expression_IsNull(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Deleteable<TestUser>()
            .Where(x => x.NullableAge == null)
            .ToSql();

        Assert.Contains("IS NULL", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Deleteable_Where_Expression_IsNotNull(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Deleteable<TestUser>()
            .Where(x => x.NullableAge != null)
            .ToSql();

        Assert.Contains("IS NOT NULL", sql);
    }

    #endregion

    #region Deleteable - Multiple Where Clauses

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Deleteable_MultipleWhere_CombinedWithAnd(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, parameters) = db.Deleteable<TestUser>()
            .Where(x => x.Age > 20)
            .Where(x => x.IsActive)
            .ToSql();

        Assert.Contains("AND", sql);
        Assert.Equal(2, parameters.Count);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Deleteable_WhereString_MultipleConditions(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var ageColumn = db.DbProvider.QuoteName("Age");
        var (sql, parameters) = db.Deleteable<TestUser>()
            .Where($"{ageColumn} > @age", ("@age", 20))
            .Where($"{ageColumn} < @maxAge", ("@maxAge", 50))
            .ToSql();

        Assert.Contains("AND", sql);
        Assert.Equal(2, parameters.Count);
    }

    #endregion

    #region Deleteable - Edge Cases

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Deleteable_NoWhere_DeletesAll(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, parameters) = db.Deleteable<TestUser>().ToSql();

        Assert.Contains("DELETE FROM", sql);
        Assert.DoesNotContain("WHERE", sql);
        Assert.Empty(parameters);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Deleteable_ByEntity_UsesPrimaryKey(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var user = new TestUser { Id = 42, Name = "Test", Age = 25, Score = 90, IsActive = true, CreateTime = DateTime.UtcNow, Status = TestStatus.Active };
        var (sql, parameters) = db.Deleteable(user).ToSql();

        Assert.Contains("WHERE", sql);
        Assert.Contains(db.DbProvider.QuoteName("Id"), sql);
        Assert.Single(parameters);
    }

    #endregion
}
