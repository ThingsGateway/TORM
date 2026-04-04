using Xunit;
using DatabaseType = TORM.DatabaseType;

namespace ThingsGatewayRuntime.Test.OrmTest;

public class TransactionTests : OrmTestBase
{
    #region BeginTransaction / CommitTransaction

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Transaction_Commit_PersistsData(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestSaveableEntity>();

            await db.UseTranAsync(async () =>
            {
                await db.Insertable(new TestSaveableEntity { Id = 1, Name = "alice", Score = 90 }).ExecuteAsync();
                await db.Insertable(new TestSaveableEntity { Id = 2, Name = "bob", Score = 80 }).ExecuteAsync();
            });

            var results = await db.Queryable<TestSaveableEntity>().ToListAsync();
            Assert.Equal(2, results.Count);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    #endregion

    #region RollbackTransaction

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Transaction_Rollback_DiscardsData(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestSaveableEntity>();

            await db.Ado.BeginTransactionAsync();
            await db.Insertable(new TestSaveableEntity { Id = 1, Name = "alice", Score = 90 }).ExecuteAsync();
            await db.Ado.RollbackTransactionAsync();

            var results = await db.Queryable<TestSaveableEntity>().ToListAsync();
            Assert.Empty(results);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    #endregion

    #region UseTranAsync with exception

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task UseTranAsync_Exception_RollsBack(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestSaveableEntity>();

            await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            {
                await db.UseTranAsync(async () =>
                {
                    await db.Insertable(new TestSaveableEntity { Id = 1, Name = "alice", Score = 90 }).ExecuteAsync();
                    throw new InvalidOperationException("test error");
                });
            });

            var results = await db.Queryable<TestSaveableEntity>().ToListAsync();
            Assert.Empty(results);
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
    public async Task UseTranAsync_WithReturnValue_CommitsAndReturning(DatabaseType dbType, string connectionString)
    {
        try
        {
            using var db = await CreateClient(dbType, connectionString);
            await db.CodeFirst!.InitTableAsync<TestSaveableEntity>();

            var result = await db.UseTranAsync(async () =>
            {
                await db.Insertable(new TestSaveableEntity { Id = 1, Name = "alice", Score = 90 }).ExecuteAsync();
                return 42;
            });

            Assert.Equal(42, result);
            var results = await db.Queryable<TestSaveableEntity>().ToListAsync();
            Assert.Single(results);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    #endregion

    #region Transaction state errors

    [Fact]
    public async Task BeginTransaction_WhenAlreadyActive_Throws()
    {
        var dbPath = Path.Combine(Path.GetTempPath(), $"tran_err_{Guid.NewGuid():N}.db");
        using var db = await CreateClient(DatabaseType.Sqlite, $"Data Source={dbPath}");
        try
        {
            await db.CodeFirst!.InitTableAsync<TestSaveableEntity>();
            await db.Ado.BeginTransactionAsync();

            await Assert.ThrowsAsync<InvalidOperationException>(
                () => db.Ado.BeginTransactionAsync());

            await db.Ado.RollbackTransactionAsync();
        }
        finally
        {
            if (File.Exists(dbPath)) try { File.Delete(dbPath); } catch { }
        }
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public async Task CommitTransaction_WhenNoActive_Throws(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => db.Ado.CommitTransactionAsync());
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public async Task RollbackTransaction_WhenNoActive_Throws(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => db.Ado.RollbackTransactionAsync());
    }

    #endregion

    #region Transaction with Saveable

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Transaction_Saveable_CommitPersists(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestSaveableEntity>();

            await db.UseTranAsync(async () =>
            {
                var entities = new List<TestSaveableEntity>
                {
                    new() { Id = 1, Name = "alice", Score = 90 },
                    new() { Id = 2, Name = "bob", Score = 80 },
                };
                await db.Saveable(entities).ExecuteAsync();
            });

            var results = await db.Queryable<TestSaveableEntity>().ToListAsync();
            Assert.Equal(2, results.Count);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    #endregion

    #region Transaction with BulkCopy

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Transaction_BulkCopy_CommitPersists(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestSaveableEntity>();

            await db.UseTranAsync(async () =>
            {
                var entities = Enumerable.Range(1, 20).Select(i => new TestSaveableEntity
                {
                    Id = i,
                    Name = $"user_{i}",
                    Score = i * 10,
                }).ToList();
                await db.BulkCopy<TestSaveableEntity>().BulkInsertAsync(entities);
            });

            var results = await db.Queryable<TestSaveableEntity>().ToListAsync();
            Assert.Equal(20, results.Count);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Transaction_BulkCopy_RollbackDiscardsData(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestSaveableEntity>();

            await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            {
                await db.UseTranAsync(async () =>
                {
                    var entities = Enumerable.Range(1, 10).Select(i => new TestSaveableEntity
                    {
                        Id = i,
                        Name = $"user_{i}",
                        Score = i * 10,
                    }).ToList();
                    await db.BulkCopy<TestSaveableEntity>().BulkInsertAsync(entities);
                    throw new InvalidOperationException("rollback test");
                });
            });

            var results = await db.Queryable<TestSaveableEntity>().ToListAsync();
            Assert.Empty(results);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    #endregion
}
