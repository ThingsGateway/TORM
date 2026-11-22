using Xunit;

namespace TGateway.Test.OrmTest;

/// <summary>四库验证固定布尔谓词不生成参数，混合捕获条件的查询、更新和删除仍使用正确参数作用域。</summary>
public sealed class BooleanLiteralContractTests : OrmTestBase
{
    /// <summary>复用布尔查询，并在同一真实表执行带其它参数的增改删，防止移除固定参数后序号或方言出错。</summary>
    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task BooleanPredicatesUseDialectConstantsAndPreserveCapturedParameters(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        var table = "bool_literals_" + Guid.NewGuid().ToString("N");
        try
        {
            await db.CodeFirst!.As(table).InitTableAsync<TestUser>();
            await db.InsertableRange(new[]
            {
                new TestUser { Name = "active-low", IsActive = true, Age = 10, CreateTime = DateTime.UtcNow },
                new TestUser { Name = "inactive-low", IsActive = false, Age = 20, CreateTime = DateTime.UtcNow },
                new TestUser { Name = "active-high", IsActive = true, Age = 30, CreateTime = DateTime.UtcNow },
                new TestUser { Name = "inactive-high", IsActive = false, Age = 40, CreateTime = DateTime.UtcNow }
            }).As(table).ExecuteAsync();
            var active = db.Queryable<TestUser>().As(table).Where(row => row.IsActive).OrderBy(row => row.Age);
            Assert.Empty(active.ToSql().Parameters);
            Assert.Equal(new[] { "active-low", "active-high" }, (await active.ToListAsync()).Select(row => row.Name));
            Assert.Equal(2, (await active.ToListAsync()).Count);
            var inactive = db.Queryable<TestUser>().As(table).Where(row => !row.IsActive);
            Assert.Empty(inactive.ToSql().Parameters);
            Assert.Equal(2, (await inactive.ToListAsync()).Count);
            var cutoff = 20;
            var mixed = db.Queryable<TestUser>().As(table).Where(row => row.IsActive && row.Age >= cutoff);
            Assert.Single(mixed.ToSql().Parameters);
            Assert.Equal("active-high", Assert.Single(await mixed.ToListAsync()).Name);
            Assert.Equal(1, await db.Updatable<TestUser>().As(table).SetColumns(row => new TestUser { Age = 99 })
                .Where(row => row.IsActive && row.Age >= cutoff).ExecuteAsync());
            Assert.Equal(2, await db.Deletable<TestUser>().As(table).Where(row => !row.IsActive).Where(row => row.Age >= cutoff).ExecuteAsync());
            Assert.Equal(new[] { 10, 99 }, (await active.ToListAsync()).Select(row => row.Age));
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, table);
        }
    }
}
