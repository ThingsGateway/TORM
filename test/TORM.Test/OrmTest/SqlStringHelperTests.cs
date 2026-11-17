using Xunit;

namespace TGateway.Test.OrmTest;

public class SqlStringHelperTests
{
    /// <summary>最终展开仅处理可执行参数，保留引号、注释和相似标识符中的原文。</summary>
    [Theory]
    [InlineData("SELECT '@id', @id /* @id */", "SELECT '@id', 7 /* @id */")]
    [InlineData("SELECT \"@id\", [@id], `@id`, @id -- @id\n", "SELECT \"@id\", [@id], `@id`, 7 -- @id\n")]
    [InlineData("SELECT 'it''s @id', @id, @id2, name@id, @@id", "SELECT 'it''s @id', 7, @id2, name@id, @@id")]
    [InlineData("SELECT @id /* outer /* @id */ @id */", "SELECT 7 /* outer /* @id */ @id */")]
    public void GetSqlString_ShouldRespectSqlTextBoundaries(string sql, string expected)
    {
        var parameters = new Dictionary<string, object?> { ["@id"] = 7 };
        Assert.Equal(expected, SqlStringHelper.GetSqlString("@", sql, parameters));
    }

    /// <summary>方言引用规则经实际绑定器接入，不能在美元引用或反斜杠转义文本内展开参数。</summary>
    [Fact]
    public void GetSqlString_ShouldUseDialectLiteralBoundaries()
    {
        var parameters = new Dictionary<string, object?> { ["@id"] = 7 };
        Assert.Equal("SELECT $$@id$$, $tag$@id$tag$, E'it\\'s @id', 7",
            SqlStringHelper.GetSqlString("@", "SELECT $$@id$$, $tag$@id$tag$, E'it\\'s @id', @id", parameters, new PostgreSqlDbBind()));
        Assert.Equal("SELECT 'it\\'s @id', 7 # @id\n",
            SqlStringHelper.GetSqlString("@", "SELECT 'it\\'s @id', @id # @id\n", parameters, new MySqlDbBind()));
    }

    /// <summary>ADO 参数数组无需转换字典，重复名称取最后值，并保留未匹配的完整参数名。</summary>
    [Fact]
    public void GetSqlString_ParameterArray_UsesLastValueAndExactNames()
    {
        System.Data.Common.DbParameter[] parameters =
        [
            new Microsoft.Data.Sqlite.SqliteParameter("@name", "previous"),
            new Microsoft.Data.Sqlite.SqliteParameter("@name", "O'Brien"),
            new Microsoft.Data.Sqlite.SqliteParameter("@id", 10),
            new Microsoft.Data.Sqlite.SqliteParameter("@empty", DBNull.Value)
        ];
        var result = SqlStringHelper.GetSqlString("@", "VALUES (@name, @id, @id2, @empty)", parameters);
        Assert.Equal("VALUES ('O''Brien', 10, @id2, null)", result);
    }

    /// <summary>未用于 SQL 的大参数不能触发字面值格式化及二进制十六进制字符串分配。</summary>
    [Fact]
    public void GetSqlString_UnusedLargeParameter_IsNotFormatted()
    {
        var parameters = new Dictionary<string, object?> { ["@id"] = 10, ["@unused"] = new byte[1024 * 1024] };
        _ = SqlStringHelper.GetSqlString("@", "VALUES (@id)", parameters);
        var before = GC.GetAllocatedBytesForCurrentThread();
        var result = SqlStringHelper.GetSqlString("@", "VALUES (@id)", parameters);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Equal("VALUES (10)", result);
        Assert.InRange(allocated, 0, 16000);
    }

    /// <summary>同一流式参数的多次引用只枚举一次，大小写比较规则不能使日志中的参数值分叉。</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void GetSqlString_RepeatedStreamingParameter_IsFormattedOnce(bool useArray)
    {
        var reads = 0;
        var values = Enumerable.Range(0, 2).Select(_ => ++reads);
        var sql = useArray ? "VALUES (@items, @separator, @items)" : "VALUES (@items, @separator, @ITEMS)";
        var result = useArray
            ? SqlStringHelper.GetSqlString("@", sql, new System.Data.Common.DbParameter[]
            {
                new Microsoft.Data.Sqlite.SqliteParameter("@items", values),
                new Microsoft.Data.Sqlite.SqliteParameter("@separator", 9)
            })
            : SqlStringHelper.GetSqlString("@", sql, new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase)
            {
                ["@items"] = values,
                ["@separator"] = 9
            });
        Assert.Equal("VALUES ((1, 2), 9, (1, 2))", result);
        Assert.Equal(2, reads);
    }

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
    public void GetSqlString_BoolValue_FormatsAsNumeric()
    {
        var sql = "SELECT * FROM users WHERE active = @active";
        var parameters = new Dictionary<string, object?> { ["@active"] = true };

        var result = SqlStringHelper.GetSqlString("@", sql, parameters);

        Assert.Contains("1", result);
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
