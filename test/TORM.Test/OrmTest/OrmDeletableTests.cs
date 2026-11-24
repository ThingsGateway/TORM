using Xunit;

using DatabaseType = TORM.DatabaseType;

namespace TGateway.Test.OrmTest;

public class OrmDeletableTests : OrmTestBase
{
    #region Deletable - ToSql

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Deletable_ToSqlString_ByEntity(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var user = CreateTestUser();
        var (sql, parameters) = db.Deletable(user).ToSql();
        Assert.Contains("DELETE FROM", sql);
        Assert.Contains(db.DbProvider.QuoteName("test_user"), sql);
        Assert.Contains("WHERE", sql);
        Assert.NotEmpty(parameters);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Deletable_ToSqlString_NoCondition(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, parameters) = db.Deletable<TestUser>().ToSql();
        Assert.Contains("DELETE FROM", sql);
        Assert.Contains(db.DbProvider.QuoteName("test_user"), sql);
        Assert.DoesNotContain("WHERE", sql);
        Assert.Empty(parameters);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Deletable_Where_String(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var ageColumn = db.DbProvider.QuoteName("Age");
        var (sql, parameters) = db.Deletable<TestUser>()
            .Where($"{ageColumn} > @age", ("@age", 20))
            .ToSql();
        Assert.Contains("WHERE", sql);
        Assert.Contains($"{ageColumn} > @age", sql);
        Assert.Single(parameters);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Deletable_Where_Expression(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, parameters) = db.Deletable<TestUser>()
            .Where(x => x.Age > 20)
            .ToSql();
        Assert.Contains("WHERE", sql);
        Assert.Contains(">", sql);
        Assert.NotEmpty(parameters);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Deletable_In_SinglePK(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, parameters) = db.Deletable<TestUser>()
            .In(1, 2, 3)
            .ToSql();
        Assert.Contains("IN", sql);
        Assert.Equal(3, parameters.Count);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Deletable_Where_Expression_Like(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Deletable<TestUser>()
            .Where(x => x.Name!.Contains("test"))
            .ToSql();
        Assert.Contains("LIKE", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Deletable_Where_Expression_Complex(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Deletable<TestUser>()
            .Where(x => x.Age > 20 && x.IsActive)
            .ToSql();
        Assert.Contains("AND", sql);
    }

    #endregion

    #region Deletable - As

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Deletable_As_UsesCustomTableName(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Deletable<TestUser>()
            .As("custom_delete_table")
            .Where(x => x.Id == 1)
            .ToSql();
        Assert.Contains(db.DbProvider.QuoteName("custom_delete_table"), sql);
        Assert.DoesNotContain(db.DbProvider.QuoteName("test_user"), sql);
    }

    #endregion

    #region Deletable - SetUseParameterized

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Deletable_SetUseParameterized_True_GeneratesParameters(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var deletable = db.Deletable<TestUser>().Where(x => x.Age > 20);
        deletable.SetUseParameterized(true);

        var (sql, parameters) = deletable.ToSql();

        Assert.Contains("DELETE FROM", sql);
        Assert.NotEmpty(parameters);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Deletable_SetUseParameterized_False_InlineValues(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var deletable = db.Deletable<TestUser>().Where(x => x.Age > 20);
        deletable.SetUseParameterized(false);
        var data = deletable.ToSql();
        var (sql, parameters) = deletable.ToSqlString(data.Sql, data.Parameters);

        Assert.Contains("DELETE FROM", sql);
        Assert.Empty(parameters);
    }

    #endregion

    #region Deletable - Composite Primary Key

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Deletable_CompositePK_ByEntity_UsesAllPKs(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var order = new TestOrder { OrderId = 1, ProductId = 100, OrderName = "Test", Amount = 9.99m };
        var (sql, parameters) = db.Deletable(order).ToSql();

        Assert.Contains("DELETE FROM", sql);
        Assert.Contains("WHERE", sql);
        Assert.Contains(db.DbProvider.QuoteName("OrderId"), sql);
        Assert.Contains(db.DbProvider.QuoteName("ProductId"), sql);
        Assert.Equal(2, parameters.Count);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Deletable_CompositePK_WhereExpression_UsesAllPKs(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, parameters) = db.Deletable<TestOrder>()
            .Where(x => x.OrderId == 1 && x.ProductId == 100)
            .ToSql();

        Assert.Contains("DELETE FROM", sql);
        Assert.Contains("WHERE", sql);
        Assert.Contains("AND", sql);
    }

    #endregion

    #region Deletable - In with Different Types

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Deletable_In_EmptyList_GeneratesFalseCondition(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var emptyIds = Array.Empty<int>();
        var (sql, _) = db.Deletable<TestUser>()
            .In(emptyIds)
            .ToSql();

        Assert.Contains("1=0", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Deletable_In_SingleValue(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, parameters) = db.Deletable<TestUser>()
            .In(1)
            .ToSql();

        Assert.Contains("=", sql);
        Assert.Single(parameters);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Deletable_In_LargeList_GeneratesInClause(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var ids = Enumerable.Range(1, 100).ToArray();
        var (sql, parameters) = db.Deletable<TestUser>()
            .In(ids)
            .ToSql();

        Assert.Contains("IN", sql);
        Assert.Equal(100, parameters.Count);
    }

    #endregion

    #region Deletable - Where Expression Variations

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Deletable_Where_Expression_Or(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Deletable<TestUser>()
            .Where(x => x.Age < 20 || x.Age > 50)
            .ToSql();

        Assert.Contains("OR", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Deletable_Where_Expression_StartsWith(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Deletable<TestUser>()
            .Where(x => x.Name!.StartsWith("Test"))
            .ToSql();

        Assert.Contains("LIKE", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Deletable_Where_Expression_EndsWith(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Deletable<TestUser>()
            .Where(x => x.Name!.EndsWith("Test"))
            .ToSql();

        Assert.Contains("LIKE", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Deletable_Where_Expression_Equality(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, parameters) = db.Deletable<TestUser>()
            .Where(x => x.Id == 5)
            .ToSql();

        Assert.Contains("=", sql);
        Assert.Single(parameters);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Deletable_Where_Expression_NotEqual(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Deletable<TestUser>()
            .Where(x => x.Id != 5)
            .ToSql();

        Assert.Contains("<>", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Deletable_Where_Expression_LessThanOrEqual(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Deletable<TestUser>()
            .Where(x => x.Age <= 30)
            .ToSql();

        Assert.Contains("<=", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Deletable_Where_Expression_GreaterThanOrEqual(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Deletable<TestUser>()
            .Where(x => x.Age >= 30)
            .ToSql();

        Assert.Contains(">=", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Deletable_Where_Expression_IsNull(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Deletable<TestUser>()
            .Where(x => x.NullableAge == null)
            .ToSql();

        Assert.Contains("IS NULL", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Deletable_Where_Expression_IsNotNull(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Deletable<TestUser>()
            .Where(x => x.NullableAge != null)
            .ToSql();

        Assert.Contains("IS NOT NULL", sql);
    }

    #endregion

    #region Deletable - Multiple Where Clauses

    /// <summary>组合删除保留年龄参数与布尔真值谓词，防止任一条件被遗漏或错误合并。</summary>
    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Deletable_MultipleWhere_CombinedWithAnd(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, parameters) = db.Deletable<TestUser>()
            .Where(x => x.Age > 20)
            .Where(x => x.IsActive)
            .ToSql();

        var parameter = Assert.Single(parameters);
        Assert.Equal(20, parameter.Value);
        Assert.Contains($"{db.DbProvider.QuoteName("Age")} > {parameter.Key}", sql);
        Assert.Contains($"AND ({db.DbProvider.QuoteName("IsActive")} = {db.DbProvider.DbBind.FormatSqlValue(true)})", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Deletable_WhereString_MultipleConditions(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var ageColumn = db.DbProvider.QuoteName("Age");
        var (sql, parameters) = db.Deletable<TestUser>()
            .Where($"{ageColumn} > @age", ("@age", 20))
            .Where($"{ageColumn} < @maxAge", ("@maxAge", 50))
            .ToSql();

        Assert.Contains("AND", sql);
        Assert.Equal(2, parameters.Count);
    }

    #endregion

    #region Deletable - Edge Cases

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Deletable_NoWhere_DeletesAll(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, parameters) = db.Deletable<TestUser>().ToSql();

        Assert.Contains("DELETE FROM", sql);
        Assert.DoesNotContain("WHERE", sql);
        Assert.Empty(parameters);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Deletable_ByEntity_UsesPrimaryKey(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var user = new TestUser { Id = 42, Name = "Test", Age = 25, Score = 90, IsActive = true, CreateTime = DateTime.UtcNow, Status = TestStatus.Active };
        var (sql, parameters) = db.Deletable(user).ToSql();

        Assert.Contains("WHERE", sql);
        Assert.Contains(db.DbProvider.QuoteName("Id"), sql);
        Assert.Single(parameters);
    }

    #endregion
}
