using Xunit;

namespace ThingsGatewayRuntime.Test.OrmTest;

public class SqlStringHelperTests
{
    #region GetSqlString Tests

    [Fact]
    public void GetSqlString_EmptyParameters_ReturnsOriginalSql()
    {
        var sql = "SELECT * FROM users WHERE id = 1";
        var parameters = new Dictionary<string, object?>();

        var result = SqlStringHelper.GetSqlString("@", sql, parameters);

        Assert.Equal(sql, result);
    }

    [Fact]
    public void GetSqlString_NullValue_FormatsAsNull()
    {
        var sql = "SELECT * FROM users WHERE name = @name";
        var parameters = new Dictionary<string, object?> { ["@name"] = null };

        var result = SqlStringHelper.GetSqlString("@", sql, parameters);

        Assert.Contains("null", result);
    }

    [Fact]
    public void GetSqlString_DBNullValue_FormatsAsNull()
    {
        var sql = "SELECT * FROM users WHERE name = @name";
        var parameters = new Dictionary<string, object?> { ["@name"] = DBNull.Value };

        var result = SqlStringHelper.GetSqlString("@", sql, parameters);

        Assert.Contains("null", result);
    }

    [Fact]
    public void GetSqlString_StringValue_FormatsWithQuotes()
    {
        var sql = "SELECT * FROM users WHERE name = @name";
        var parameters = new Dictionary<string, object?> { ["@name"] = "Alice" };

        var result = SqlStringHelper.GetSqlString("@", sql, parameters);

        Assert.Contains("'Alice'", result);
    }

    [Fact]
    public void GetSqlString_DateTimeValue_FormatsWithQuotes()
    {
        var sql = "SELECT * FROM users WHERE created = @created";
        var dt = new DateTime(2024, 6, 15, 10, 30, 45, 123);
        var parameters = new Dictionary<string, object?> { ["@created"] = dt };

        var result = SqlStringHelper.GetSqlString("@", sql, parameters);

        Assert.Contains("'2024-06-15 10:30:45.123'", result);
    }

    [Fact]
    public void GetSqlString_DateTimeOffsetValue_FormatsWithQuotes()
    {
        var sql = "SELECT * FROM users WHERE created = @created";
        var dto = new DateTimeOffset(2024, 6, 15, 10, 30, 45, 123, TimeSpan.FromHours(8));
        var parameters = new Dictionary<string, object?> { ["@created"] = dto };

        var result = SqlStringHelper.GetSqlString("@", sql, parameters);

        Assert.Contains("'2024-06-15 10:30:45.123 +08:00'", result);
    }

    [Fact]
    public void GetSqlString_ByteArrayValue_FormatsAsHex()
    {
        var sql = "SELECT * FROM files WHERE data = @data";
        var bytes = new byte[] { 0x01, 0x02, 0x0A, 0x0B };
        var parameters = new Dictionary<string, object?> { ["@data"] = bytes };

        var result = SqlStringHelper.GetSqlString("@", sql, parameters);

        Assert.Contains("0x01020A0B", result);
    }

    [Fact]
    public void GetSqlString_CharValue_FormatsWithQuotes()
    {
        var sql = "SELECT * FROM users WHERE initial = @initial";
        var parameters = new Dictionary<string, object?> { ["@initial"] = 'A' };

        var result = SqlStringHelper.GetSqlString("@", sql, parameters);

        Assert.Contains("'A'", result);
    }

    [Fact]
    public void GetSqlString_IntValue_FormatsAsString()
    {
        var sql = "SELECT * FROM users WHERE age = @age";
        var parameters = new Dictionary<string, object?> { ["@age"] = 25 };

        var result = SqlStringHelper.GetSqlString("@", sql, parameters);

        Assert.Contains("25", result);
        Assert.DoesNotContain("'25'", result);
    }

    [Fact]
    public void GetSqlString_DoubleValue_FormatsAsString()
    {
        var sql = "SELECT * FROM users WHERE score = @score";
        var parameters = new Dictionary<string, object?> { ["@score"] = 95.5 };

        var result = SqlStringHelper.GetSqlString("@", sql, parameters);

        Assert.Contains("95.5", result);
    }

    [Fact]
    public void GetSqlString_BoolValue_FormatsAsString()
    {
        var sql = "SELECT * FROM users WHERE active = @active";
        var parameters = new Dictionary<string, object?> { ["@active"] = true };

        var result = SqlStringHelper.GetSqlString("@", sql, parameters);

        Assert.Contains("True", result);
    }

    [Fact]
    public void GetSqlString_EnumerableValue_FormatsAsParenthesizedList()
    {
        var sql = "SELECT * FROM users WHERE id IN @ids";
        var parameters = new Dictionary<string, object?> { ["@ids"] = new List<int> { 1, 2, 3 } };

        var result = SqlStringHelper.GetSqlString("@", sql, parameters);

        Assert.Contains("(1, 2, 3)", result);
    }

    [Fact]
    public void GetSqlString_StringEnumerable_FormatsAsQuotedList()
    {
        var sql = "SELECT * FROM users WHERE name IN @names";
        var parameters = new Dictionary<string, object?> { ["@names"] = new List<string> { "Alice", "Bob" } };

        var result = SqlStringHelper.GetSqlString("@", sql, parameters);

        Assert.Contains("('Alice', 'Bob')", result);
    }

    [Fact]
    public void GetSqlString_MultipleParameters_ReplacesAll()
    {
        var sql = "SELECT * FROM users WHERE name = @name AND age = @age";
        var parameters = new Dictionary<string, object?>
        {
            ["@name"] = "Alice",
            ["@age"] = 25
        };

        var result = SqlStringHelper.GetSqlString("@", sql, parameters);

        Assert.Contains("'Alice'", result);
        Assert.Contains("25", result);
        Assert.DoesNotContain("@name", result);
        Assert.DoesNotContain("@age", result);
    }

    [Fact]
    public void GetSqlString_ParameterNotInSql_HandledGracefully()
    {
        var sql = "SELECT * FROM users WHERE id = 1";
        var parameters = new Dictionary<string, object?> { ["@unused"] = "value" };

        var result = SqlStringHelper.GetSqlString("@", sql, parameters);

        Assert.Equal(sql, result);
    }

    [Fact]
    public void GetSqlString_ParameterWithUnderscore_ReplacesCorrectly()
    {
        var sql = "SELECT * FROM users WHERE user_name = @user_name";
        var parameters = new Dictionary<string, object?> { ["@user_name"] = "Alice" };

        var result = SqlStringHelper.GetSqlString("@", sql, parameters);

        Assert.Contains("'Alice'", result);
        Assert.DoesNotContain("@user_name", result);
    }

    [Fact]
    public void GetSqlString_ParameterWithNumbers_ReplacesCorrectly()
    {
        var sql = "SELECT * FROM users WHERE id = @id1 AND age = @age2";
        var parameters = new Dictionary<string, object?>
        {
            ["@id1"] = 1,
            ["@age2"] = 25
        };

        var result = SqlStringHelper.GetSqlString("@", sql, parameters);

        Assert.DoesNotContain("@id1", result);
        Assert.DoesNotContain("@age2", result);
    }

    [Fact]
    public void GetSqlString_ColonPrefix_WorksCorrectly()
    {
        var sql = "SELECT * FROM users WHERE name = :name";
        var parameters = new Dictionary<string, object?> { [":name"] = "Alice" };

        var result = SqlStringHelper.GetSqlString(":", sql, parameters);

        Assert.Contains("'Alice'", result);
    }

    [Fact]
    public void GetSqlString_EmptySql_ReturnsEmpty()
    {
        var sql = "";
        var parameters = new Dictionary<string, object?> { ["@name"] = "Alice" };

        var result = SqlStringHelper.GetSqlString("@", sql, parameters);

        Assert.Equal("", result);
    }

    [Fact]
    public void GetSqlString_ParameterAtEnd_ReplacesCorrectly()
    {
        var sql = "SELECT * FROM users WHERE name = @name";
        var parameters = new Dictionary<string, object?> { ["@name"] = "Alice" };

        var result = SqlStringHelper.GetSqlString("@", sql, parameters);

        Assert.Equal("SELECT * FROM users WHERE name = 'Alice'", result);
    }

    [Fact]
    public void GetSqlString_ConsecutiveParameters_ReplacesAll()
    {
        var sql = "VALUES (@a, @b, @c)";
        var parameters = new Dictionary<string, object?>
        {
            ["@a"] = 1,
            ["@b"] = 2,
            ["@c"] = 3
        };

        var result = SqlStringHelper.GetSqlString("@", sql, parameters);

        Assert.Contains("1", result);
        Assert.Contains("2", result);
        Assert.Contains("3", result);
    }

    #endregion
}
