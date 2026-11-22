using Xunit;

using DatabaseType = TORM.DatabaseType;

namespace TGateway.Test.OrmTest;

public class ExpressionToSqlVisitorTests : OrmTestBase
{
    #region Comparison Operators

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void ExpressionVisitor_Equal_GeneratesCorrectSql(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, parameters) = db.Queryable<TestUser>()
            .Where(x => x.Age == 25)
            .ToSql();

        Assert.Contains("=", sql);
        Assert.Single(parameters);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void ExpressionVisitor_NotEqual_GeneratesCorrectSql(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, parameters) = db.Queryable<TestUser>()
            .Where(x => x.Age != 25)
            .ToSql();

        Assert.Contains("<>", sql);
        Assert.Single(parameters);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void ExpressionVisitor_GreaterThan_GeneratesCorrectSql(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, parameters) = db.Queryable<TestUser>()
            .Where(x => x.Age > 25)
            .ToSql();

        Assert.Contains(">", sql);
        Assert.Single(parameters);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void ExpressionVisitor_GreaterThanOrEqual_GeneratesCorrectSql(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, parameters) = db.Queryable<TestUser>()
            .Where(x => x.Age >= 25)
            .ToSql();

        Assert.Contains(">=", sql);
        Assert.Single(parameters);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void ExpressionVisitor_LessThan_GeneratesCorrectSql(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, parameters) = db.Queryable<TestUser>()
            .Where(x => x.Age < 25)
            .ToSql();

        Assert.Contains("<", sql);
        Assert.Single(parameters);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void ExpressionVisitor_LessThanOrEqual_GeneratesCorrectSql(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, parameters) = db.Queryable<TestUser>()
            .Where(x => x.Age <= 25)
            .ToSql();

        Assert.Contains("<=", sql);
        Assert.Single(parameters);
    }

    #endregion

    #region Logical Operators

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void ExpressionVisitor_AndAlso_GeneratesCorrectSql(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, parameters) = db.Queryable<TestUser>()
            .Where(x => x.Age > 20 && x.IsActive)
            .ToSql();

        Assert.Contains("AND", sql);
        Assert.Single(parameters);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void ExpressionVisitor_OrElse_GeneratesCorrectSql(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, parameters) = db.Queryable<TestUser>()
            .Where(x => x.Age < 20 || x.Age > 30)
            .ToSql();

        Assert.Contains("OR", sql);
        Assert.Equal(2, parameters.Count);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void ExpressionVisitor_Not_GeneratesCorrectSql(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, parameters) = db.Queryable<TestUser>()
            .Where(x => !x.IsActive)
            .ToSql();

        Assert.Empty(parameters);
        Assert.Contains(db.DbProvider.DbBind.FormatSqlValue(false), sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void ExpressionVisitor_ComplexLogical_GeneratesCorrectSql(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, parameters) = db.Queryable<TestUser>()
            .Where(x => (x.Age > 20 && x.IsActive) || x.Name == "Admin")
            .ToSql();

        Assert.Contains("AND", sql);
        Assert.Contains("OR", sql);
        Assert.Equal(2, parameters.Count);
    }

    #endregion

    #region String Methods

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void ExpressionVisitor_Contains_GeneratesLike(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, parameters) = db.Queryable<TestUser>()
            .Where(x => x.Name!.Contains("test"))
            .ToSql();

        Assert.Contains("LIKE", sql);
        Assert.Single(parameters);
        Assert.Equal("%test%", parameters.First().Value);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void ExpressionVisitor_StartsWith_GeneratesLikeLeft(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, parameters) = db.Queryable<TestUser>()
            .Where(x => x.Name!.StartsWith("test"))
            .ToSql();

        Assert.Contains("LIKE", sql);
        Assert.Single(parameters);
        Assert.Equal("test%", parameters.First().Value);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void ExpressionVisitor_EndsWith_GeneratesLikeRight(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, parameters) = db.Queryable<TestUser>()
            .Where(x => x.Name!.EndsWith("test"))
            .ToSql();

        Assert.Contains("LIKE", sql);
        Assert.Single(parameters);
        Assert.Equal("%test", parameters.First().Value);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void ExpressionVisitor_IsNullOrEmpty_GeneratesNullAndEmptyCheck(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Queryable<TestUser>()
            .Where(x => string.IsNullOrEmpty(x.Name))
            .ToSql();

        Assert.Contains("IS NULL", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void ExpressionVisitor_IsNullOrWhiteSpace_GeneratesTrimNullAndEmptyCheck(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, parameters) = db.Queryable<TestUser>()
            .Where(x => string.IsNullOrWhiteSpace(x.Name))
            .ToSql();

        Assert.Contains("IS NULL", sql);
        Assert.Contains("TRIM", sql.ToUpperInvariant());
        Assert.Empty(parameters);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void ExpressionVisitor_NotContains_GeneratesNotLike(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, parameters) = db.Queryable<TestUser>()
            .Where(x => !x.Name!.Contains("test"))
            .ToSql();

        Assert.Contains("NOT LIKE", sql);
        Assert.Single(parameters);
        Assert.Equal("%test%", parameters.First().Value);
    }

    #endregion

    #region Null Checks

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void ExpressionVisitor_EqualsNull_GeneratesIsNull(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, parameters) = db.Queryable<TestUser>()
            .Where(x => x.Name == null)
            .ToSql();

        Assert.Contains("IS NULL", sql);
        Assert.Empty(parameters);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void ExpressionVisitor_NotEqualsNull_GeneratesIsNotNull(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, parameters) = db.Queryable<TestUser>()
            .Where(x => x.Name != null)
            .ToSql();

        Assert.Contains("IS NOT NULL", sql);
        Assert.Empty(parameters);
    }

    #endregion

    #region In/Contains List

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void ExpressionVisitor_ListContains_GeneratesIn(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var ids = new List<int> { 1, 2, 3 };
        var (sql, parameters) = db.Queryable<TestUser>()
            .Where(x => ids.Contains(x.Id))
            .ToSql();

        Assert.Contains("IN", sql);
        Assert.Equal(3, parameters.Count);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void ExpressionVisitor_ArrayContains_GeneratesIn(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var ids = new[] { 1, 2, 3 };
        var (sql, parameters) = db.Queryable<TestUser>()
            .Where(x => ids.Contains(x.Id))
            .ToSql();

        Assert.Contains("IN", sql);
        Assert.Equal(3, parameters.Count);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void ExpressionVisitor_NotListContains_GeneratesNotIn(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var ids = new List<int> { 1, 2, 3 };
        var (sql, parameters) = db.Queryable<TestUser>()
            .Where(x => !ids.Contains(x.Id))
            .ToSql();

        Assert.Contains("NOT IN", sql);
        Assert.Equal(3, parameters.Count);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void ExpressionVisitor_NotEmptyListContains_GeneratesAlwaysTrue(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var ids = Array.Empty<int>();
        var (sql, parameters) = db.Queryable<TestUser>()
            .Where(x => !ids.Contains(x.Id))
            .ToSql();

        Assert.Contains("1=1", sql);
        Assert.Empty(parameters);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void ExpressionVisitor_ListContainsNullableValue_GeneratesIn(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var ages = new List<int> { 20, 30 };
        var (sql, parameters) = db.Queryable<TestUser>()
            .Where(x => ages.Contains(x.NullableAge!.Value))
            .ToSql();

        Assert.Contains("IN", sql);
        Assert.Contains(db.DbProvider.QuoteName("NullableAge"), sql);
        Assert.Equal(2, parameters.Count);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void ExpressionVisitor_ListContainsDateTimeProperty_GeneratesIn(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var years = new List<int> { 2024, 2025 };
        var (sql, parameters) = db.Queryable<TestUser>()
            .Where(x => years.Contains(x.CreateTime.Year))
            .ToSql();

        Assert.Contains("IN", sql);
        Assert.Equal(2, parameters.Count);
    }

    #endregion

    #region Boolean Member

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void ExpressionVisitor_BooleanMemberTrue_GeneratesCorrectSql(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, parameters) = db.Queryable<TestUser>()
            .Where(x => x.IsActive)
            .ToSql();

        Assert.Contains(db.DbProvider.QuoteName("IsActive"), sql);
        Assert.Empty(parameters);
        Assert.Contains(db.DbProvider.DbBind.FormatSqlValue(true), sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void ExpressionVisitor_BooleanMemberFalse_GeneratesCorrectSql(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, parameters) = db.Queryable<TestUser>()
            .Where(x => !x.IsActive)
            .ToSql();

        Assert.Contains(db.DbProvider.QuoteName("IsActive"), sql);
        Assert.Empty(parameters);
        Assert.Contains(db.DbProvider.DbBind.FormatSqlValue(false), sql);
    }

    #endregion

    #region Closure Variables

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void ExpressionVisitor_ClosureVariable_GeneratesParameter(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var minAge = 25;
        var (sql, parameters) = db.Queryable<TestUser>()
            .Where(x => x.Age >= minAge)
            .ToSql();

        Assert.Contains(">=", sql);
        Assert.Single(parameters);
        Assert.Equal(25, parameters.First().Value);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void ExpressionVisitor_MultipleClosureVariables_GeneratesParameters(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var minAge = 20;
        var maxAge = 30;
        var (sql, parameters) = db.Queryable<TestUser>()
            .Where(x => x.Age >= minAge && x.Age <= maxAge)
            .ToSql();

        Assert.Equal(2, parameters.Count);
    }

    #endregion

    #region Column Name Mapping

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void ExpressionVisitor_MappedColumnName_UsesColumnName(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Queryable<TestUser>()
            .Where(x => x.Name == "test")
            .ToSql();

        Assert.Contains(db.DbProvider.QuoteName("user_name"), sql);
    }

    #endregion

    #region Nested Expressions

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void ExpressionVisitor_NestedParentheses_GeneratesCorrectSql(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Queryable<TestUser>()
            .Where(x => (x.Age > 20 || x.Age < 10) && (x.IsActive || x.Name == "test"))
            .ToSql();

        Assert.Contains("(", sql);
        Assert.Contains(")", sql);
        Assert.Contains("OR", sql);
        Assert.Contains("AND", sql);
    }

    #endregion

    #region Arithmetic Operators

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void ExpressionVisitor_Add_GeneratesCorrectSql(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Queryable<TestUser>()
            .Where(x => x.Age + 5 > 30)
            .ToSql();

        Assert.Contains("+", sql);
        Assert.Contains(">", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void ExpressionVisitor_Subtract_GeneratesCorrectSql(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Queryable<TestUser>()
            .Where(x => x.Age - 5 < 20)
            .ToSql();

        Assert.Contains("-", sql);
        Assert.Contains("<", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void ExpressionVisitor_Multiply_GeneratesCorrectSql(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Queryable<TestUser>()
            .Where(x => x.Age * 2 > 50)
            .ToSql();

        Assert.Contains("*", sql);
        Assert.Contains(">", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void ExpressionVisitor_Divide_GeneratesCorrectSql(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Queryable<TestUser>()
            .Where(x => x.Age / 2 < 15)
            .ToSql();

        var upperSql = sql.ToUpperInvariant();
        Assert.True(upperSql.Contains("/") || upperSql.Contains("DIV"), $"Expected division operator in SQL: {sql}");
        Assert.Contains("<", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void ExpressionVisitor_Modulo_GeneratesCorrectSql(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Queryable<TestUser>()
            .Where(x => x.Age % 2 == 0)
            .ToSql();

        Assert.Contains("%", sql);
        Assert.Contains("=", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void ExpressionVisitor_MathAbs_GeneratesAbsFunction(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, parameters) = db.Queryable<TestUser>()
            .Where(x => Math.Abs(x.Age - 30) < 5)
            .ToSql();

        Assert.Contains("ABS", sql.ToUpperInvariant());
        Assert.Contains("<", sql);
        Assert.Equal(2, parameters.Count);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void ExpressionVisitor_MathRound_GeneratesRoundFunction(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, parameters) = db.Queryable<TestUser>()
            .Where(x => Math.Round(x.Score) == 90)
            .ToSql();

        Assert.Contains("ROUND", sql.ToUpperInvariant());
        Assert.Contains("=", sql);
        Assert.Single(parameters);
    }

    #endregion

    #region Method Calls

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void ExpressionVisitor_EqualsMethod_GeneratesCorrectSql(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, parameters) = db.Queryable<TestUser>()
            .Where(x => x.Name!.Equals("test"))
            .ToSql();

        Assert.Contains("=", sql);
        Assert.Single(parameters);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void ExpressionVisitor_Trim_GeneratesCorrectSql(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Queryable<TestUser>()
            .Where(x => x.Name!.Trim() == "test")
            .ToSql();

        Assert.Contains("TRIM", sql.ToUpper());
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void ExpressionVisitor_ToLower_GeneratesCorrectSql(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Queryable<TestUser>()
            .Where(x => x.Name!.ToLower() == "test")
            .ToSql();

        Assert.Contains("LOWER", sql.ToUpper());
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void ExpressionVisitor_ToUpper_GeneratesCorrectSql(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Queryable<TestUser>()
            .Where(x => x.Name!.ToUpper() == "TEST")
            .ToSql();

        Assert.Contains("UPPER", sql.ToUpper());
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void ExpressionVisitor_Substring_GeneratesCorrectSql(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Queryable<TestUser>()
            .Where(x => x.Name!.Substring(0, 3) == "tes")
            .ToSql();

        Assert.Contains("SUBSTR", sql.ToUpper());
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void ExpressionVisitor_Replace_GeneratesCorrectSql(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Queryable<TestUser>()
            .Where(x => x.Name!.Replace("a", "b") == "test")
            .ToSql();

        Assert.Contains("REPLACE", sql.ToUpper());
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void ExpressionVisitor_Length_GeneratesCorrectSql(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Queryable<TestUser>()
            .Where(x => x.Name!.Length > 5)
            .ToSql();

        if (dbType == DatabaseType.SqlServer)
            Assert.Contains("LEN(", sql);
        else
            Assert.Contains("LENGTH", sql.ToUpper());
    }

    #endregion

    #region DateTime Methods

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void ExpressionVisitor_DateTime_Now_GeneratesCorrectSql(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var now = DateTime.UtcNow;
        var (sql, _) = db.Queryable<TestUser>()
            .Where(x => x.CreateTime > now)
            .ToSql();

        Assert.Contains(">", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void ExpressionVisitor_DateTime_Date_GeneratesCorrectSql(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Queryable<TestUser>()
            .Where(x => x.CreateTime.Date == new DateTime(2024, 1, 1))
            .ToSql();

        Assert.Contains("DATE", sql.ToUpper());
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void ExpressionVisitor_DateTime_Year_GeneratesCorrectSql(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Queryable<TestUser>()
            .Where(x => x.CreateTime.Year == 2024)
            .ToSql();

        if (dbType == DatabaseType.Sqlite)
            Assert.Contains("STRFTIME", sql.ToUpper());
        else if (dbType == DatabaseType.SqlServer)
            Assert.Contains("DATEPART", sql.ToUpper());
        else
            Assert.Contains("YEAR", sql.ToUpper());
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void ExpressionVisitor_DateTime_Month_GeneratesCorrectSql(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Queryable<TestUser>()
            .Where(x => x.CreateTime.Month == 6)
            .ToSql();

        if (dbType == DatabaseType.Sqlite)
            Assert.Contains("STRFTIME", sql.ToUpper());
        else if (dbType == DatabaseType.SqlServer)
            Assert.Contains("DATEPART", sql.ToUpper());
        else
            Assert.Contains("MONTH", sql.ToUpper());
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void ExpressionVisitor_DateTime_Day_GeneratesCorrectSql(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Queryable<TestUser>()
            .Where(x => x.CreateTime.Day == 15)
            .ToSql();

        if (dbType == DatabaseType.Sqlite)
            Assert.Contains("STRFTIME", sql.ToUpper());
        else if (dbType == DatabaseType.SqlServer)
            Assert.Contains("DATEPART", sql.ToUpper());
        else
            Assert.Contains("DAY", sql.ToUpper());
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void ExpressionVisitor_DateTimeOffset_Year_GeneratesCorrectSql(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, parameters) = db.Queryable<ExpressionVisitorDateEntity>()
            .Where(x => x.OffsetTime.Year == 2024)
            .ToSql();

        if (dbType == DatabaseType.Sqlite)
            Assert.Contains("STRFTIME", sql.ToUpperInvariant());
        else if (dbType == DatabaseType.SqlServer)
            Assert.Contains("DATEPART", sql.ToUpperInvariant());
        else
            Assert.Contains("YEAR", sql.ToUpperInvariant());

        Assert.Single(parameters);
    }

    #endregion

    #region Nullable Type Handling

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void ExpressionVisitor_NullableHasValue_GeneratesIsNotNull(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Queryable<TestUser>()
            .Where(x => x.NullableAge.HasValue)
            .ToSql();

        Assert.Contains("IS NOT NULL", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void ExpressionVisitor_NotNullableHasValue_GeneratesIsNull(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, parameters) = db.Queryable<TestUser>()
            .Where(x => !x.NullableAge.HasValue)
            .ToSql();

        Assert.Contains("IS NULL", sql);
        Assert.Empty(parameters);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void ExpressionVisitor_NullableValue_GeneratesCorrectSql(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Queryable<TestUser>()
            .Where(x => x.NullableAge!.Value > 20)
            .ToSql();

        Assert.Contains(">", sql);
    }

    /// <summary>
    /// 验证闭包中的可空值成员在表达式求值时保持 Value 与 HasValue 语义。
    /// </summary>
    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void ExpressionVisitor_CapturedNullableMembers_GenerateCorrectParameters(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        int? filterAge = 25;
        var (_, valueParameters) = db.Queryable<TestUser>()
            .Where(x => x.Age == filterAge.Value)
            .ToSql();

        Assert.Equal(25, valueParameters.Single().Value);

        int? emptyFilterAge = null;
        var (_, hasValueParameters) = db.Queryable<TestUser>()
            .Where(_ => emptyFilterAge.HasValue)
            .ToSql();

        Assert.Equal(0, Convert.ToInt32(hasValueParameters.Single().Value));
    }

    #endregion

    #region Complex Expressions

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void ExpressionVisitor_ComplexCombined_GeneratesCorrectSql(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var minAge = 20;
        var maxAge = 50;
        var searchName = "test";

        var (sql, parameters) = db.Queryable<TestUser>()
            .Where(x => x.Age >= minAge
                && x.Age <= maxAge
                && (x.Name!.Contains(searchName) || x.Name == null)
                && x.IsActive)
            .ToSql();

        Assert.Contains("AND", sql);
        Assert.Contains("OR", sql);
        Assert.Contains("LIKE", sql);
        Assert.Contains("IS NULL", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void ExpressionVisitor_DeeplyNested_GeneratesCorrectSql(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Queryable<TestUser>()
            .Where(x => ((x.Age > 20 && x.Age < 30) || (x.Age > 40 && x.Age < 50)) && x.IsActive)
            .ToSql();

        Assert.Contains("AND", sql);
        Assert.Contains("OR", sql);
    }

    #endregion

    #region Enum Handling

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void ExpressionVisitor_EnumEquals_GeneratesCorrectSql(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, parameters) = db.Queryable<TestUser>()
            .Where(x => x.Status == TestStatus.Active)
            .ToSql();

        Assert.Contains("=", sql);
        Assert.Single(parameters);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void ExpressionVisitor_EnumInList_GeneratesCorrectSql(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var statuses = new List<TestStatus> { TestStatus.Active, TestStatus.Inactive };
        var (sql, parameters) = db.Queryable<TestUser>()
            .Where(x => statuses.Contains(x.Status))
            .ToSql();

        Assert.Contains("IN", sql);
        Assert.Equal(2, parameters.Count);
    }

    #endregion

    #region Coalesce Expression (?? operator)

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void ExpressionVisitor_Coalesce_WithContains_GeneratesCorrectSql(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var ids = new List<int> { 1, 2, 3 };
        var (sql, parameters) = db.Queryable<TestUser>()
            .Where(x => ids.Contains(x.NullableAge ?? 0))
            .ToSql();

        Assert.Contains("COALESCE", sql.ToUpper());
        Assert.Contains("IN", sql);
        Assert.Equal(4, parameters.Count);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void ExpressionVisitor_Coalesce_WithArrayContains_GeneratesCorrectSql(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var ids = new[] { 1, 2, 3 };
        var (sql, parameters) = db.Queryable<TestUser>()
            .Where(x => ids.Contains(x.NullableAge ?? 0))
            .ToSql();

        Assert.Contains("COALESCE", sql.ToUpper());
        Assert.Contains("IN", sql);
        Assert.Equal(4, parameters.Count);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void ExpressionVisitor_Coalesce_InComparison_GeneratesCorrectSql(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, parameters) = db.Queryable<TestUser>()
            .Where(x => (x.NullableAge ?? 0) > 10)
            .ToSql();

        Assert.Contains("COALESCE", sql.ToUpper());
        Assert.Contains(">", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void ExpressionVisitor_Coalesce_WithClosureVariable_GeneratesCorrectSql(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var defaultValue = 0;
        var ids = new List<int> { 1, 2, 3 };
        var (sql, parameters) = db.Queryable<TestUser>()
            .Where(x => ids.Contains(x.NullableAge ?? defaultValue))
            .ToSql();

        Assert.Contains("COALESCE", sql.ToUpper());
        Assert.Contains("IN", sql);
        Assert.Equal(4, parameters.Count);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void ExpressionVisitor_Coalesce_WithEquals_GeneratesCorrectSql(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, parameters) = db.Queryable<TestUser>()
            .Where(x => (x.NullableAge ?? 0) == 25)
            .ToSql();

        Assert.Contains("COALESCE", sql.ToUpper());
        Assert.Contains("=", sql);
    }

    #endregion
}

public sealed class ExpressionVisitorDateEntity
{
    public int Id { get; set; }

    public DateTimeOffset OffsetTime { get; set; }
}
