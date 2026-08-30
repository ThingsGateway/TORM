using Xunit;

using DatabaseType = TORM.DatabaseType;

namespace ThingsGatewayRuntime.Test.OrmTest;

/// <summary>
/// 覆盖Savable和BulkMerge事务边界及并发冲突策略。
/// </summary>
public sealed class TransactionConcurrencyIntegrationTests : OrmTestBase
{
    /// <summary>
    /// 验证Savable回退模式的存在性查询、插入和更新始终处于同一事务。
    /// </summary>
    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task SavableFallback_AllProviders_QueriesAndWritesInsideTransaction(DatabaseType dbType, string connectionString)
    {
        const string tableName = "contract_savable_fallback";
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.As(tableName).InitTableAsync<TransactionFallbackEntity>();
            var transactionStates = new List<bool>();
            db.Aop.OnLogExecuting = (_, _) => transactionStates.Add(db.Ado.Transaction != null);

            await db.Savable(new TransactionFallbackEntity { Id = 1, Code = "A", Value = "inserted" })
                .As(tableName)
                .WhereColumns(nameof(TransactionFallbackEntity.Code))
                .ExecuteAsync();

            Assert.NotEmpty(transactionStates);
            Assert.All(transactionStates, Assert.True);
            Assert.Single(await db.Queryable<TransactionFallbackEntity>().As(tableName).ToListAsync());
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, tableName);
        }
    }

    /// <summary>
    /// 验证BulkMerge回退路径在执行存在性查询前已经开启事务。
    /// </summary>
    [Theory]
    [MemberData(nameof(FallbackBulkMergeDbTypes))]
    public async Task BulkMergeFallback_ExistenceQueryRunsInsideTransaction(DatabaseType dbType, string connectionString)
    {
        const string tableName = "contract_bulk_merge_fallback";
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.As(tableName).InitTableAsync<TransactionFallbackEntity>();
            var transactionStates = new List<bool>();
            db.Aop.OnLogExecuting = (_, _) => transactionStates.Add(db.Ado.Transaction != null);

            await db.BulkCopy<TransactionFallbackEntity>()
                .As(tableName)
                .WhereColumns(nameof(TransactionFallbackEntity.Code))
                .BulkMergeAsync([
                    new TransactionFallbackEntity { Id = 1, Code = "A", Value = "merged" },
                ]);

            Assert.NotEmpty(transactionStates);
            Assert.All(transactionStates, Assert.True);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, tableName);
        }
    }

    /// <summary>
    /// 返回实际使用BulkMerge回退实现的SQLite和MySQL测试连接。
    /// </summary>
    public static IEnumerable<object[]> FallbackBulkMergeDbTypes()
    {
        return AllAvailableDbTypes().Where(data => (DatabaseType)data[0] is DatabaseType.Sqlite or DatabaseType.MySql);
    }

    /// <summary>
    /// 验证两个并发回退更新都完成，最终保持单行且采用明确的最后提交者覆盖策略。
    /// </summary>
    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task SavableFallback_ConcurrentUpdates_KeepSingleLastWriterRow(DatabaseType dbType, string connectionString)
    {
        const string tableName = "contract_savable_concurrency";
        using var firstClient = await CreateClient(dbType, connectionString);
        OrmClient? secondClient = null;
        try
        {
            await firstClient.CodeFirst!.As(tableName).InitTableAsync<ConcurrentSavableEntity>();
            await firstClient.Insertable(new ConcurrentSavableEntity { TenantId = 1, Code = "A", Value = "initial" }).As(tableName).ExecuteAsync();
            secondClient = new OrmClient(new ConnectionConfig { DatabaseType = dbType, ConnectionString = connectionString });
            var startGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

            var firstSave = SaveAfterGateAsync(firstClient, tableName, "first", startGate.Task);
            var secondSave = SaveAfterGateAsync(secondClient!, tableName, "second", startGate.Task);
            startGate.SetResult();
            await Task.WhenAll(firstSave, secondSave);

            var rows = await firstClient.Queryable<ConcurrentSavableEntity>().As(tableName).ToListAsync();
            var row = Assert.Single(rows);
            Assert.Contains(row.Value, new[] { "first", "second" });
        }
        finally
        {
            if (secondClient != null)
                await secondClient.DisposeAsync();
            await CleanupTestAsync(firstClient, connectionString, tableName);
        }
    }

    /// <summary>
    /// 验证两个并发回退插入由数据库唯一键解决竞争，最终只能保留一行。
    /// </summary>
    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task SavableFallback_ConcurrentInserts_KeepSingleUniqueRow(DatabaseType dbType, string connectionString)
    {
        const string tableName = "contract_savable_concurrency";
        using var firstClient = await CreateClient(dbType, connectionString);
        OrmClient? secondClient = null;
        try
        {
            await firstClient.CodeFirst!.As(tableName).InitTableAsync<ConcurrentSavableEntity>();
            secondClient = new OrmClient(new ConnectionConfig { DatabaseType = dbType, ConnectionString = connectionString });
            var startGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            using var readBarrier = new CountdownEvent(2);
            using var releaseWrites = new ManualResetEventSlim(false);
            ConfigureExistenceReadBarrier(firstClient, readBarrier, releaseWrites);
            ConfigureExistenceReadBarrier(secondClient, readBarrier, releaseWrites);

            var firstSave = CaptureSaveAfterGateAsync(firstClient, tableName, "first", startGate.Task);
            var secondSave = CaptureSaveAfterGateAsync(secondClient!, tableName, "second", startGate.Task);
            startGate.SetResult();
            var outcomes = await Task.WhenAll(firstSave, secondSave);
            firstClient.Aop.OnLogExecuted = null;
            secondClient.Aop.OnLogExecuted = null;

            Assert.InRange(outcomes.Count(outcome => outcome == null), 1, 2);
            var rows = await firstClient.Queryable<ConcurrentSavableEntity>().As(tableName).ToListAsync();
            var row = Assert.Single(rows);
            Assert.Contains(row.Value!, new[] { "first", "second" });
        }
        finally
        {
            if (secondClient != null)
                await secondClient.DisposeAsync();
            await CleanupTestAsync(firstClient, connectionString, tableName);
        }
    }

    /// <summary>
    /// 等待统一起跑信号后执行强制回退的复合主键保存。
    /// </summary>
    private static async Task SaveAfterGateAsync(OrmClient db, string tableName, string value, Task startGate)
    {
        await startGate;
        await db.Savable(new ConcurrentSavableEntity { TenantId = 1, Code = "A", Value = value })
            .As(tableName)
            .UseLegacyMode()
            .ExecuteAsync();
    }

    /// <summary>
    /// 捕获并发插入的数据库冲突，使测试能够同时断言成功者和最终唯一行。
    /// </summary>
    private static async Task<Exception?> CaptureSaveAfterGateAsync(OrmClient db, string tableName, string value, Task startGate)
    {
        try
        {
            await SaveAfterGateAsync(db, tableName, value, startGate);
            return null;
        }
        catch (Exception exception)
        {
            return exception;
        }
    }

    /// <summary>
    /// 让两个并发保存都完成不存在查询后再开始写入，从而稳定验证唯一键冲突策略。
    /// </summary>
    private static void ConfigureExistenceReadBarrier(OrmClient db, CountdownEvent readBarrier, ManualResetEventSlim releaseWrites)
    {
        db.Aop.OnLogExecuted = (sql, _, _) =>
        {
            if (!sql.TrimStart().StartsWith("SELECT", StringComparison.OrdinalIgnoreCase))
                return;
            readBarrier.Signal();
            if (readBarrier.CurrentCount == 0)
                releaseWrites.Set();
            releaseWrites.Wait(TimeSpan.FromSeconds(30));
        };
    }
}

/// <summary>
/// 使用非唯一业务条件触发Savable传统回退路径。
/// </summary>
[OrmTable(TableName = "contract_savable_fallback")]
public sealed class TransactionFallbackEntity
{
    /// <summary>数据库主键。</summary>
    [OrmColumn(IsPrimaryKey = true)]
    public int Id { get; set; }

    /// <summary>不带唯一约束的回退判断列。</summary>
    public string Code { get; set; } = string.Empty;

    /// <summary>写入结果。</summary>
    public string? Value { get; set; }
}

/// <summary>
/// 使用复合主键验证并发回退保存的唯一性和最后写入策略。
/// </summary>
[OrmTable(TableName = "contract_savable_concurrency")]
public sealed class ConcurrentSavableEntity
{
    /// <summary>复合主键租户部分。</summary>
    [OrmColumn(IsPrimaryKey = true)]
    public int TenantId { get; set; }

    /// <summary>复合主键编码部分。</summary>
    [OrmColumn(IsPrimaryKey = true, Length = 100)]
    public string Code { get; set; } = string.Empty;

    /// <summary>并发写入结果。</summary>
    public string? Value { get; set; }
}
