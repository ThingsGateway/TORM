using System.Text;
using Xunit;

namespace ThingsGatewayRuntime.Test.OrmTest;

/// <summary>查询缓冲直接写入后仍需保持方言转义、安全边界、实际结果及受控分配。</summary>
public sealed class SqlSelectAllocationTests : OrmTestBase
{
    /// <summary>标识符整体引用而不拆分点号，连续右引号必须逐个转义，拒绝非法输入时保留原缓冲。</summary>
    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void QuotedAppendPreservesDialectAndRejectsInvalidNames(DatabaseType type)
    {
        using var db = CreateNoConnectionStringClient(type);
        var provider = db.DbProvider;
        var builder = new StringBuilder("prefix ");
        var name = $"设备.列{provider.QuoteRight}{provider.QuoteRight}尾{provider.QuoteRight}";
        provider.AppendQuotedName(builder, name);
        Assert.Equal("prefix " + provider.QuoteName(name), builder.ToString());
        var original = builder.ToString();
        foreach (var invalid in new[] { "", " ", "line\nbreak", "nul\0end", new string('a', provider.MaxIdentifierLength + 1) })
        {
            Assert.ThrowsAny<ArgumentException>(() => provider.AppendQuotedName(builder, invalid));
            Assert.Equal(original, builder.ToString());
        }
        Assert.ThrowsAny<ArgumentException>(() => provider.AppendQuotedName(builder, null!));
        provider.AppendQuotedName(builder, new string('a', provider.MaxIdentifierLength));
        Assert.EndsWith(provider.QuoteRight, builder.ToString());
    }

    /// <summary>预热后反复生成固定八列 SELECT 主体，不得回退为逐列字符串或主体副本；最终命令字符串不在此测量范围。</summary>
    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void SelectAppendDoesNotAllocatePerColumnOrStatement(DatabaseType type)
    {
        using var db = CreateNoConnectionStringClient(type);
        var sql = db.DbProvider.SqlBuilder;
        var entity = EntityInfo.GetEntityInfo<TestUser>();
        var builder = new StringBuilder(4096);
        for (var index = 0; index < 100; index++) { builder.Clear(); sql.AppendSelectSql(builder, entity); }
        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var index = 0; index < 1000; index++) { builder.Clear(); sql.AppendSelectSql(builder, entity); }
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.True(allocated < 16_384, $"1000 次 SELECT 主体构建累计分配 {allocated} 字节");
        Assert.StartsWith("SELECT ", builder.ToString());
    }

    /// <summary>真实 SQLite 表名含引号和点号，普通、去重、投影别名与分页不能因取消中间字符串而改变结果。</summary>
    [Fact]
    public async Task SqliteQueriesKeepEscapedTableProjectionAndPaging()
    {
        using var db = CreateSqliteClient();
        const string table = "设备.\"明细";
        await db.Ado.ExecuteNonQueryAsync("CREATE TABLE \"设备.\"\"明细\" (Id INTEGER PRIMARY KEY, user_name TEXT, Age INTEGER)");
        await db.Ado.ExecuteNonQueryAsync("INSERT INTO \"设备.\"\"明细\" VALUES (1, '甲', 10), (2, '乙', 20), (3, '丙', 20)");
        var first = await db.Queryable<TestUser>().As(table).OrderBy(x => x.Id).Select("Id", "Name", "Age").FirstAsync();
        Assert.Equal("甲", first!.Name);
        var filtered = await db.Queryable<TestUser>().As(table).Select("Name")
            .Where(x => x.Age == 10 || x.Age == 20).Where(x => x.Id == 2).FirstAsync();
        Assert.Equal("乙", filtered!.Name);
        var ages = await db.Queryable<TestUser>().As(table).OrderBy(x => x.Age).Select(x => x.Age).Distinct().ToListAsync();
        Assert.Equal(new[] { 10, 20 }, ages);
        var page = await db.Queryable<TestUser>().As(table).OrderBy(x => x.Id)
            .Select(x => new OrmQueryableProjectionTests.UserDto { Name = x.Name, Age = x.Age }).Skip(1).Take(1).ToListAsync();
        Assert.Single(page);
        Assert.Equal("乙", page[0].Name);
        Assert.Equal(20, page[0].Age);
    }
}
