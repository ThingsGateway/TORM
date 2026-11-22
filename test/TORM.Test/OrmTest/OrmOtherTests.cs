using Xunit;

using DatabaseType = TORM.DatabaseType;

namespace TGateway.Test.OrmTest;

public class OrmOtherTests : OrmTestBase
{
    // ==================== AOP Tests ====================

    #region AOP

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Aop_Property_NotNull(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        Assert.NotNull(db.Aop);
        Assert.NotNull(db.Ado.Aop);
        Assert.Same(db.Aop, db.Ado.Aop);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Aop_OnLogExecuting_CanBeSet(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        string? capturedSql = null;
        db.Aop.OnLogExecuting = (sql, _) => capturedSql = sql;
        Assert.Null(capturedSql);
        // OnLogExecuting is only invoked during actual execution, not ToSql
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Aop_OnLogExecuted_CanBeSet(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        TimeSpan? capturedElapsed = null;
        db.Aop.OnLogExecuted = (_, _, elapsed) => capturedElapsed = elapsed;
        Assert.Null(capturedElapsed);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Aop_OnError_CanBeSet(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        Exception? capturedException = null;
        db.Aop.OnError = (_, _, ex) => capturedException = ex;
        Assert.Null(capturedException);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Aop_OnDataExecuting_CanModifyInsertValue(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var user = CreateTestUser();

        db.Aop.OnDataExecuting = args =>
        {
            if (args.DataExecutingType == DataExecutingType.Insert && args.Column.PropertyName == nameof(TestUser.Name))
            {
                args.Value = "insert_modified";
            }
        };

        var (_, parameters) = db.Insertable(user).ToSql();
        var nameParam = parameters.First(p => p.Key.Contains("user_name"));

        Assert.Equal("insert_modified", user.Name);
        Assert.Equal("insert_modified", nameParam.Value);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Aop_OnDataExecuting_CanModifyUpdateValue(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var user = CreateTestUser();

        db.Aop.OnDataExecuting = args =>
        {
            if (args.DataExecutingType == DataExecutingType.Update && args.Column.PropertyName == nameof(TestUser.Name))
            {
                args.Value = "update_modified";
            }
        };

        var (_, parameters) = db.Updatable(user).ToSql();
        var nameParam = parameters.First(p => p.Key.Contains("user_name"));

        Assert.Equal("update_modified", user.Name);
        Assert.Equal("update_modified", nameParam.Value);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void CopyNew_ShouldPreserveAopConfiguration(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        db.Aop.OnLogExecuting = static (_, _) => { };
        db.Aop.OnDataExecuting = args =>
        {
            if (args.Column.PropertyName == nameof(TestUser.Name))
            {
                args.Value = "copy_root";
            }
        };

        using var copy = db.CopyNew();
        var user = CreateTestUser();
        var (_, parameters) = copy.Insertable(user).ToSql();
        var nameParam = parameters.First(p => p.Key.Contains("user_name"));

        Assert.Same(db.Aop.OnLogExecuting, copy.Aop.OnLogExecuting);
        Assert.Same(db.Aop.OnDataExecuting, copy.Aop.OnDataExecuting);
        Assert.Equal("copy_root", user.Name);
        Assert.Equal("copy_root", nameParam.Value);
    }

    [Fact]
    public void CopyNew_MultiConfig_ShouldPreserveChildAopConfiguration()
    {
        var configs = new List<ConnectionConfig>
        {
            new() { ConfigId = "master", DatabaseType = DatabaseType.Sqlite },
            new() { ConfigId = "child", DatabaseType = DatabaseType.MySql },
        };

        using var db = new OrmClient(configs);
        var child = db.GetConnection("child");
        child.Aop.OnDataExecuting = args =>
        {
            if (args.Column.PropertyName == nameof(TestUser.Name))
            {
                args.Value = "copy_child";
            }
        };

        using var copy = db.CopyNew();
        var copyChild = copy.GetConnection("child");
        var user = CreateTestUser();
        var (_, parameters) = copyChild.Insertable(user).ToSql();
        var nameParam = parameters.First(p => p.Key.Contains("user_name"));

        Assert.Same(child.Aop.OnDataExecuting, copyChild.Aop.OnDataExecuting);
        Assert.Equal("copy_child", user.Name);
        Assert.Equal("copy_child", nameParam.Value);
    }

    #endregion

    // ==================== Multi-Database ToSql Tests ====================

    #region Multi-Database

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_ToSqlString_QuoteName_PerDatabase(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Queryable<TestUser>().ToSql();
        Assert.Contains(db.DbProvider.QuoteName("test_user"), sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Insertable_ToSqlString_PerDatabase(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var user = CreateTestUser();
        var (sql, _) = db.Insertable(user).ToSql();
        Assert.Contains("INSERT INTO", sql);
        Assert.Contains("VALUES", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Updatable_ToSqlString_PerDatabase(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var user = CreateTestUser();
        var (sql, _) = db.Updatable(user).ToSql();
        Assert.Contains("UPDATE", sql);
        Assert.Contains("SET", sql);
        Assert.Contains("WHERE", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Deletable_ToSqlString_PerDatabase(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Deletable<TestUser>()
            .Where(x => x.Age > 20)
            .ToSql();
        Assert.Contains("DELETE FROM", sql);
        Assert.Contains("WHERE", sql);
    }

    [Fact]
    public void Queryable_SqlServer_Paging_UsesOffsetFetch()
    {
        using var db = CreateNoConnectionStringClient(DatabaseType.SqlServer);
        var (sql, _) = db.Queryable<TestUser>().Skip(10).Take(20).ToSql();
        Assert.Contains("OFFSET", sql);
        Assert.Contains("FETCH NEXT", sql);
    }

    [Fact]
    public void Queryable_Sqlite_Paging_UsesLimitOffset()
    {
        using var db = CreateNoConnectionStringClient(DatabaseType.Sqlite);
        var (sql, _) = db.Queryable<TestUser>().Skip(10).Take(20).ToSql();
        Assert.Contains("LIMIT 20", sql);
        Assert.Contains("OFFSET 10", sql);
    }

    #endregion

    // ==================== Composite PK Tests ====================

    #region Composite Primary Key

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Deletable_CompositePK_ToSqlString(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var order = new TestOrder { OrderId = 1, ProductId = 100, OrderName = "Test", Amount = 9.99m };
        var (sql, parameters) = db.Deletable(order).ToSql();
        Assert.Contains("WHERE", sql);
        Assert.Contains(db.DbProvider.QuoteName("OrderId"), sql);
        Assert.Contains(db.DbProvider.QuoteName("ProductId"), sql);
        Assert.Equal(2, parameters.Count);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Updatable_CompositePK_ToSqlString(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var order = new TestOrder { OrderId = 1, ProductId = 100, OrderName = "Updated", Amount = 19.99m };
        var (sql, _) = db.Updatable(order).ToSql();
        Assert.Contains("UPDATE", sql);
        Assert.Contains("SET", sql);
        Assert.Contains("WHERE", sql);
        Assert.Contains(db.DbProvider.QuoteName("OrderId"), sql);
        Assert.Contains(db.DbProvider.QuoteName("ProductId"), sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Insertable_CompositePK_NoIdentity_IncludesPKs(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var order = new TestOrder { OrderId = 1, ProductId = 100, OrderName = "New", Amount = 5.0m };
        var (sql, _) = db.Insertable(order).ToSql();
        Assert.Contains(db.DbProvider.QuoteName("OrderId"), sql);
        Assert.Contains(db.DbProvider.QuoteName("ProductId"), sql);
    }

    #endregion

    // ==================== Full Chain ToSql Tests ====================

    #region Full Chain Scenarios

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_FullChain_Where_OrderBy_Skip_Take(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, parameters) = db.Queryable<TestUser>()
            .Where(x => x.Age > 18)
            .Where(x => x.IsActive)
            .OrderBy(x => x.CreateTime)
            .OrderByDescending(x => x.Score)
            .Skip(20)
            .Take(10)
            .Select(x => new { x.Name, x.Age, x.Score })
            .ToSql();
        Assert.Contains("SELECT", sql);
        Assert.Contains("WHERE", sql);
        Assert.Contains("ORDER BY", sql);
        Assert.Contains($"{db.DbProvider.QuoteName("CreateTime")} ASC", sql);
        Assert.Contains($"{db.DbProvider.QuoteName("Score")} DESC", sql);
        AssertPagingSql(dbType, sql, 20, 10);
        Assert.Contains(db.DbProvider.QuoteName("user_name"), sql);
        Assert.Contains(db.DbProvider.QuoteName("Age"), sql);
        var selectClause = sql.Split("FROM")[0];
        Assert.DoesNotContain(db.DbProvider.QuoteName("IsActive"), selectClause);
        Assert.Equal(18, Assert.Single(parameters).Value);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_PageInput_Simulation(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var current = 2;
        var size = 10;
        var sortFields = new List<string> { "Age desc", "Name asc" };

        var (sql, _) = db.Queryable<TestUser>()
            .OrderBy(sortFields)
            .Skip((current - 1) * size)
            .Take(size)
            .ToSql();

        Assert.Contains("ORDER BY", sql);
        Assert.Contains($"{db.DbProvider.QuoteName("Age")} DESC", sql);
        Assert.Contains($"{db.DbProvider.QuoteName("user_name")} ASC", sql);
        AssertPagingSql(dbType, sql, 10, 10);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Insertable_FullChain_InsertColumns_IgnoreColumns(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var user = CreateTestUser();
        var (sql, parameters) = db.Insertable(user)
            .InsertColumns("Name", "Age", "Score")
            .IgnoreColumns("Score")
            .ToSql();
        Assert.Contains(db.DbProvider.QuoteName("user_name"), sql);
        Assert.Contains(db.DbProvider.QuoteName("Age"), sql);
        Assert.DoesNotContain(db.DbProvider.QuoteName("Score"), sql);
        Assert.Equal(2, parameters.Count);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Updatable_FullChain_UpdateColumns_Where_Expression(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var user = CreateTestUser();
        var (sql, _) = db.Updatable(user)
            .UpdateColumns(x => new { x.Name, x.Score })
            .Where(x => x.Age > 20)
            .ToSql();
        Assert.Contains("SET", sql);
        Assert.Contains(db.DbProvider.QuoteName("user_name"), sql);
        Assert.Contains(db.DbProvider.QuoteName("Score"), sql);
        Assert.DoesNotContain($"{db.DbProvider.QuoteName("Age")} =", sql);
        Assert.Contains("WHERE", sql);
        Assert.Contains(">", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Deletable_FullChain_Where_Expression_AndOr(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Deletable<TestUser>()
            .Where(x => (x.Age > 30 || x.Name!.Contains("test")) && !x.IsActive)
            .ToSql();
        Assert.Contains("DELETE FROM", sql);
        Assert.Contains("WHERE", sql);
        Assert.Contains("OR", sql);
        Assert.Contains("AND", sql);
        Assert.Contains("LIKE", sql);
    }

    #endregion

    // ==================== EnumAsString Tests ====================

    #region EnumAsString

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Insertable_EnumAsString_False_StoresEnumValue(DatabaseType dbType)
    {
        using var db = new OrmClient(new ConnectionConfig { DatabaseType = dbType, EnumAsString = false });
        var user = CreateTestUser();
        user.Status = TestStatus.Inactive;
        var (_, parameters) = db.Insertable(user).ToSql();
        var statusParam = parameters.FirstOrDefault(p => p.Key.Contains("Status"));
        Assert.Equal(1, statusParam.Value);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Insertable_EnumAsString_True_StoresString(DatabaseType dbType)
    {
        using var db = new OrmClient(new ConnectionConfig { DatabaseType = dbType, EnumAsString = true });
        var user = CreateTestUser();
        user.Status = TestStatus.Inactive;
        var (_, parameters) = db.Insertable(user).ToSql();
        var statusParam = parameters.FirstOrDefault(p => p.Key.Contains("Status"));
        Assert.Equal("Inactive", statusParam.Value);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Updatable_EnumAsString_True_StoresString(DatabaseType dbType)
    {
        using var db = new OrmClient(new ConnectionConfig { DatabaseType = dbType, EnumAsString = true });
        var user = CreateTestUser();
        user.Status = TestStatus.Deleted;
        var (_, parameters) = db.Updatable(user).ToSql();
        var statusParam = parameters.FirstOrDefault(p => p.Key.Contains("Status"));
        Assert.Equal("Deleted", statusParam.Value);
    }

    /// <summary>
    /// 验证字符串枚举查询参数使用枚举名称而不是底层数值。
    /// </summary>
    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_EnumAsString_True_UsesEnumName(DatabaseType dbType)
    {
        using var db = new OrmClient(new ConnectionConfig { DatabaseType = dbType, EnumAsString = true });
        var (_, parameters) = db.Queryable<TestUser>()
            .Where(user => user.Status == TestStatus.Inactive)
            .ToSql();

        Assert.Equal("Inactive", Assert.Single(parameters).Value);
    }

    #endregion

    // ==================== ColumnName Mapping Tests ====================

    #region ColumnName Mapping

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_Where_MappedColumnName(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Queryable<TestUser>()
            .Where(x => x.Name == "test")
            .ToSql();
        Assert.Contains(db.DbProvider.QuoteName("user_name"), sql);
        Assert.DoesNotContain(db.DbProvider.QuoteName("Name"), sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Insertable_MappedColumnName(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var user = CreateTestUser();
        var (sql, _) = db.Insertable(user).ToSql();
        Assert.Contains(db.DbProvider.QuoteName("user_name"), sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Updatable_MappedColumnName(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var user = CreateTestUser();
        var (sql, _) = db.Updatable(user).ToSql();
        Assert.Contains(db.DbProvider.QuoteName("user_name"), sql);
    }

    #endregion
}
