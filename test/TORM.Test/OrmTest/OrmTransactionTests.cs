using Xunit;
using DatabaseType = TORM.DatabaseType;

namespace ThingsGatewayRuntime.Test.OrmTest;

public class OrmTransactionTests : OrmTestBase
{
    #region UseTranAsync without return value

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Transaction_UseTranAsync_CommitsSuccessfully(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            await db.UseTranAsync(async () =>
            {
                await db.Insertable(CreateTestUser()).ExecuteAsync();
                await db.Insertable(CreateTestUser(2)).ExecuteAsync();
            });

            var count = await db.Queryable<TestUser>().CountAsync();
            Assert.Equal(2, count);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Transaction_UseTranAsync_RollsBackOnException(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            {
                await db.UseTranAsync(async () =>
                {
                    await db.Insertable(CreateTestUser()).ExecuteAsync();
                    throw new InvalidOperationException("Test exception");
                });
            });

            var count = await db.Queryable<TestUser>().CountAsync();
            Assert.Equal(0, count);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Transaction_UseTranAsync_MixedOperations_CommitsSuccessfully(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            await db.UseTranAsync(async () =>
            {
                // 插入
                await db.Insertable(CreateTestUser()).ExecuteAsync();

                // 更新
                var user = CreateTestUser(2);
                await db.Insertable(user).ExecuteAsync();
                user.Name = "UpdatedName";
                await db.Updateable(user).ExecuteAsync();

                // 删除
                await db.Deleteable<TestUser>().Where(x => x.Id == 2).ExecuteAsync();
            });

            var results = await db.Queryable<TestUser>().ToListAsync();
            Assert.Single(results);
            Assert.Equal(1, results[0].Id);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    #endregion

    #region UseTranAsync with return value

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Transaction_UseTranAsync_WithReturnValue_ReturnsResult(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var result = await db.UseTranAsync(async () =>
            {
                await db.Insertable(CreateTestUser()).ExecuteAsync();
                await db.Insertable(CreateTestUser(2)).ExecuteAsync();
                return await db.Queryable<TestUser>().CountAsync();
            });

            Assert.Equal(2, result);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Transaction_UseTranAsync_WithReturnValue_RollsBackOnException(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            {
                await db.UseTranAsync(async () =>
                {
                    await db.Insertable(CreateTestUser()).ExecuteAsync();
                    throw new InvalidOperationException("Test exception");
                });
            });

            var count = await db.Queryable<TestUser>().CountAsync();
            Assert.Equal(0, count);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Transaction_UseTranAsync_WithReturnValue_ReturnsComplexResult(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var result = await db.UseTranAsync(async () =>
            {
                await db.Insertable(CreateTestUser()).ExecuteAsync();
                await db.Insertable(CreateTestUser(2)).ExecuteAsync();
                await db.Insertable(CreateTestUser(3)).ExecuteAsync();

                var users = await db.Queryable<TestUser>().ToListAsync();
                return new
                {
                    Count = users.Count,
                    Names = users.Select(u => u.Name).ToList(),
                    TotalAge = users.Sum(u => u.Age)
                };
            });

            Assert.Equal(3, result.Count);
            Assert.Equal(3, result.Names.Count);
            Assert.Equal(25 + 25 + 25, result.TotalAge);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    #endregion

    #region Nested transactions

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Transaction_NestedUseTranAsync_OuterCommitInnerCommit(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            // 嵌套事务不被支持，所以测试嵌套事务应该抛出异常
            await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            {
                await db.UseTranAsync(async () =>
                {
                    await db.Insertable(CreateTestUser()).ExecuteAsync();

                    // 嵌套事务应该抛出异常
                    await db.UseTranAsync(async () =>
                    {
                        await db.Insertable(CreateTestUser(2)).ExecuteAsync();
                    });
                });
            });
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Transaction_NestedUseTranAsync_OuterCommitInnerRollback(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            {
                await db.UseTranAsync(async () =>
                {
                    await db.Insertable(CreateTestUser()).ExecuteAsync();

                    await db.UseTranAsync(async () =>
                    {
                        await db.Insertable(CreateTestUser(2)).ExecuteAsync();
                        throw new InvalidOperationException("Inner transaction exception");
                    });
                });
            });

            var count = await db.Queryable<TestUser>().CountAsync();
            Assert.Equal(0, count); // 整个事务都应该回滚
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    #endregion

    #region Transaction with Saveable and BulkCopy

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Transaction_UseTranAsync_WithSaveable_CommitsSuccessfully(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestSaveableEntity>();

            await db.UseTranAsync(async () =>
            {
                var entity = new TestSaveableEntity { Id = 1, Name = "transaction_test", Score = 90 };
                await db.Saveable(entity).ExecuteAsync();
            });

            var result = await db.Queryable<TestSaveableEntity>().FirstAsync();
            Assert.NotNull(result);
            Assert.Equal("transaction_test", result.Name);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Transaction_UseTranAsync_WithBulkCopy_CommitsSuccessfully(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestSaveableEntity>();

            await db.UseTranAsync(async () =>
            {
                var entities = new List<TestSaveableEntity>
                {
                    new() { Id = 1, Name = "bulk1", Score = 90 },
                    new() { Id = 2, Name = "bulk2", Score = 80 }
                };
                await db.BulkCopy<TestSaveableEntity>().BulkInsertAsync(entities);
            });

            var count = await db.Queryable<TestSaveableEntity>().CountAsync();
            Assert.Equal(2, count);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    #endregion

    #region Test Models

    [OrmTable(TableName = "TestSaveableEntity")]
    public class TestSaveableEntity
    {
        [OrmColumn(IsPrimaryKey = true)]
        public int Id { get; set; }

        public string? Name { get; set; }

        public int Score { get; set; }
    }

    #endregion
}
