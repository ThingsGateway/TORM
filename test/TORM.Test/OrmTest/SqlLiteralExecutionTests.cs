using Xunit;

using DatabaseType = TORM.DatabaseType;

namespace TGateway.Test.OrmTest;

/// <summary>关闭参数化后从真实 SQLite 执行入口验证 SQL 文本和参数值的边界。</summary>
public sealed class SqlLiteralExecutionTests : OrmTestBase
{
    /// <summary>SQLite 在第一个块注释结束符继续执行，后续参数不能被错误地吞入嵌套注释。</summary>
    [Fact]
    public async Task NonParameterizedQuery_ContinuesAfterNonNestedComment()
    {
        using var db = CreateSqliteClient();
        var token = TestContext.Current.CancellationToken;
        await db.CodeFirst!.InitTableAsync<TestUser>(token);
        const string name = "after-comment";
        await db.Insertable(new TestUser { Name = name }).ExecuteAsync(token);
        var query = db.Queryable<TestUser>().Where("/* outer /* @name */ user_name = @name", ("@name", name));
        query.SetUseParameterized(false);
        Assert.Equal(name, Assert.Single(await query.ToListAsync(token)).Name);
    }

    /// <summary>实际方言绑定器同时控制值渲染与批量改名，嵌套能力不能由公共扫描器替所有数据库决定。</summary>
    [Theory]
    [InlineData(DatabaseType.Sqlite, false)]
    [InlineData(DatabaseType.MySql, false)]
    [InlineData(DatabaseType.PostgreSql, true)]
    [InlineData(DatabaseType.SqlServer, true)]
    public void BlockCommentBoundaries_MatchRenderingAndBatchRewrite(DatabaseType databaseType, bool nested)
    {
        using var db = CreateNoConnectionStringClient(databaseType);
        var sql = nested ? "SELECT /* outer /* @id */ @id */ @id" : "SELECT /* outer /* @id */ @id";
        var expected = nested ? "SELECT /* outer /* @id */ @id */ 7" : "SELECT /* outer /* @id */ 7";
        Assert.Equal(expected, SqlStringHelper.GetSqlString("@", sql, new Dictionary<string, object?> { ["@id"] = 7 }, db.DbBind));
        var plan = SqlParameterRewritePlan.Create(sql, [("@id", (object?)7)], db.DbBind!);
        var renamed = nested ? "SELECT /* outer /* @id */ @id */ @id_3" : "SELECT /* outer /* @id */ @id_3";
        Assert.Equal(renamed, plan.Rewrite(3));
    }

    /// <summary>PostgreSQL 数组构造和下标内仍是表达式，参数必须参与展开与批次改名。</summary>
    [Fact]
    public void PostgreSqlArraySubscripts_PreserveExecutableParameters()
    {
        using var db = CreateNoConnectionStringClient(DatabaseType.PostgreSql);
        const string sql = "SELECT (ARRAY[@id, 8])[@id], '@id'";
        Assert.Equal("SELECT (ARRAY[7, 8])[7], '@id'",
            SqlStringHelper.GetSqlString("@", sql, new Dictionary<string, object?> { ["@id"] = 7 }, db.DbBind));
        var plan = SqlParameterRewritePlan.Create(sql, [("@id", (object?)7)], db.DbBind!);
        Assert.Equal("SELECT (ARRAY[@id_3, 8])[@id_3], '@id'", plan.Rewrite(3));
    }

    /// <summary>SQL Server 的系统变量前缀不是普通参数，值渲染与批次改名不能采用不同边界。</summary>
    [Fact]
    public void SqlServerSystemVariables_AreNotRenamedAsParameters()
    {
        using var db = CreateNoConnectionStringClient(DatabaseType.SqlServer);
        const string sql = "SELECT @rowcount, @@rowcount";
        Assert.Equal("SELECT 7, @@rowcount",
            SqlStringHelper.GetSqlString("@", sql, new Dictionary<string, object?> { ["@rowcount"] = 7 }, db.DbBind));
        var plan = SqlParameterRewritePlan.Create(sql, [("@rowcount", (object?)7)], db.DbBind!);
        Assert.Equal("SELECT @rowcount_3, @@rowcount", plan.Rewrite(3));
    }

    /// <summary>插入、查询和更新中的参数标记只在可执行区展开，值内的引号与标记保持原样。</summary>
    [Fact]
    public async Task NonParameterizedCommands_PreserveQuotedAndCommentedTokens()
    {
        using var db = CreateSqliteClient();
        var token = TestContext.Current.CancellationToken;
        await db.CodeFirst!.InitTableAsync<TestUser>(token);
        const string name = "O'Brien @name /* @name */";
        var insert = db.Insertable(new TestUser { Name = name });
        insert.SetUseParameterized(false);
        Assert.Equal(1, await insert.ExecuteAsync(token));
        var query = db.Queryable<TestUser>().Where("user_name = @name AND '@name' = '@name' /* @name */", ("@name", name));
        query.SetUseParameterized(false);
        var row = Assert.Single(await query.ToListAsync(token));
        Assert.Equal(name, row.Name);
        const string changed = "'changed' @id";
        var update = db.Updatable<TestUser>().SetColumns(item => new TestUser { Name = changed })
            .Where(item => item.Id == row.Id);
        update.SetUseParameterized(false);
        Assert.Equal(1, await update.ExecuteAsync(token));
        Assert.Equal(changed, (await db.Queryable<TestUser>().FirstAsync(token))!.Name);
    }
}
