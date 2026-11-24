using System.Text.Json;

using Xunit;

using DatabaseType = TORM.DatabaseType;

namespace TGateway.Test.OrmTest;

public class OrmQueryableTests : OrmTestBase
{
    #region Queryable - ToSql Basic

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_ToSqlString_NoConditions(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, parameters) = db.Queryable<TestUser>().ToSql();
        Assert.Contains("SELECT", sql);
        Assert.Contains(db.DbProvider.QuoteName("test_user"), sql);
        Assert.Contains(db.DbProvider.QuoteName("user_name"), sql);
        Assert.DoesNotContain("WHERE", sql);
        Assert.Empty(parameters);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_ToSqlString_Select_String(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Queryable<TestUser>().Select("Name", "Age").ToSql();
        Assert.Contains(db.DbProvider.QuoteName("user_name"), sql);
        Assert.Contains(db.DbProvider.QuoteName("Age"), sql);
        Assert.DoesNotContain(db.DbProvider.QuoteName("Score"), sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_ToSqlString_Select_Expression(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Queryable<TestUser>().Select(x => new { x.Name, x.Age }).ToSql();
        Assert.Contains(db.DbProvider.QuoteName("user_name"), sql);
        Assert.Contains(db.DbProvider.QuoteName("Age"), sql);
        Assert.DoesNotContain(db.DbProvider.QuoteName("Score"), sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_ToSqlString_IgnoredField_NotInSelect(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Queryable<TestUser>().ToSql();
        Assert.DoesNotContain("IgnoredField", sql);
    }

    #endregion

    #region Queryable - Where String

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_Where_String(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var ageColumn = db.DbProvider.QuoteName("Age");
        var (sql, parameters) = db.Queryable<TestUser>()
            .Where($"{ageColumn} > @age", ("@age", 20))
            .ToSql();
        Assert.Contains("WHERE", sql);
        Assert.Contains($"{ageColumn} > @age", sql);
        Assert.Single(parameters);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_Where_MultipleString(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var ageColumn = db.DbProvider.QuoteName("Age");
        var scoreColumn = db.DbProvider.QuoteName("Score");
        var (sql, _) = db.Queryable<TestUser>()
            .Where($"{ageColumn} > 20")
            .Where($"{scoreColumn} < 100")
            .ToSql();
        Assert.Contains("AND", sql);
    }

    #endregion

    #region Queryable - Where Expression (all ConditionalType patterns)

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_Where_Expression_Equal(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, parameters) = db.Queryable<TestUser>().Where(x => x.Age == 25).ToSql();
        Assert.Contains(db.DbProvider.QuoteName("Age"), sql);
        Assert.Contains("=", sql);
        Assert.Single(parameters);
        Assert.Equal(25, parameters.First().Value);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_Where_Expression_NotEqual(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, parameters) = db.Queryable<TestUser>().Where(x => x.Age != 25).ToSql();
        Assert.Contains("<>", sql);
        Assert.Single(parameters);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_Where_Expression_GreaterThan(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Queryable<TestUser>().Where(x => x.Age > 20).ToSql();
        Assert.Contains(">", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_Where_Expression_GreaterThanOrEqual(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Queryable<TestUser>().Where(x => x.Age >= 20).ToSql();
        Assert.Contains(">=", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_Where_Expression_LessThan(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Queryable<TestUser>().Where(x => x.Age < 30).ToSql();
        Assert.Contains("<", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_Where_Expression_LessThanOrEqual(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Queryable<TestUser>().Where(x => x.Age <= 30).ToSql();
        Assert.Contains("<=", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_Where_Expression_Like_Contains(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, parameters) = db.Queryable<TestUser>().Where(x => x.Name!.Contains("Ali")).ToSql();
        Assert.Contains("LIKE", sql);
        Assert.Single(parameters);
        Assert.Equal("%Ali%", parameters.First().Value);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_Where_Expression_LikeLeft_StartsWith(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, parameters) = db.Queryable<TestUser>().Where(x => x.Name!.StartsWith("Ali")).ToSql();
        Assert.Contains("LIKE", sql);
        Assert.Single(parameters);
        Assert.Equal("Ali%", parameters.First().Value);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_Where_Expression_LikeRight_EndsWith(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, parameters) = db.Queryable<TestUser>().Where(x => x.Name!.EndsWith("ce")).ToSql();
        Assert.Contains("LIKE", sql);
        Assert.Single(parameters);
        Assert.Equal("%ce", parameters.First().Value);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_Where_Expression_In_ListContains(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var ids = new List<int> { 1, 2, 3 };
        var (sql, parameters) = db.Queryable<TestUser>().Where(x => ids.Contains(x.Age)).ToSql();
        Assert.Contains("IN", sql);
        Assert.Equal(3, parameters.Count);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_Where_Expression_IsNullOrEmpty(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Queryable<TestUser>().Where(x => string.IsNullOrEmpty(x.Name)).ToSql();
        Assert.Contains("IS NULL", sql);
        Assert.Contains("= ''", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_Where_Expression_EqualNull(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Queryable<TestUser>().Where(x => x.Name == null).ToSql();
        Assert.Contains("IS NULL", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_Where_Expression_IsNot_NotNull(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Queryable<TestUser>().Where(x => x.Name != null).ToSql();
        Assert.Contains("IS NOT NULL", sql);
    }

    /// <summary>正布尔谓词使用当前方言的真值字面量，不额外占用绑定参数。</summary>
    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_Where_Expression_BoolMember_True(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, parameters) = db.Queryable<TestUser>().Where(x => x.IsActive).ToSql();
        Assert.Contains($"{db.DbProvider.QuoteName("IsActive")} = {db.DbProvider.DbBind.FormatSqlValue(true)}", sql);
        Assert.Empty(parameters);
    }

    /// <summary>反布尔谓词必须比较同一列的假值，不能丢失否定语义或新增参数。</summary>
    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_Where_Expression_BoolMember_Not(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, parameters) = db.Queryable<TestUser>().Where(x => !x.IsActive).ToSql();
        Assert.Contains($"{db.DbProvider.QuoteName("IsActive")} = {db.DbProvider.DbBind.FormatSqlValue(false)}", sql);
        Assert.Empty(parameters);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_Where_Expression_AndAlso(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, parameters) = db.Queryable<TestUser>().Where(x => x.Age > 20 && x.Score > 80).ToSql();
        Assert.Contains("AND", sql);
        Assert.Equal(2, parameters.Count);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_Where_Expression_OrElse(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, parameters) = db.Queryable<TestUser>().Where(x => x.Age < 20 || x.Score > 90).ToSql();
        Assert.Contains("OR", sql);
        Assert.Equal(2, parameters.Count);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_Where_Expression_Complex_Nested(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, parameters) = db.Queryable<TestUser>()
            .Where(x => (x.Age > 20 && x.Score > 80) || x.Name!.Contains("Ali"))
            .ToSql();
        Assert.Contains("AND", sql);
        Assert.Contains("OR", sql);
        Assert.Contains("LIKE", sql);
        Assert.Equal(3, parameters.Count);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_Where_Expression_ClosureVariable(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var minAge = 25;
        var (sql, parameters) = db.Queryable<TestUser>().Where(x => x.Age >= minAge).ToSql();
        Assert.Contains(">=", sql);
        Assert.Single(parameters);
        Assert.Equal(25, parameters.First().Value);
    }

    #endregion

    #region Queryable - ToHashSetAsync

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_ToHashSetAsync_GeneratesCorrectSql(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Queryable<TestUser>().ToSql();
        Assert.Contains("SELECT", sql);
    }

    #endregion

    #region Queryable - ConditionalModel Expression Where

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_Where_ConditionalModel_Equal(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var filter = new ConditionalModel
        {
            FieldName = "Age",
            FieldValue = JsonSerializer.SerializeToElement(25),
            ConditionalType = ConditionalType.Equal
        };
        var lambda = filter.GetFilterLambda<TestUser>();
        var (sql, parameters) = db.Queryable<TestUser>().Where(lambda).ToSql();
        Assert.Contains(db.DbProvider.QuoteName("Age"), sql);
        Assert.NotEmpty(parameters);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_Where_ConditionalModel_NoEqual(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var filter = new ConditionalModel
        {
            FieldName = "Age",
            FieldValue = JsonSerializer.SerializeToElement(25),
            ConditionalType = ConditionalType.NoEqual
        };
        var lambda = filter.GetFilterLambda<TestUser>();
        var (sql, _) = db.Queryable<TestUser>().Where(lambda).ToSql();
        Assert.Contains("<>", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_Where_ConditionalModel_GreaterThan(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var filter = new ConditionalModel
        {
            FieldName = "Score",
            FieldValue = JsonSerializer.SerializeToElement(80.0),
            ConditionalType = ConditionalType.GreaterThan
        };
        var lambda = filter.GetFilterLambda<TestUser>();
        var (sql, _) = db.Queryable<TestUser>().Where(lambda).ToSql();
        Assert.Contains(">", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_Where_ConditionalModel_GreaterThanOrEqual(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var filter = new ConditionalModel
        {
            FieldName = "Score",
            FieldValue = JsonSerializer.SerializeToElement(80.0),
            ConditionalType = ConditionalType.GreaterThanOrEqual
        };
        var lambda = filter.GetFilterLambda<TestUser>();
        var (sql, _) = db.Queryable<TestUser>().Where(lambda).ToSql();
        Assert.Contains(">=", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_Where_ConditionalModel_LessThan(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var filter = new ConditionalModel
        {
            FieldName = "Score",
            FieldValue = JsonSerializer.SerializeToElement(80.0),
            ConditionalType = ConditionalType.LessThan
        };
        var lambda = filter.GetFilterLambda<TestUser>();
        var (sql, _) = db.Queryable<TestUser>().Where(lambda).ToSql();
        Assert.Contains("<", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_Where_ConditionalModel_LessThanOrEqual(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var filter = new ConditionalModel
        {
            FieldName = "Score",
            FieldValue = JsonSerializer.SerializeToElement(80.0),
            ConditionalType = ConditionalType.LessThanOrEqual
        };
        var lambda = filter.GetFilterLambda<TestUser>();
        var (sql, _) = db.Queryable<TestUser>().Where(lambda).ToSql();
        Assert.Contains("<=", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_Where_ConditionalModel_Like(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var filter = new ConditionalModel
        {
            FieldName = "Name",
            FieldValue = JsonSerializer.SerializeToElement("Ali"),
            ConditionalType = ConditionalType.Like
        };
        var lambda = filter.GetFilterLambda<TestUser>();
        var (sql, _) = db.Queryable<TestUser>().Where(lambda).ToSql();
        Assert.Contains("LIKE", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_Where_ConditionalModel_NoLike(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var filter = new ConditionalModel
        {
            FieldName = "Name",
            FieldValue = JsonSerializer.SerializeToElement("Ali"),
            ConditionalType = ConditionalType.NoLike
        };
        var lambda = filter.GetFilterLambda<TestUser>();
        var (sql, _) = db.Queryable<TestUser>().Where(lambda).ToSql();
        Assert.Contains("NOT", sql);
        Assert.Contains("LIKE", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_Where_ConditionalModel_LikeLeft(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var filter = new ConditionalModel
        {
            FieldName = "Name",
            FieldValue = JsonSerializer.SerializeToElement("Ali"),
            ConditionalType = ConditionalType.LikeLeft
        };
        var lambda = filter.GetFilterLambda<TestUser>();
        var (sql, _) = db.Queryable<TestUser>().Where(lambda).ToSql();
        Assert.Contains("LIKE", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_Where_ConditionalModel_LikeRight(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var filter = new ConditionalModel
        {
            FieldName = "Name",
            FieldValue = JsonSerializer.SerializeToElement("ce"),
            ConditionalType = ConditionalType.LikeRight
        };
        var lambda = filter.GetFilterLambda<TestUser>();
        var (sql, _) = db.Queryable<TestUser>().Where(lambda).ToSql();
        Assert.Contains("LIKE", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_Where_ConditionalModel_In(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var filter = new ConditionalModel
        {
            FieldName = "Age",
            FieldValue = JsonSerializer.SerializeToElement(new[] { 25, 30 }),
            ConditionalType = ConditionalType.In
        };
        var lambda = filter.GetFilterLambda<TestUser>();
        var (sql, _) = db.Queryable<TestUser>().Where(lambda).ToSql();
        Assert.Contains("IN", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_Where_ConditionalModel_NotIn(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var filter = new ConditionalModel
        {
            FieldName = "Age",
            FieldValue = JsonSerializer.SerializeToElement(new[] { 25, 30 }),
            ConditionalType = ConditionalType.NotIn
        };
        var lambda = filter.GetFilterLambda<TestUser>();
        var (sql, _) = db.Queryable<TestUser>().Where(lambda).ToSql();
        Assert.Contains("NOT", sql);
        Assert.Contains("IN", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_Where_ConditionalModel_IsNullOrEmpty(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var filter = new ConditionalModel
        {
            FieldName = "Name",
            ConditionalType = ConditionalType.IsNullOrEmpty
        };
        var lambda = filter.GetFilterLambda<TestUser>();
        var (sql, _) = db.Queryable<TestUser>().Where(lambda).ToSql();
        Assert.Contains("IS NULL", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_Where_ConditionalModel_EqualNull(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var filter = new ConditionalModel
        {
            FieldName = "Name",
            ConditionalType = ConditionalType.EqualNull
        };
        var lambda = filter.GetFilterLambda<TestUser>();
        var (sql, _) = db.Queryable<TestUser>().Where(lambda).ToSql();
        Assert.Contains("IS NULL", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_Where_ConditionalModel_IsNot(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var filter = new ConditionalModel
        {
            FieldName = "Name",
            ConditionalType = ConditionalType.IsNot
        };
        var lambda = filter.GetFilterLambda<TestUser>();
        var (sql, _) = db.Queryable<TestUser>().Where(lambda).ToSql();
        Assert.Contains("IS NOT NULL", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_Where_ConditionalModel_InLike(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var filter = new ConditionalModel
        {
            FieldName = "Name",
            FieldValue = JsonSerializer.SerializeToElement(new[] { "Ali", "Bob" }),
            ConditionalType = ConditionalType.InLike
        };
        var lambda = filter.GetFilterLambda<TestUser>();
        var (sql, _) = db.Queryable<TestUser>().Where(lambda).ToSql();
        Assert.Contains("LIKE", sql);
        Assert.Contains("OR", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_Where_ConditionalModel_Range(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var filter = new ConditionalModel
        {
            FieldName = "Age",
            FieldValue = JsonSerializer.SerializeToElement(new[] { 20, 30 }),
            ConditionalType = ConditionalType.Range
        };
        var lambda = filter.GetFilterLambda<TestUser>();
        var (sql, _) = db.Queryable<TestUser>().Where(lambda).ToSql();
        Assert.Contains(">=", sql);
        Assert.Contains("<=", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_Where_ConditionalModel_Custom(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var filter = new ConditionalModel
        {
            FieldName = "Age",
            FieldValue = JsonSerializer.SerializeToElement(25),
            ConditionalType = ConditionalType.Custom
        };
        var lambda = filter.GetFilterLambda<TestUser>();
        var (sql, _) = db.Queryable<TestUser>().Where(lambda).ToSql();
        Assert.Contains("1=1", sql);
    }

    #endregion

    #region Queryable - ConditionalModel Nested (子条件 And/Or)

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_Where_ConditionalModel_Nested_And(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var filter = new ConditionalModel
        {
            WhereType = WhereType.And,
            ConditionalModels =
            [
                new() { FieldName = "Age", FieldValue = JsonSerializer.SerializeToElement(20), ConditionalType = ConditionalType.GreaterThan },
                new() { FieldName = "Score", FieldValue = JsonSerializer.SerializeToElement(80.0), ConditionalType = ConditionalType.LessThanOrEqual },
            ]
        };
        var lambda = filter.GetFilterLambda<TestUser>();
        var (sql, _) = db.Queryable<TestUser>().Where(lambda).ToSql();
        Assert.Contains("AND", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_Where_ConditionalModel_Nested_Or(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var filter = new ConditionalModel
        {
            WhereType = WhereType.Or,
            ConditionalModels =
            [
                new() { FieldName = "Age", FieldValue = JsonSerializer.SerializeToElement(25), ConditionalType = ConditionalType.Equal },
                new() { FieldName = "Name", FieldValue = JsonSerializer.SerializeToElement("Bob"), ConditionalType = ConditionalType.Equal },
            ]
        };
        var lambda = filter.GetFilterLambda<TestUser>();
        var (sql, _) = db.Queryable<TestUser>().Where(lambda).ToSql();
        Assert.Contains("OR", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_Where_ConditionalModel_DeepNested(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var filter = new ConditionalModel
        {
            WhereType = WhereType.And,
            ConditionalModels =
            [
                new()
                {
                    WhereType = WhereType.Or,
                    ConditionalModels =
                    [
                        new() { FieldName = "Age", FieldValue = JsonSerializer.SerializeToElement(25), ConditionalType = ConditionalType.Equal },
                        new() { FieldName = "Age", FieldValue = JsonSerializer.SerializeToElement(30), ConditionalType = ConditionalType.Equal },
                    ]
                },
                new() { FieldName = "Name", FieldValue = JsonSerializer.SerializeToElement("Ali"), ConditionalType = ConditionalType.Like },
            ]
        };
        var lambda = filter.GetFilterLambda<TestUser>();
        var (sql, _) = db.Queryable<TestUser>().Where(lambda).ToSql();
        Assert.Contains("AND", sql);
        Assert.Contains("OR", sql);
        Assert.Contains("LIKE", sql);
    }

    #endregion

    #region Queryable - OrderBy

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_OrderBy_String(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Queryable<TestUser>().OrderBy("Age").ToSql();
        Assert.Contains("ORDER BY", sql);
        Assert.Contains($"{db.DbProvider.QuoteName("Age")} ASC", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_OrderBy_Expression(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Queryable<TestUser>().OrderBy(x => x.Age).ToSql();
        Assert.Contains("ORDER BY", sql);
        Assert.Contains($"{db.DbProvider.QuoteName("Age")} ASC", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_OrderByDescending_String(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Queryable<TestUser>().OrderByDescending("Score").ToSql();
        Assert.Contains("ORDER BY", sql);
        Assert.Contains($"{db.DbProvider.QuoteName("Score")} DESC", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_OrderByDescending_Expression(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Queryable<TestUser>().OrderByDescending(x => x.Score).ToSql();
        Assert.Contains("ORDER BY", sql);
        Assert.Contains($"{db.DbProvider.QuoteName("Score")} DESC", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_OrderBy_MultipleFields_Chained(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Queryable<TestUser>()
            .OrderBy(x => x.Age)
            .OrderByDescending(x => x.Score)
            .ToSql();
        Assert.Contains("ORDER BY", sql);
        Assert.Contains($"{db.DbProvider.QuoteName("Age")} ASC", sql);
        Assert.Contains($"{db.DbProvider.QuoteName("Score")} DESC", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_OrderBy_MultipleFields_Expression_NewAnonymous(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Queryable<TestUser>()
            .OrderBy(x => new { x.Age, x.Name })
            .ToSql();
        Assert.Contains("ORDER BY", sql);
        Assert.Contains($"{db.DbProvider.QuoteName("Age")} ASC", sql);
        Assert.Contains($"{db.DbProvider.QuoteName("user_name")} ASC", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_OrderBy_ListString_SortField(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var sortFields = new List<string> { "Age asc", "Name desc" };
        var (sql, _) = db.Queryable<TestUser>()
            .OrderBy(sortFields)
            .ToSql();
        Assert.Contains("ORDER BY", sql);
        Assert.Contains($"{db.DbProvider.QuoteName("Age")} ASC", sql);
        Assert.Contains($"{db.DbProvider.QuoteName("user_name")} DESC", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_OrderBy_ListString_DefaultAsc(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var sortFields = new List<string> { "Age" };
        var (sql, _) = db.Queryable<TestUser>()
            .OrderBy(sortFields)
            .ToSql();
        Assert.Contains($"{db.DbProvider.QuoteName("Age")} ASC", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_OrderBy_ListString_CaseInsensitive(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var sortFields = new List<string> { "age DESC", "name ASC" };
        var (sql, _) = db.Queryable<TestUser>()
            .OrderBy(sortFields)
            .ToSql();
        Assert.Contains($"{db.DbProvider.QuoteName("Age")} DESC", sql);
        Assert.Contains($"{db.DbProvider.QuoteName("user_name")} ASC", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_OrderBy_ListString_Empty(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Queryable<TestUser>()
            .OrderBy(new List<string>())
            .ToSql();
        Assert.DoesNotContain("ORDER BY", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_OrderBy_ListString_SkipsInvalidFields(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var sortFields = new List<string> { "NonExistentField desc", "Age asc" };
        var (sql, _) = db.Queryable<TestUser>()
            .OrderBy(sortFields)
            .ToSql();
        Assert.Contains($"{db.DbProvider.QuoteName("Age")} ASC", sql);
        Assert.DoesNotContain("NonExistentField", sql);
    }

    #endregion

    #region Queryable - Take / Skip / Paging

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_Take(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Queryable<TestUser>().Take(10).ToSql();
        AssertPagingSql(dbType, sql, 0, 10);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_Skip(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Queryable<TestUser>().Skip(5).ToSql();
        AssertPagingSql(dbType, sql, 5, -1);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_TakeAndSkip(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Queryable<TestUser>().Skip(10).Take(20).ToSql();
        AssertPagingSql(dbType, sql, 10, 20);
    }

    #endregion

    #region Queryable - As

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_As_UsesCustomTableName(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Queryable<TestUser>()
            .As("custom_query_table")
            .ToSql();
        Assert.Contains(db.DbProvider.QuoteName("custom_query_table"), sql);
        Assert.DoesNotContain(db.DbProvider.QuoteName("test_user"), sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_As_WithWhere_UsesCustomTableName(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Queryable<TestUser>()
            .As("custom_query_table")
            .Where(x => x.Age > 20)
            .ToSql();
        Assert.Contains(db.DbProvider.QuoteName("custom_query_table"), sql);
        Assert.Contains("WHERE", sql);
    }

    #endregion

    #region Queryable - SetUseParameterized

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_SetUseParameterized_True_GeneratesParameters(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var queryable = db.Queryable<TestUser>().Where(x => x.Age > 20);
        queryable.SetUseParameterized(true);

        var (sql, parameters) = queryable.ToSql();

        Assert.Contains("SELECT", sql);
        Assert.NotEmpty(parameters);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_SetUseParameterized_False_InlineValues(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var queryable = db.Queryable<TestUser>().Where(x => x.Name == "TestName");
        queryable.SetUseParameterized(false);
        var data = queryable.ToSql();
        var (sql, parameters) = queryable.ToSqlString(data.Sql, data.Parameters);

        Assert.Contains("SELECT", sql);
        Assert.Contains("'TestName'", sql);
        Assert.Empty(parameters);
    }

    #endregion

    #region Queryable - Edge Cases

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_Where_EmptyInList_GeneratesFalseCondition(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var emptyList = new List<int>();
        var (sql, _) = db.Queryable<TestUser>()
            .Where(x => emptyList.Contains(x.Id))
            .ToSql();

        Assert.Contains("1=0", sql);
    }

    /// <summary>多个筛选条件保留合取关系，只有年龄与模糊匹配值需要参数化。</summary>
    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_Where_MultipleWhereClauses_CombinedWithAnd(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, parameters) = db.Queryable<TestUser>()
            .Where(x => x.Age > 20)
            .Where(x => x.IsActive)
            .Where(x => x.Name!.Contains("test"))
            .ToSql();

        Assert.Equal(2, parameters.Count);
        var ageParameter = Assert.Single(parameters, parameter => Equals(parameter.Value, 20));
        var nameParameter = Assert.Single(parameters, parameter => Equals(parameter.Value, "%test%"));
        Assert.Contains($"{db.DbProvider.QuoteName("Age")} > {ageParameter.Key}", sql);
        Assert.Contains($"AND ({db.DbProvider.QuoteName("IsActive")} = {db.DbProvider.DbBind.FormatSqlValue(true)})", sql);
        Assert.Contains($"AND ({db.DbProvider.QuoteName("user_name")} LIKE {nameParameter.Key}", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_Select_EmptyColumns_SelectsAll(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Queryable<TestUser>()
            .Select()
            .ToSql();

        Assert.Contains("SELECT", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_OrderBy_WithPaging_OrderByBeforeLimit(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Queryable<TestUser>()
            .OrderBy(x => x.Age)
            .Skip(10)
            .Take(20)
            .ToSql();

        var orderByIndex = sql.IndexOf("ORDER BY", StringComparison.OrdinalIgnoreCase);
        var limitIndex = sql.IndexOf(db.DbProvider.DatabaseType == DatabaseType.SqlServer ? "OFFSET" : "LIMIT", StringComparison.OrdinalIgnoreCase);

        Assert.True(orderByIndex > 0);
        Assert.True(limitIndex > orderByIndex);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_Skip_WithoutTake_OnlyOffset(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Queryable<TestUser>()
            .Skip(10)
            .ToSql();

        AssertPagingSql(dbType, sql, 10, -1);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_Take_WithoutSkip_OnlyLimit(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Queryable<TestUser>()
            .Take(10)
            .ToSql();

        AssertPagingSql(dbType, sql, 0, 10);
    }

    #endregion
}
