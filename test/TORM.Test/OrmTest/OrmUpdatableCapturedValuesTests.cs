using Xunit;

namespace TGateway.Test.OrmTest;

/// <summary>嵌套捕获成员必须按真实实例求值，并保留更新条件的并发保护。</summary>
public sealed class OrmUpdatableCapturedValuesTests : OrmTestBase
{
    /// <summary>属性链和元组字段链都经真实 SQLite 写入，再回读确认部分更新和旧修订拒绝。</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task NestedCapturedMembersUpdateOnlyTheMatchingRevisionAsync(bool useFields)
    {
        using var db = CreateSqliteClient();
        await db.CodeFirst!.InitTableAsync<TestUser>();
        var original = new TestUser { Name = "Original", Age = 25, Score = 90, IsActive = true };
        await db.Insertable(original).ExecuteAsync();
        var stored = await db.Queryable<TestUser>().FirstAsync();
        Assert.NotNull(stored);
        var replacement = new TestUser { Name = "Verified", Age = 34 };
        var fields = (Name: "Verified", Age: 34);
        var update = useFields
            ? db.Updatable<TestUser>().SetColumns(_ => new TestUser { Name = fields.Name, Age = fields.Age })
            : db.Updatable<TestUser>().SetColumns(_ => new TestUser { Name = replacement.Name, Age = replacement.Age });

        Assert.Equal(1, await update.Where(item => item.Id == stored.Id && item.Age == 25).ExecuteAsync());
        var actual = await db.Queryable<TestUser>().Where(item => item.Id == stored.Id).FirstAsync();
        Assert.NotNull(actual);
        Assert.Equal("Verified", actual.Name);
        Assert.Equal(34, actual.Age);
        Assert.Equal(90, actual.Score);
        Assert.True(actual.IsActive);
        Assert.Equal(0, await db.Updatable<TestUser>().SetColumns(_ => new TestUser { Name = replacement.Name })
            .Where(item => item.Id == stored.Id && item.Age == 25).ExecuteAsync());
    }
}
