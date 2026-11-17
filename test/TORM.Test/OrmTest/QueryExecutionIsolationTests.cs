using Xunit;

namespace TGateway.Test.OrmTest;

/// <summary>终结操作只改变本次执行，顺序复用查询时保留选择、排序和分页配置。</summary>
public class QueryExecutionIsolationTests : OrmTestBase
{
    /// <summary>聚合、首条和分页交错执行后，原查询仍能读取完整实体并保持同一筛选结果。</summary>
    [Fact]
    public async Task TerminalOperations_ShouldNotMutateFollowingQueries()
    {
        using var db = CreateSqliteClient();
        var cancellationToken = TestContext.Current.CancellationToken;
        await db.CodeFirst!.InitTableAsync<TestUser>(cancellationToken);
        await db.InsertableRange(Enumerable.Range(1, 3).Select(age => new TestUser { Name = $"u{age}", Age = age })).ExecuteAsync(cancellationToken);
        var query = db.Queryable<TestUser>().Where(row => row.Age > 0).OrderBy(row => row.Id);
        Assert.Equal(3, await query.MaxAsync(row => row.Age, cancellationToken));
        Assert.Equal(1, await query.MinAsync(row => row.Age, cancellationToken));
        Assert.Equal(6, await query.SumAsync(row => row.Age, cancellationToken));
        Assert.Equal("u1", (await query.FirstAsync(cancellationToken))!.Name);
        var page = await query.ToPageListAsync(2, 1, cancellationToken);
        Assert.Equal(3, page.Total);
        Assert.Equal("u2", Assert.Single(page.Records).Name);
        Assert.Equal(new[] { "u1", "u2", "u3" }, (await query.ToListAsync(cancellationToken)).Select(row => row.Name));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => query.FirstAsync(new CancellationToken(true)));
        Assert.Equal(3, await query.CountAsync(cancellationToken));
        Assert.Equal(3, (await query.ToListAsync(cancellationToken)).Count);
    }
}
