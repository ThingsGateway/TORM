using Microsoft.Data.Sqlite;

using Xunit;

namespace TGateway.Test.OrmTest;

/// <summary>通过真实 SQLite 和公开 API 验证分表数据隔离、事务、查询语义及 SQL 往返预算。</summary>
public sealed class SplitTableOptimizationTests : OrmTestBase
{
    /// <summary>下划线和百分号只作为目录候选条件，不能把其它逻辑表纳入更新或删除。</summary>
    [Fact]
    public async Task Routing_RejectsWildcardNeighbors_AndPreservesDatabaseKeyEquality()
    {
        using var db = CreateSqliteClient();
        await db.Insertable(new SplitOptimizationRow { Id = 1, Value = "owned" }).SplitTable().ExecuteAsync();
        await db.CodeFirst!.InitTableAsync("optXrow_0", EntityInfo.GetEntityInfo<SplitOptimizationRow>());
        await db.Insertable(new SplitOptimizationRow { Id = 1, Value = "neighbor" }).As("optXrow_0").ExecuteAsync();
        Assert.Equal(1, await db.Updatable(new SplitOptimizationRow { Id = 1, Value = "changed" }).SplitTable().ExecuteAsync());
        Assert.Equal("changed", (await db.Queryable<SplitOptimizationRow>().As("opt_row_1").FirstAsync())!.Value);
        Assert.Equal(1, await db.Deletable(new SplitOptimizationRow { Id = 1 }).SplitTable().ExecuteAsync());
        Assert.Equal("neighbor", (await db.Queryable<SplitOptimizationRow>().As("optXrow_0").FirstAsync())!.Value);

        var key = new DateTime(2024, 1, 2, 3, 4, 5, DateTimeKind.Utc);
        await db.Insertable(new SplitOptimizationDateKey { Id = key, Value = "original" }).SplitTable().ExecuteAsync();
        Assert.Equal(1, await db.Updatable(new SplitOptimizationDateKey { Id = key, Value = "changed" }).SplitTable().ExecuteAsync());
        await db.Ado.ExecuteNonQueryAsync("CREATE TABLE opt_case_key_1 (Id TEXT PRIMARY KEY COLLATE NOCASE, Value TEXT)");
        await db.Insertable(new SplitOptimizationCaseKey { Id = "UPPER", Value = "original" }).As("opt_case_key_1").ExecuteAsync();
        Assert.Equal(1, await db.Updatable(new SplitOptimizationCaseKey { Id = "upper", Value = "changed" }).SplitTable().ExecuteAsync());
        Assert.Equal("changed", (await db.Queryable<SplitOptimizationCaseKey>().Split().FirstAsync())!.Value);
    }

    /// <summary>原生批量入口和标识返回必须遵循分表状态，不能写入同名逻辑主表。</summary>
    [Fact]
    public async Task BulkAndIdentity_UsePhysicalTables()
    {
        using var db = CreateSqliteClient();
        await db.CodeFirst!.InitTableAsync<SplitOptimizationMonth>();
        await db.Insertable(Month(1, 1, 10)).ExecuteAsync();
        await db.Insertable(Month(1, 1, 20)).SplitTable().ExecuteAsync();
        var updated = Month(1, 1, 30);
        Assert.Equal(1, await db.BulkCopy<SplitOptimizationMonth>().SplitTable().BulkUpdateAsync([updated]));
        Assert.Equal(10, (await db.Queryable<SplitOptimizationMonth>().FirstAsync())!.Amount);
        Assert.Equal(30, (await db.Queryable<SplitOptimizationMonth>().Split().FirstAsync())!.Amount);
        Assert.Equal(2, await db.BulkCopy<SplitOptimizationMonth>().SplitTable().BulkMergeAsync([Month(1, 1, 40), Month(2, 2, 50)]));
        Assert.Equal(90, await db.Queryable<SplitOptimizationMonth>().Split().SumAsync(row => row.Amount));

        await db.CodeFirst.InitTableAsync<SplitOptimizationIdentity>();
        var id = await db.Insertable(new SplitOptimizationIdentity { Time = new DateTime(2024, 1, 5) }).SplitTable().ExecuteReturnIdentityAsync();
        Assert.True(id > 0);
        Assert.Equal(0, await db.Queryable<SplitOptimizationIdentity>().CountAsync());
        Assert.Equal(id, (await db.Queryable<SplitOptimizationIdentity>().Split().FirstAsync())!.Id);
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.InsertableRange(new[]
        {
            new SplitOptimizationIdentity { Time = new DateTime(2024, 1, 5) },
            new SplitOptimizationIdentity { Time = new DateTime(2024, 2, 5) }
        }).SplitTable().ExecuteReturnIdentityAsync());
        Assert.Equal(1, await db.Queryable<SplitOptimizationIdentity>().Split().CountAsync());
    }

    /// <summary>平均值必须按全部行加权，分页与 DISTINCT 必须先于全局聚合执行。</summary>
    [Fact]
    public async Task Aggregate_UsesGlobalRows_DistinctAndExplicitPaging()
    {
        using var db = CreateSqliteClient();
        await db.InsertableRange(new[] { Month(1, 1, 2), Month(2, 1, 2), Month(3, 2, 8) }).SplitTable().ExecuteAsync();
        Assert.Equal(12, await db.Queryable<SplitOptimizationMonth>().Split().SumAsync(row => row.Amount));
        Assert.Equal(8, await db.Queryable<SplitOptimizationMonth>().Split().MaxAsync(row => row.Amount));
        Assert.Equal(2, await db.Queryable<SplitOptimizationMonth>().Split().MinAsync(row => row.Amount));
        Assert.Equal(12, await db.Queryable<SplitOptimizationMonth>().Split().Select(row => row.Amount).Sum<int>().FirstAsync());
        Assert.Equal(4, await db.Queryable<SplitOptimizationMonth>().Split().Select(row => row.Amount).Avg<double>().FirstAsync());
        Assert.Equal(10, await db.Queryable<SplitOptimizationMonth>().Split().Select(row => row.Amount).Distinct().Sum<int>().FirstAsync());
        Assert.Equal(4, await db.Queryable<SplitOptimizationMonth>().Split().OrderBy(row => row.Id).Take(2).Select(row => row.Amount).Sum<int>().FirstAsync());
        Assert.Equal(3, await db.Queryable<SplitOptimizationMonth>().Split().Select(row => row.Id).Count().FirstAsync());
    }

    /// <summary>每张物理表都应拥有自己的唯一索引，重复切换表名不能改变索引身份。</summary>
    [Fact]
    public async Task UniqueIndexes_AreIndependent_AndSurviveTruncate()
    {
        using var db = CreateSqliteClient();
        await db.InsertableRange(new[] { Month(1, 1, 1, "same"), Month(2, 2, 2, "same") }).SplitTable().ExecuteAsync();
        await Assert.ThrowsAsync<SqliteException>(() => db.Insertable(Month(3, 2, 3, "same")).SplitTable().ExecuteAsync());
        var first = await db.DbMaintenance!.GetIndexInfosAsync("opt_month_202401");
        var second = await db.DbMaintenance.GetIndexInfosAsync("opt_month_202402");
        Assert.NotEqual(Assert.Single(first).IndexName, Assert.Single(second).IndexName);
        var metadata = EntityInfo.GetEntityInfo<SplitOptimizationMonth>();
        Assert.Equal(metadata.WithTableName("p").Indexes[0].Name, metadata.WithTableName("q").WithTableName("p").Indexes[0].Name);
        await db.Ado.ExecuteNonQueryAsync("CREATE TABLE opt_delete_audit (Id INTEGER)");
        await db.Ado.ExecuteNonQueryAsync("CREATE TRIGGER opt_delete_trigger AFTER DELETE ON opt_month_202402 BEGIN INSERT INTO opt_delete_audit VALUES (old.Id); END");
        Assert.True(await db.DbMaintenance.TruncateTableAsync("opt_month_202402"));
        Assert.Equal(1L, Convert.ToInt64(await db.Ado.ExecuteScalarAsync("SELECT COUNT(*) FROM opt_delete_audit")));
        Assert.Single(await db.DbMaintenance.GetIndexInfosAsync("opt_month_202402"));
        await db.Insertable(Month(4, 2, 4, "same")).SplitTable().ExecuteAsync();
        await Assert.ThrowsAsync<SqliteException>(() => db.Insertable(Month(5, 2, 5, "same")).SplitTable().ExecuteAsync());
    }

    /// <summary>空目录在实体修改、投影和聚合中具有相同的空集语义。</summary>
    [Fact]
    public async Task EmptyDirectories_DoNotProbeLogicalOrInventedTables()
    {
        using var db = CreateSqliteClient();
        Assert.Equal(0, await db.Updatable(new SplitOptimizationRow { Id = 1 }).SplitTable().ExecuteAsync());
        Assert.Equal(0, await db.Deletable(new SplitOptimizationRow { Id = 1 }).SplitTable().ExecuteAsync());
        Assert.Empty(await db.Queryable<SplitOptimizationMonth>().Split().Select(row => row.Id).ToListAsync());
        Assert.Null(await db.Queryable<SplitOptimizationMonth>().Split().SumAsync(row => row.Amount));
        Assert.Equal(0, await db.Queryable<SplitOptimizationMonth>().Split().Select(row => row.Id).Count().FirstAsync());
        Assert.Empty(await db.GetRowCountSplitTableService<SplitOptimizationRow>()!.GetTableNamesAsync("opt_row", db.Ado));
    }

    /// <summary>显式长范围只筛选已存在日表，日期服务可以完整枚举且不越过最大日期。</summary>
    [Fact]
    public async Task TimeRanges_IncludeLateTables_AndMaximumDate()
    {
        using var db = CreateSqliteClient();
        await db.Insertable(new SplitOptimizationDay { Id = 1, Time = new DateTime(2026, 10, 31) }).SplitTable().ExecuteAsync();
        Assert.Equal(1, await db.Queryable<SplitOptimizationDay>().Split(new DateTime(1990, 1, 1), new DateTime(2026, 10, 31)).CountAsync());
        var service = new DefaultSplitTableService(SplitTableType.Day);
        Assert.Single(service.GetTableNames("x", DateTime.MaxValue.Date, DateTime.MaxValue));
        Assert.True(service.GetTableNames("x", new DateTime(1990, 1, 1), new DateTime(2026, 10, 31)).Count > 10000);
        Assert.Empty(service.GetTableNames("x", new DateTime(2024, 2, 2), new DateTime(2024, 2, 1)));
        await db.InsertableRange(Hybrid(1, 2)).SplitTable().ExecuteAsync();
        Assert.Equal(0, await db.Queryable<SplitOptimizationHybrid>().Split(new DateTime(2024, 1, 30), new DateTime(2024, 1, 5)).CountAsync());
    }

    /// <summary>超过 SQLite 复合查询分支上限后，计数、排序、投影及 DISTINCT 仍保持全局语义。</summary>
    [Fact]
    public async Task ManyTables_RespectProviderUnionBudget()
    {
        using var db = CreateSqliteClient();
        await db.InsertableRange(Enumerable.Range(1, 501).Select(id => new SplitOptimizationRow { Id = id, Value = "same" }).ToArray()).SplitTable().ExecuteAsync();
        Assert.Equal(501, await db.Queryable<SplitOptimizationRow>().Split().CountAsync());
        Assert.Equal(501, (await db.Queryable<SplitOptimizationRow>().Split().OrderBy(row => row.Id).ToListAsync()).Count);
        Assert.Equal(125751, await db.Queryable<SplitOptimizationRow>().Split().Select(row => row.Id).Sum<int>().FirstAsync());
        Assert.Single(await db.Queryable<SplitOptimizationRow>().Split().Select(row => row.Value).Distinct().ToListAsync());
        Assert.Equal(1, await db.Queryable<SplitOptimizationRow>().Split().Select(row => row.Value).Distinct().Count().FirstAsync());
        var page = await db.Queryable<SplitOptimizationRow>().Split().ToPageListAsync(50, 10);
        Assert.Equal(501, page.Total);
        Assert.Equal(Enumerable.Range(1, 501).OrderByDescending(index => "opt_row_" + index, StringComparer.Ordinal).Skip(490).Take(10),
            page.Records.Select(row => row.Id));
    }

    /// <summary>副本和独立根客户端预热同一空桶后，仍共享同一容量状态。</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Capacity_IsSharedAcrossConnections(bool concurrent)
    {
        await using var file = new SplitTableTestDatabase();
        using var first = file.Db.CopyCurrentConnection();
        using var second = new OrmClient(new ConnectionConfig { DatabaseType = DatabaseType.Sqlite, ConnectionString = file.Db.ConnectionConfig.ConnectionString });
        await first.GetRowCountSplitTableService<SplitOptimizationHybrid>()!.GetTableNameAsync("opt_hybrid_202401", first.Ado);
        await second.GetRowCountSplitTableService<SplitOptimizationHybrid>()!.GetTableNameAsync("opt_hybrid_202401", second.Ado);
        if (concurrent)
            await Task.WhenAll(Task.Run(() => first.InsertableRange(Hybrid(1, 2)).SplitTable().ExecuteAsync()),
                Task.Run(() => second.InsertableRange(Hybrid(3, 4)).SplitTable().ExecuteAsync()));
        else
        {
            await first.InsertableRange(Hybrid(1, 2)).SplitTable().ExecuteAsync();
            await second.InsertableRange(Hybrid(3, 4)).SplitTable().ExecuteAsync();
        }
        Assert.Equal(4, await file.Db.Queryable<SplitOptimizationHybrid>().Split().CountAsync());
        Assert.Equal(2, await file.Db.Queryable<SplitOptimizationHybrid>().As("opt_hybrid_202401_1").CountAsync());
        Assert.Equal(2, await file.Db.Queryable<SplitOptimizationHybrid>().As("opt_hybrid_202401_2").CountAsync());
    }

    /// <summary>首块失败回收整个尾部，后块失败同时回滚已执行数据和对应预留。</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FailedBatch_ReleasesEveryReservation_AndRollsBackEarlierTables(bool bulk)
    {
        using var db = CreateSqliteClient();
        var invalid = Hybrid(1, 1, 2);
        if (bulk)
            await Assert.ThrowsAsync<SqliteException>(() => db.BulkCopy<SplitOptimizationHybrid>().SplitTable().BulkInsertAsync(invalid));
        else
            await Assert.ThrowsAsync<SqliteException>(() => db.InsertableRange(invalid).SplitTable().ExecuteAsync());
        await db.InsertableRange(Hybrid(3, 4)).SplitTable().ExecuteAsync();
        Assert.Equal(2, await db.Queryable<SplitOptimizationHybrid>().As("opt_hybrid_202401_1").CountAsync());
        Assert.Equal(0, await db.Queryable<SplitOptimizationHybrid>().As("opt_hybrid_202401_2").CountAsync());

        await db.Insertable(Month(99, 2, 1)).SplitTable().ExecuteAsync();
        var data = new[] { Month(1, 1, 1), Month(99, 2, 2) };
        if (bulk)
            await Assert.ThrowsAsync<SqliteException>(() => db.BulkCopy<SplitOptimizationMonth>().SplitTable().BulkInsertAsync(data));
        else
            await Assert.ThrowsAsync<SqliteException>(() => db.InsertableRange(data).SplitTable().ExecuteAsync());
        Assert.Equal(0, await db.Queryable<SplitOptimizationMonth>().As("opt_month_202401").CountAsync());
        Assert.Equal(1, await db.Queryable<SplitOptimizationMonth>().Split().CountAsync());
    }

    /// <summary>外部事务回滚及释放必须撤销建表状态和容量，不跳过已回滚的第一个桶。</summary>
    [Fact]
    public async Task ExternalRollback_RestoresCapacityAndInitialization()
    {
        await using var file = new SplitTableTestDatabase();
        var db = file.Db;
        await db.Ado.BeginTransactionAsync();
        await db.InsertableRange(Hybrid(1, 2)).SplitTable().ExecuteAsync();
        await db.Ado.RollbackTransactionAsync();
        Assert.False(await db.DbMaintenance!.TableExistsAsync("opt_hybrid_202401_1"));
        await db.InsertableRange(Hybrid(3, 4)).SplitTable().ExecuteAsync();
        Assert.Equal(2, await db.Queryable<SplitOptimizationHybrid>().As("opt_hybrid_202401_1").CountAsync());
        Assert.False(await db.DbMaintenance.TableExistsAsync("opt_hybrid_202401_2"));
        using (var copy = db.CopyCurrentConnection())
        {
            await copy.Ado.BeginTransactionAsync();
            await copy.InsertableRange(Hybrid(5, 6)).SplitTable().ExecuteAsync();
        }
        await db.InsertableRange(Hybrid(7, 8)).SplitTable().ExecuteAsync();
        Assert.Equal(2, await db.Queryable<SplitOptimizationHybrid>().As("opt_hybrid_202401_2").CountAsync());
    }

    /// <summary>表准备中途失败必须回收全部预留，且不能留下自有事务或空耗首桶。</summary>
    [Fact]
    public async Task PreparationFailure_ReleasesWholeBatchBeforeStartingTransaction()
    {
        using var db = CreateSqliteClient();
        var insert = ((InsertableProvider<SplitOptimizationHybrid>)db.DbProvider.CreateInsertable(db.Ado, Hybrid(1, 2, 3)))
            .WithSplitTableServices(db.GetSplitTableService<SplitOptimizationHybrid>(),
                db.GetRowCountSplitTableService<SplitOptimizationHybrid>(), new FailingSplitTableCodeFirst(db));
        await Assert.ThrowsAsync<InvalidOperationException>(() => insert.SplitTable().ExecuteAsync());
        Assert.Null(db.Ado.Transaction);
        Assert.Equal(0, await db.Queryable<SplitOptimizationHybrid>().As("opt_hybrid_202401_1").CountAsync());
        await db.InsertableRange(Hybrid(4, 5)).SplitTable().ExecuteAsync();
        Assert.Equal(2, await db.Queryable<SplitOptimizationHybrid>().As("opt_hybrid_202401_1").CountAsync());
        Assert.False(await db.DbMaintenance!.TableExistsAsync("opt_hybrid_202401_2"));
    }

    /// <summary>在真实实体执行回调取消首块或后块，已写数据和未执行尾部都必须回收。</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public async Task Cancellation_ReleasesReservationsAndRollsBackData(int cancelAt)
    {
        using var db = CreateSqliteClient();
        using var cancellation = new CancellationTokenSource();
        var seen = 0;
        db.Aop.OnDataExecuting = args =>
        {
            if (args.DataExecutingType == DataExecutingType.Insert && args.Column?.PropertyName == nameof(SplitOptimizationHybrid.Id) && ++seen == cancelAt)
                cancellation.Cancel();
        };
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => db.InsertableRange(Hybrid(1, 2, 3)).SplitTable().ExecuteAsync(cancellation.Token));
        db.Aop.OnDataExecuting = null;
        Assert.Null(db.Ado.Transaction);
        Assert.Equal(0, await db.Queryable<SplitOptimizationHybrid>().Split().CountAsync());
        await db.InsertableRange(Hybrid(4, 5)).SplitTable().ExecuteAsync();
        Assert.Equal(2, await db.Queryable<SplitOptimizationHybrid>().As("opt_hybrid_202401_1").CountAsync());
        Assert.Equal(0, await db.Queryable<SplitOptimizationHybrid>().As("opt_hybrid_202401_2").CountAsync());
    }

    /// <summary>提交取消只能报告结果未知，回调异常不能阻止其它参与者保守保留已执行容量。</summary>
    [Fact]
    public async Task CanceledCommit_ReportsUnknownAndRetainsCapacityConservatively()
    {
        using var db = CreateSqliteClient();
        await db.CodeFirst!.InitTableAsync("opt_hybrid_202401_1", EntityInfo.GetEntityInfo<SplitOptimizationHybrid>());
        await db.Ado.BeginTransactionAsync();
        var outcomes = new List<TransactionOutcome>();
        db.Ado.EnlistTransactionCompletion(_ => throw new InvalidOperationException("Completion listener failed."));
        db.Ado.EnlistTransactionCompletion(outcomes.Add);
        await db.InsertableRange(Hybrid(1, 2)).SplitTable().ExecuteAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => db.Ado.CommitTransactionAsync(new CancellationToken(true)));
        Assert.Null(db.Ado.Transaction);
        Assert.Equal(new TransactionOutcome(false, false), Assert.Single(outcomes));
        Assert.Equal(0, await db.Queryable<SplitOptimizationHybrid>().As("opt_hybrid_202401_1").CountAsync());
        await db.InsertableRange(Hybrid(3, 4)).SplitTable().ExecuteAsync();
        Assert.Equal(2, await db.Queryable<SplitOptimizationHybrid>().As("opt_hybrid_202401_2").CountAsync());
    }

    /// <summary>清理按真实混合表执行，禁用时间服务后读取与写入都使用纯行数策略。</summary>
    [Fact]
    public async Task MaintenanceAndDisabledTime_UseEffectivePhysicalStrategy()
    {
        using var db = CreateSqliteClient();
        await db.InsertableRange(Hybrid(1, 2, 3)).SplitTable().ExecuteAsync();
        Assert.Equal(2, await db.DbMaintenance!.TruncateSplitTablesAsync<SplitOptimizationHybrid>(new DateTime(2024, 1, 1), new DateTime(2024, 1, 31), "opt_hybrid"));
        Assert.Equal(0, await db.Queryable<SplitOptimizationHybrid>().Split().CountAsync());
        Assert.Equal(2, await db.DbMaintenance.DropSplitTablesAsync<SplitOptimizationHybrid>(DateTime.MinValue, DateTime.MaxValue, "opt_hybrid"));
        Assert.Equal(0, await db.Queryable<SplitOptimizationHybrid>().Split().CountAsync());
        db.SplitTableService = new DefaultSplitTableService(SplitTableType.None);
        await db.InsertableRange(Hybrid(4, 5)).SplitTable().ExecuteAsync();
        Assert.Equal(2, await db.Queryable<SplitOptimizationHybrid>().Split().CountAsync());
        Assert.True(await db.DbMaintenance.TableExistsAsync("opt_hybrid_1"));
    }

    /// <summary>热写入一条 SQL；本地首表命中两条 SQL，缺失键两阶段定位，深分页复用计数后只读取所需表。</summary>
    [Fact]
    public async Task HotPaths_StayWithinSqlBudgets_AndRefreshExternalDdl()
    {
        await using var file = new SplitTableTestDatabase(cacheCatalog: true, wal: true);
        var db = file.Db;
        await db.Insertable(Month(1, 1, 1)).SplitTable().ExecuteAsync();
        Assert.Equal("wal", Convert.ToString(await db.Ado.ExecuteScalarAsync("PRAGMA journal_mode")));
        Assert.Contains("Journal Mode=WAL", db.ConnectionConfig.ConnectionString);
        var statements = 0;
        db.Aop.OnLogExecuting = (_, _) => statements++;
        await db.Insertable(Month(2, 1, 2)).SplitTable().ExecuteAsync();
        Assert.Equal(1, statements);
        await db.InsertableRange(Enumerable.Range(1, 100).Select(id => new SplitOptimizationRow { Id = id }).ToArray()).SplitTable().ExecuteAsync();
        await db.Queryable<SplitOptimizationRow>().Split().CountAsync();
        statements = 0;
        Assert.Equal(1, await db.Updatable(new SplitOptimizationRow { Id = 1, Value = "changed" }).SplitTable().ExecuteAsync());
        Assert.Equal(2, statements);
        statements = 0;
        Assert.Equal(0, await db.Updatable(new SplitOptimizationRow { Id = 999 }).SplitTable().ExecuteAsync());
        Assert.Equal(2, statements);
        statements = 0;
        var page = await db.Queryable<SplitOptimizationRow>().Split().ToPageListAsync(10, 10);
        Assert.Equal(100, page.Total);
        Assert.Equal(10, page.Records.Count);
        Assert.Equal(2, statements);
        var expected = Enumerable.Range(1, 100).OrderByDescending(id => $"opt_row_{id}", StringComparer.Ordinal).Skip(90).Take(10);
        Assert.Equal(expected, page.Records.Select(row => row.Id));
        await db.Ado.ExecuteNonQueryAsync("CREATE TABLE opt_row_101 (Id INTEGER PRIMARY KEY, Value TEXT)");
        await db.Ado.ExecuteNonQueryAsync("INSERT INTO opt_row_101 VALUES (101, NULL)");
        db.RefreshSplitTableMetadata();
        Assert.Equal(101, await db.Queryable<SplitOptimizationRow>().Split().CountAsync());
        await db.DbMaintenance!.DropTableAsync("opt_row_101");
        Assert.Equal(100, await db.Queryable<SplitOptimizationRow>().Split().CountAsync());
    }

    /// <summary>每个分表生成独立业务值，显式值可用于制造唯一索引冲突。</summary>
    private static SplitOptimizationMonth Month(int id, int month, int? amount, string? value = null)
        => new() { Id = id, Time = new DateTime(2024, month, 5), Amount = amount ?? 0, Value = value ?? $"v-{id}" };

    /// <summary>固定月份并保持输入顺序，重复编号可制造首块或后块主键冲突。</summary>
    private static SplitOptimizationHybrid[] Hybrid(params int[] ids)
        => ids.Select(id => new SplitOptimizationHybrid { Id = id, Time = new DateTime(2024, 1, 5), Value = $"v-{id}" }).ToArray();
}
