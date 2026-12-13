using System.Text;

using TORM.QuestDb;

using Xunit;

namespace TGateway.Test.OrmTest;

/// <summary>直接验证既有 SQL 构建器重写的分页、词法边界和参数化列查询合同。</summary>
public sealed class DialectQueryTests
{
    /// <summary>ORM 表达式复用具体方言的 LIKE 转义，特殊字符不能扩成通配符或丢失反斜杠。</summary>
    [Theory]
    [InlineData(DatabaseType.Sqlite, @"%\%\_\\[!%")]
    [InlineData(DatabaseType.MySql, @"%\%\_\\[!%")]
    [InlineData(DatabaseType.PostgreSql, @"%\%\_\\[!%")]
    [InlineData(DatabaseType.SqlServer, @"%\%\_\\\[!%")]
    public void LikeExpressionsUseDialectEscaping(DatabaseType databaseType, string expectedPattern)
    {
        using var db = new OrmClient(new ConnectionConfig { DatabaseType = databaseType, ConnectionString = string.Empty });
        var query = db.Queryable<TestUser>().Where(user => user.Name!.Contains(@"%_\[!")).ToSql();
        Assert.Equal(expectedPattern, Assert.Single(query.Parameters).Value);
        Assert.EndsWith(db.DbProvider.SqlBuilder.LikeEscapeClause + ")", query.Sql, StringComparison.Ordinal);
    }

    /// <summary>QuestDB 使用排他结束偏移，并保持多读一行与大偏移时的数值精度。</summary>
    [Theory]
    [InlineData(51, 0, " LIMIT 0, 51")]
    [InlineData(51, 50, " LIMIT 50, 101")]
    [InlineData(2, 0, " LIMIT 0, 2")]
    [InlineData(3, 2147483648, " LIMIT 2147483648, 2147483651")]
    public void QuestDbRangeUsesExclusiveEnd(long take, long skip, string suffix)
        => Assert.Equal("SELECT x FROM long_sequence(200) ORDER BY x" + suffix,
            QuestDbSqlBuilder.Instance.BuildPagedQuery(" SELECT x FROM long_sequence(200) ORDER BY x; ", take, skip));

    /// <summary>非法范围在本地拒绝，不能溢出为负结束位置并产生无界读取。</summary>
    [Fact]
    public void QuestDbRangeRejectsInvalidAndOverflowingBounds()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => QuestDbSqlBuilder.Instance.BuildPagedQuery("SELECT 1", 0, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => QuestDbSqlBuilder.Instance.BuildPagedQuery("SELECT 1", 1, -1));
        Assert.Throws<OverflowException>(() => QuestDbSqlBuilder.Instance.BuildPagedQuery("SELECT 1", 2, long.MaxValue - 1));
    }

    /// <summary>旧整数入口仍通过具体方言重写；TDengine 和 IoTDB 的标准分页保持原语义。</summary>
    [Fact]
    public void ExistingPagingEntryPreservesEachDialect()
    {
        using IDbProvider sqlite = new SqliteProvider();
        using IDbProvider sqlServer = new SqlServerProvider();
        var sqliteSql = new StringBuilder("SELECT x FROM series");
        sqlite.SqlBuilder.AppendPageSql(sqliteSql, null, 9, "x DESC");
        Assert.Equal("SELECT x FROM series ORDER BY x DESC LIMIT 2147483647 OFFSET 9", sqliteSql.ToString());
        var sqlServerSql = new StringBuilder("SELECT x FROM series");
        sqlServer.SqlBuilder.AppendPageSql(sqlServerSql, 3, 6, null);
        Assert.Equal("SELECT x FROM series ORDER BY (SELECT NULL) OFFSET 6 ROWS FETCH NEXT 3 ROWS ONLY", sqlServerSql.ToString());
        Assert.Equal("SELECT x FROM series LIMIT 3 OFFSET 6", SelectSqlBuilder.Default.BuildPagedQuery("SELECT x FROM series;", 3, 6));
        Assert.Equal("SELECT * FROM (SELECT x FROM series) AS query_source LIMIT @take OFFSET @skip",
            sqlite.SqlBuilder.BuildPagedQuery("SELECT x FROM series", "@take", "@skip"));
    }

    /// <summary>SQL Server 的 CTE 保留在最外层；已有 TOP 的排序不能被新增 OFFSET 改写。</summary>
    [Fact]
    public void SqlServerColumnQueryPreservesCteAndTop()
    {
        using IDbProvider provider = new SqlServerProvider();
        var sql = provider.SqlBuilder.BuildColumnQuery("WITH src AS (SELECT id FROM readings) SELECT TOP (8) id FROM src ORDER BY id DESC;", "items", "[id] > @id", "[id]");
        Assert.Equal("WITH src AS (SELECT id FROM readings) SELECT * FROM (SELECT TOP (8) id FROM src ORDER BY id DESC) AS items WHERE [id] > @id ORDER BY [id]", sql);
        var paged = provider.SqlBuilder.BuildPagedQuery(sql, "@take", "@skip", true);
        Assert.Equal(sql + " OFFSET @skip ROWS FETCH NEXT @take ROWS ONLY", paged);
        Assert.Equal("SELECT * FROM (SELECT id FROM readings ORDER BY id OFFSET 0 ROWS) AS items ORDER BY (SELECT 1)",
            provider.SqlBuilder.BuildColumnQuery("SELECT id FROM readings ORDER BY id", "items", null, null));
    }

    /// <summary>数值和参数分页走同一方言入口，CTE 前置注释及 TOP 不会生成非法派生表。</summary>
    [Theory]
    [InlineData("unsorted")]
    [InlineData("ordered")]
    [InlineData("commented-cte")]
    [InlineData("top")]
    public void SqlServerPagingEntryPointsPreserveQueryStructure(string scenario)
    {
        using IDbProvider provider = new SqlServerProvider();
        var source = scenario switch
        {
            "unsorted" => "SELECT id FROM readings",
            "ordered" => "SELECT id FROM readings ORDER BY id DESC",
            "commented-cte" => "/* source */ WITH src AS (SELECT id FROM readings) SELECT id FROM src",
            "top" => "WITH src AS (SELECT id FROM readings) SELECT TOP (8) id FROM src ORDER BY id DESC",
            _ => throw new ArgumentOutOfRangeException(nameof(scenario))
        };
        var expected = scenario switch
        {
            "unsorted" => "SELECT * FROM (SELECT id FROM readings) AS query_source ORDER BY (SELECT 1)",
            "ordered" => source,
            "commented-cte" => source + " ORDER BY (SELECT 1)",
            _ => "WITH src AS (SELECT id FROM readings) SELECT * FROM (SELECT TOP (8) id FROM src ORDER BY id DESC) AS query_source ORDER BY (SELECT 1)"
        };
        Assert.Equal(expected + " OFFSET @skip ROWS FETCH NEXT @take ROWS ONLY", provider.SqlBuilder.BuildPagedQuery(source, "@take", "@skip"));
        Assert.Equal(expected + " OFFSET 3 ROWS FETCH NEXT 2 ROWS ONLY", provider.SqlBuilder.BuildPagedQuery(source, 2L, 3L));
        Assert.Throws<ArgumentOutOfRangeException>(() => provider.SqlBuilder.BuildPagedQuery(source, 0L, 0L));
        Assert.Throws<ArgumentOutOfRangeException>(() => provider.SqlBuilder.BuildPagedQuery(source, 1L, -1L));
    }

    /// <summary>每表截取经实际 SQL 执行，宽表及列序号空洞不能挤掉后续表；总限额仍生效。</summary>
    [Fact]
    public async Task MetadataPerTableBudgetPreservesLaterTablesAndOrdinalGaps()
    {
        using var database = new OrmClient(new ConnectionConfig { DatabaseType = DatabaseType.Sqlite, ConnectionString = "Data Source=:memory:" });
        var connection = (Microsoft.Data.Sqlite.SqliteConnection)await database.Ado.GetOpenedConnectionAsync();
        connection.CreateFunction("DATABASE", () => "catalog");
        await database.Ado.ExecuteNonQueryAsync("""
            ATTACH DATABASE ':memory:' AS INFORMATION_SCHEMA;
            CREATE TABLE INFORMATION_SCHEMA.COLUMNS(TABLE_SCHEMA TEXT, TABLE_NAME TEXT, COLUMN_NAME TEXT, DATA_TYPE TEXT, IS_NULLABLE TEXT, ORDINAL_POSITION INTEGER);
            INSERT INTO INFORMATION_SCHEMA.COLUMNS VALUES
              ('catalog', 'a_wide', 'first', 'INT', 'NO', 1), ('catalog', 'a_wide', 'third', 'INT', 'NO', 3),
              ('catalog', 'a_wide', 'seventh', 'INT', 'NO', 7), ('catalog', 'a_wide', 'eighth', 'INT', 'NO', 8),
              ('catalog', 'b_narrow', 'id', 'INT', 'NO', 1), ('catalog', 'b_narrow', 'value', 'INT', 'YES', 2);
            """);
        using IDbProvider provider = new MySqlProvider();
        using var ado = new MetadataQueryCapture(provider, database.Ado);
        var maintenance = provider.CreateDbMaintenance(ado)!;
        var result = await maintenance.GetColumnMetadataAsync([("catalog", "a_wide"), ("catalog", "b_narrow")], 5, maxRowsPerTable: 3);
        Assert.Equal(new object?[] { "first", "third", "seventh", "id", "value" }, result.Rows.Select(row => row[2]));
        Assert.Equal(1, ado.Calls);
        var limited = await maintenance.GetColumnMetadataAsync([("catalog", "a_wide"), ("catalog", "b_narrow")], 4, maxRowsPerTable: 3);
        Assert.Equal(new object?[] { "first", "third", "seventh", "id" }, limited.Rows.Select(row => row[2]));
        Assert.Equal(2, ado.Calls);
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => maintenance.GetColumnMetadataAsync([], 5, maxRowsPerTable: 0));
    }

    /// <summary>引号、注释、嵌套排序及带前缀名称不能冒充顶层 ORDER BY。</summary>
    [Theory]
    [InlineData("SELECT 'ORDER BY', [ORDER BY], \"ORDER BY\", `ORDER BY` FROM t", false)]
    [InlineData("SELECT * FROM (SELECT x FROM t ORDER BY x) q /* ORDER BY x */", false)]
    [InlineData("SELECT @ORDER BY x FROM t", false)]
    [InlineData("SELECT $ORDER BY x FROM t", false)]
    [InlineData("SELECT #ORDER BY x FROM t", false)]
    [InlineData("SELECT x FROM t ORDER /* keep */ BY x", true)]
    public void ScannerRecognizesOnlyTopLevelOrdering(string query, bool ordered)
        => Assert.Equal(ordered, SqlTextScanner.HasTopLevelOrderBy(query));

    /// <summary>原生参数只替换未引用的完整参数名，重复引用沿用相同 UTC 字面量。</summary>
    [Fact]
    public void NativeBindingPreservesQuotedAndCommentedParameters()
    {
        var values = new Dictionary<string, object?>
        {
            ["Pump"] = "O'Ready",
            ["Start"] = new DateTimeOffset(2026, 12, 3, 8, 0, 0, TimeSpan.FromHours(8))
        };
        var sql = SqlStringHelper.BindParameters("@",
            "SELECT '@Pump', [@Pump], \"@Pump\", `@Pump`, @Pump, @Start, @Start /* @Pump */ -- @Start\nFROM t WHERE x = @PumpSuffix",
            values, QuestDbSqlLiteralEncoder.Encode);
        Assert.Contains("'@Pump', [@Pump], \"@Pump\", `@Pump`, 'O''Ready'", sql, StringComparison.Ordinal);
        Assert.Equal(2, sql.Split("2026-12-03T00:00:00.000000Z", StringSplitOptions.None).Length - 1);
        Assert.Contains("/* @Pump */ -- @Start\nFROM t WHERE x = @PumpSuffix", sql, StringComparison.Ordinal);
    }

    /// <summary>目录筛选以 schema 与表名成对参数化，不能跨 schema 串入同名对象。</summary>
    [Theory]
    [InlineData(DatabaseType.MySql, "TABLE_SCHEMA = DATABASE()")]
    [InlineData(DatabaseType.PostgreSql, "TABLE_SCHEMA NOT IN")]
    [InlineData(DatabaseType.SqlServer, "TABLE_CATALOG = DB_NAME()")]
    public async Task MetadataFiltersKeepSchemaTablePairs(DatabaseType databaseType, string scope)
    {
        using var provider = DbProviderFactory.Create(databaseType);
        using var ado = new MetadataQueryCapture(provider);
        await provider.CreateDbMaintenance(ado).GetColumnMetadataAsync([("a", "same"), ("b", "other'")], 17);
        Assert.Contains(scope, ado.Sql, StringComparison.Ordinal);
        Assert.Contains("(TABLE_SCHEMA = @schema_0 AND TABLE_NAME = @table_0) OR (TABLE_SCHEMA = @schema_1 AND TABLE_NAME = @table_1)", ado.Sql, StringComparison.Ordinal);
        Assert.DoesNotContain("other'", ado.Sql, StringComparison.Ordinal);
        Assert.Equal(new object?[] { "a", "same", "b", "other'" }, ado.Values);
        Assert.Equal(17, ado.MaxRows);
        await provider.CreateDbMaintenance(ado)!.GetColumnMetadataAsync([("a", "same"), ("b", "other'")], 5, maxRowsPerTable: 3);
        var pageClause = databaseType == DatabaseType.SqlServer ? "OFFSET 0 ROWS FETCH NEXT 3 ROWS ONLY" : "LIMIT 3 OFFSET 0";
        Assert.Equal(2, ado.Sql.Split(pageClause, StringSplitOptions.None).Length - 1);
        Assert.Contains(") AS column_metadata_0 UNION ALL SELECT * FROM (", ado.Sql, StringComparison.Ordinal);
        Assert.Equal(new object?[] { "a", "same", "b", "other'" }, ado.Values);
        Assert.Equal(5, ado.MaxRows);
        Assert.Equal(2, ado.Calls);
    }
}
