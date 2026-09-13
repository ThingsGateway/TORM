using Xunit;

using DatabaseType = TORM.DatabaseType;

namespace ThingsGatewayRuntime.Test.OrmTest;

/// <summary>
/// 验证 Select 投影对可空值类型 Value 成员的列解析：
/// <c>x =&gt; x.NullableProp!.Value</c> 必须按 NullableProp 列生成 SQL，而不是把 "Value" 当列名。
/// </summary>
public class ExpressionHelperNullableProjectionTests : OrmTestBase
{
    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Select_NullableValue_GeneratesColumnSql(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Queryable<TestUser>()
            .Where(x => x.Age > 0)
            .Select(x => x.NullableAge!.Value)
            .ToSql();

        Assert.Contains(db.DbProvider.QuoteName("NullableAge"), sql);
        Assert.DoesNotContain(db.DbProvider.QuoteName("Value"), sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Select_AnonymousNullableValue_GeneratesColumnSql(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Queryable<TestUser>()
            .Select(x => new { x.Name, Counter = x.NullableAge!.Value })
            .ToSql();

        Assert.Contains(db.DbProvider.QuoteName("NullableAge"), sql);
        Assert.DoesNotContain(db.DbProvider.QuoteName("Value"), sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Distinct_NullableValue_GeneratesColumnSql(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Queryable<TestUser>()
            .Select(x => x.NullableAge!.Value)
            .Distinct()
            .ToSql();

        Assert.Contains("DISTINCT", sql);
        Assert.Contains(db.DbProvider.QuoteName("NullableAge"), sql);
    }
}
