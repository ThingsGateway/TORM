using Xunit;

namespace TGateway.Test.OrmTest;

/// <summary>验证剩余分表契约及新发现的事务边界，所有断言均通过公开业务入口。</summary>
public sealed class SplitTableCompletionTests : OrmTestBase
{
    /// <summary>预览必须包含真实物理表，裁剪只使用必然成立的时间范围，不能误解释 OR 或 NOT。</summary>
    [Fact]
    public async Task PreviewAndPruning_UsePhysicalTablesAndSafeDateBounds()
    {
        using var db = CreateSqliteClient();
        await db.InsertableRange(Enumerable.Range(1, 3).Select(month => Month(month, month, month))).SplitTable().ExecuteAsync();
        var boundary = new DateTime(2024, 2, 1);
        var query = db.Queryable<SplitOptimizationMonth>().Where(row => row.Time >= boundary).Split();
        boundary = new DateTime(2024, 3, 1);
        Assert.Throws<InvalidOperationException>(() => query.ToSql());
        var preview = await query.ToSqlAsync();
        Assert.DoesNotContain("opt_month_202401", preview.Sql);
        Assert.Contains("opt_month_202402", preview.Sql);
        Assert.Equal(2, (await query.ToListAsync()).Count);
        var command = query.ToSqlString(preview.Sql, preview.Parameters);
        using (var reader = await db.Ado.ExecuteReaderAsync(command.Sql, command.Parameters))
        {
            var count = 0;
            while (await reader.ReadAsync()) count++;
            Assert.Equal(2, count);
        }
        Assert.Equal(3, await db.Queryable<SplitOptimizationMonth>().Split()
            .Where(row => row.Time >= boundary || row.Id == 1 || row.Id == 2).CountAsync());
        Assert.Equal(2, await db.Queryable<SplitOptimizationMonth>().Split().Where(row => !(row.Time >= boundary)).CountAsync());
        Assert.Equal(2, await db.Queryable<SplitOptimizationMonth>().Split().Where(row => (row.Time >= boundary) == false).CountAsync());
        Assert.Equal(2, await db.Queryable<SplitOptimizationMonth>().Split().Where(row => (row.Time >= boundary) != true).CountAsync());
        var projected = await db.Queryable<SplitOptimizationMonth>().Split().Select(row => row.Amount).Sum<int>().ToSqlAsync();
        Assert.Contains("SUM", projected.Sql);
        Assert.Contains("opt_month_202401", projected.Sql);
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => query.ToSqlAsync(canceled.Token));
    }

    /// <summary>跨表重复主键和跨表页边界均不重复或漏读，续页不查询总数且不能污染原查询。</summary>
    [Fact]
    public async Task CursorPaging_UsesPhysicalTableAndCompleteKeyWithoutCount()
    {
        using var db = CreateSqliteClient();
        await db.InsertableRange(from month in Enumerable.Range(1, 3) from id in Enumerable.Range(1, 4) select Month(id, month, id))
            .SplitTable().ExecuteAsync();
        var sql = new List<string>();
        db.Aop.OnLogExecuting = (text, _) => sql.Add(text);
        var query = db.Queryable<SplitOptimizationMonth>().Split();
        string? cursor = null;
        var all = new List<SplitOptimizationMonth>();
        do
        {
            var page = await query.ToCursorPageAsync(5, cursor);
            all.AddRange(page.Records);
            cursor = page.NextCursor;
            Assert.Equal(page.HasMore, cursor != null);
            if (cursor != null)
                await Assert.ThrowsAsync<ArgumentException>(() => db.Queryable<SplitOptimizationMonth>().Split()
                    .Where(row => row.Id > 1).ToCursorPageAsync(5, cursor));
        } while (cursor != null);
        Assert.Equal(12, all.Count);
        Assert.Equal(12, all.Select(row => (row.Time, row.Id)).Distinct().Count());
        Assert.Equal(3, all[0].Time.Month);
        Assert.Equal(1, all[^1].Time.Month);
        Assert.DoesNotContain(sql, text => text.Contains("COUNT(", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(12, (await query.ToListAsync()).Count);
        await Assert.ThrowsAsync<ArgumentException>(() => query.ToCursorPageAsync(5, "invalid"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => query.OrderBy(row => row.Id).ToCursorPageAsync(5));
    }

    /// <summary>空二进制主键跨页及跨表恢复时保持字节类型，令牌损坏和长度超限直接拒绝。</summary>
    [Fact]
    public async Task CursorPaging_RoundTripsEmptyAndBinaryKeys()
    {
        using var db = CreateSqliteClient();
        await db.InsertableRange(from month in Enumerable.Range(1, 2)
                                 from id in new byte[][] { [], [0], [1], [1, 0] }
                                 select new SplitCursorBinaryRow { Id = id, Time = new DateTime(2024, month, 1) }).SplitTable().ExecuteAsync();
        var query = db.Queryable<SplitCursorBinaryRow>().Split();
        string? cursor = null;
        var records = new List<SplitCursorBinaryRow>();
        do
        {
            var page = await query.ToCursorPageAsync(1, cursor);
            records.AddRange(page.Records);
            cursor = page.NextCursor;
        } while (cursor != null);
        Assert.Equal(8, records.Count);
        Assert.Equal(8, records.Select(row => (row.Time, Convert.ToHexString(row.Id))).Distinct().Count());
        Assert.Empty(records[0].Id);
        Assert.Equal(new byte[] { 1, 0 }, records[^1].Id);
        await Assert.ThrowsAsync<ArgumentException>(() => query.ToCursorPageAsync(1, new string('A', 32769)));
    }

    /// <summary>全是已存在记录的合并仍须原子回滚；Savable 同样不能留下前一张表的更新。</summary>
    [Fact]
    public async Task ExistingOnlyMergeAndSavable_RollBackEveryPhysicalTable()
    {
        using var db = CreateSqliteClient();
        await db.InsertableRange(new[] { Month(1, 1, 10), Month(2, 2, 20), Month(3, 2, 30) }).SplitTable().ExecuteAsync();
        var updates = new[] { Month(1, 1, 40), Month(2, 2, 50) };
        updates[1].Value = "v3";
        await Assert.ThrowsAnyAsync<Exception>(() => db.BulkCopy<SplitOptimizationMonth>().SplitTable().BulkMergeAsync(updates));
        Assert.Equal(10, (await db.Queryable<SplitOptimizationMonth>().Split().Where(row => row.Id == 1).FirstAsync())!.Amount);
        await Assert.ThrowsAnyAsync<Exception>(() => db.Savable(updates).SplitTable().ExecuteAsync());
        Assert.Equal(10, (await db.Queryable<SplitOptimizationMonth>().Split().Where(row => row.Id == 1).FirstAsync())!.Amount);
        var save = db.Savable(new[] { Month(1, 1, 40), Month(4, 2, 50) }).SplitTable();
        var separated = await save.SplitAsync();
        Assert.Single(separated.ToInsert);
        Assert.Single(separated.ToUpdate);
        Assert.Equal(2, await save.ExecuteAsync());
        Assert.Equal(4, await db.Queryable<SplitOptimizationMonth>().Split().CountAsync());
    }

    /// <summary>显式搬移先定位原快照，目标失败时保留旧记录，不允许静默修改主键。</summary>
    [Fact]
    public async Task ExplicitMove_IsAtomicAndPreservesIdentity()
    {
        using var db = CreateSqliteClient();
        var original = Month(1, 1, 10);
        await db.InsertableRange(new[] { original, Month(1, 2, 20) }).SplitTable().ExecuteAsync();
        await Assert.ThrowsAnyAsync<Exception>(() => db.MoveSplitTableAsync(original, Month(1, 2, 30)));
        Assert.Equal(1, await db.Queryable<SplitOptimizationMonth>().As("opt_month_202401").CountAsync());
        Assert.Equal(1, await db.MoveSplitTableAsync(original, Month(1, 3, 30)));
        Assert.Equal(0, await db.Queryable<SplitOptimizationMonth>().As("opt_month_202401").CountAsync());
        Assert.Equal(1, await db.Queryable<SplitOptimizationMonth>().As("opt_month_202403").CountAsync());
        await Assert.ThrowsAsync<ArgumentException>(() => db.MoveSplitTableAsync(Month(1, 3, 30), Month(2, 4, 40)));
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.Updatable<SplitOptimizationMonth>().Split()
            .SetColumns(row => new SplitOptimizationMonth { Time = new DateTime(2024, 5, 1) }).Where(row => row.Id == 1).ExecuteAsync());
    }

    /// <summary>所有提供程序实际执行新查询、保存和协调入口，验证外部事务内多次写入的锁重入及回滚容量。</summary>
    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task CompletionContracts_ExecuteOnEveryProvider(DatabaseType databaseType, string connectionString)
    {
        using var db = new OrmClient(new ConnectionConfig { DatabaseType = databaseType, ConnectionString = connectionString });
        var name = "complete_" + Guid.NewGuid().ToString("N")[..16];
        try
        {
            await db.DbMaintenance!.CreateDatabaseAsync();
            await db.InsertableRange(new[] { Month(1, 1, 10), Month(1, 2, 20) }).As(name).SplitTable().ExecuteAsync();
            Assert.Equal(2, (await db.Queryable<SplitOptimizationMonth>().As(name).Split().ToCursorPageAsync(5)).Records.Count);
            var first = await db.Queryable<SplitOptimizationMonth>().As(name).Split().ToCursorPageAsync(1);
            var second = await db.Queryable<SplitOptimizationMonth>().As(name).Split().ToCursorPageAsync(1, first.NextCursor);
            Assert.Equal(2, first.Records[0].Time.Month);
            Assert.Equal(1, second.Records[0].Time.Month);
            Assert.False(second.HasMore);
            var boundary = new DateTime(2024, 2, 1);
            var preview = await db.Queryable<SplitOptimizationMonth>().As(name).Split().Where(row => row.Time >= boundary).ToSqlAsync();
            Assert.DoesNotContain(name + "_202401", preview.Sql);
            Assert.Equal(2, await db.Savable(new[] { Month(1, 1, 30), Month(2, 2, 40) }).As(name).SplitTable().ExecuteAsync());
            Assert.Equal(1, await db.MoveSplitTableAsync(Month(1, 1, 30), Month(1, 3, 30), name));
            db.ConnectionConfig.CoordinateSplitTableWrites = true;
            var rowName = name + "_rows";
            await db.CodeFirst!.EnsureTableAsync(rowName + "_1", EntityInfo.GetEntityInfo<SplitOptimizationDateKey>());
            await db.Ado.BeginTransactionAsync(isolationLevel: databaseType == DatabaseType.Sqlite
                ? System.Data.IsolationLevel.Serializable : System.Data.IsolationLevel.ReadCommitted);
            await db.Insertable(new SplitOptimizationDateKey { Id = new DateTime(2024, 1, 1) }).As(rowName).SplitTable().ExecuteAsync();
            await db.Insertable(new SplitOptimizationDateKey { Id = new DateTime(2024, 1, 2) }).As(rowName).SplitTable().ExecuteAsync();
            await db.Ado.RollbackTransactionAsync();
            await db.Insertable(new SplitOptimizationDateKey { Id = new DateTime(2024, 1, 3) }).As(rowName).SplitTable().ExecuteAsync();
            Assert.Equal(1, await db.Queryable<SplitOptimizationDateKey>().As(rowName + "_1").CountAsync());
            await db.Insertable(new SplitOptimizationDateKey { Id = new DateTime(2024, 1, 4) }).As(rowName).SplitTable().ExecuteAsync();
            Assert.Equal(2, await db.Queryable<SplitOptimizationDateKey>().As(rowName + "_1").CountAsync());
            await db.Insertable(new SplitOptimizationDateKey { Id = new DateTime(2024, 1, 5) }).As(rowName).SplitTable().ExecuteAsync();
            Assert.Equal(1, await db.Queryable<SplitOptimizationDateKey>().As(rowName + "_2").CountAsync());
            if (databaseType is DatabaseType.PostgreSql or DatabaseType.SqlServer)
                await VerifySchemaIsolationAsync(db, name);
            await VerifyCompositeCursorAsync(db, name + "_composite");
            if (databaseType == DatabaseType.SqlServer)
                await VerifySqlServerTableNamesAsync(db, name);
            if (databaseType == DatabaseType.PostgreSql)
            {
                var upper = name.ToUpperInvariant();
                try
                {
                    db.ConnectionConfig.CacheSplitTableCatalog = true;
                    await db.Insertable(Month(99, 1, 99)).As(upper).SplitTable().ExecuteAsync();
                    Assert.Equal(3, await db.Queryable<SplitOptimizationMonth>().As(name).Split().CountAsync());
                    Assert.Equal(1, await db.Queryable<SplitOptimizationMonth>().As(upper).Split().CountAsync());
                }
                finally { await DropTablesByPatternAsync(db, upper + "%"); }
            }
        }
        finally
        {
            if (db.Ado.Transaction != null)
                await db.Ado.RollbackTransactionAsync();
            await DropTablesByPatternAsync(db, name + "%");
            db.Dispose();
            if (databaseType == DatabaseType.Sqlite)
            {
                var path = new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder(connectionString).DataSource;
                File.Delete(path);
                foreach (var file in Directory.EnumerateFiles(Path.GetDirectoryName(path)!, Path.GetFileName(path) + ".*.torm-lock"))
                    File.Delete(file);
            }
        }
    }

    /// <summary>SQLite 文件锁等待可取消，取消不能释放其它客户端外部事务持有的锁。</summary>
    [Fact]
    public async Task CoordinatedWrites_CancelWaiterWithoutReleasingOwner()
    {
        await using var fixture = new SplitTableTestDatabase();
        var db = fixture.Db;
        db.ConnectionConfig.CoordinateSplitTableWrites = true;
        await db.CodeFirst!.EnsureTableAsync("opt_row_1", EntityInfo.GetEntityInfo<SplitOptimizationRow>());
        await db.Ado.BeginTransactionAsync();
        await db.Insertable(new SplitOptimizationRow { Id = 1 }).SplitTable().ExecuteAsync();
        using var other = db.CopyCurrentConnection();
        using var timeout = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => other.Insertable(new SplitOptimizationRow { Id = 2 })
            .SplitTable().ExecuteAsync(timeout.Token));
        await db.Ado.CommitTransactionAsync();
        await other.Insertable(new SplitOptimizationRow { Id = 2 }).SplitTable().ExecuteAsync();
        Assert.Equal(1, await other.Queryable<SplitOptimizationRow>().As("opt_row_1").CountAsync());
        Assert.Equal(1, await other.Queryable<SplitOptimizationRow>().As("opt_row_2").CountAsync());
        await using var held = await db.DbProvider.AcquireSplitTableWriteLockAsync(db.Ado, "opt_row", default);
        await other.Ado.BeginTransactionAsync();
        try
        {
            using var budget = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            await Assert.ThrowsAsync<InvalidOperationException>(() => other.Insertable(new SplitOptimizationRow { Id = 3 })
                .SplitTable().ExecuteAsync(budget.Token));
            Assert.NotNull(other.Ado.Transaction);
            using var third = db.CopyCurrentConnection();
            using var canceled = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => third.Insertable(new SplitOptimizationRow { Id = 3 })
                .SplitTable().ExecuteAsync(canceled.Token));
        }
        finally { await other.Ado.RollbackTransactionAsync(); }
        await held.DisposeAsync();
        await other.Insertable(new SplitOptimizationRow { Id = 3 }).SplitTable().ExecuteAsync();
        Assert.Equal(1, await other.Queryable<SplitOptimizationRow>().As("opt_row_3").CountAsync());
    }

    /// <summary>服务器会话即使禁用池重置，取消等待也不能释放拥有者，淘汰拥有者后锁必须能再次取得。</summary>
    [Fact]
    public async Task ServerCoordination_DiscardsPhysicalSessionAndKeepsOwner()
    {
        foreach (var values in AllAvailableDbTypes())
            if ((DatabaseType)values[0] != DatabaseType.Sqlite)
                await VerifyServerSessionDiscardAsync((DatabaseType)values[0], (string)values[1]);
    }

    /// <summary>使用独占逻辑锁实际取消两次等待，再淘汰持锁会话，验证池重置配置不影响退场。</summary>
    private static async Task VerifyServerSessionDiscardAsync(DatabaseType type, string connectionString)
    {
        if (type == DatabaseType.MySql)
            connectionString = new MySqlConnector.MySqlConnectionStringBuilder(connectionString) { ConnectionReset = false }.ConnectionString;
        if (type == DatabaseType.PostgreSql)
            connectionString = new Npgsql.NpgsqlConnectionStringBuilder(connectionString) { NoResetOnClose = true }.ConnectionString;
        using var owner = new OrmClient(new ConnectionConfig { DatabaseType = type, ConnectionString = connectionString });
        using var waiter = owner.CopyCurrentConnection();
        var name = "lock_" + Guid.NewGuid().ToString("N")[..16];
        await using var held = await owner.DbProvider.AcquireSplitTableWriteLockAsync(owner.Ado, name, default);
        using (var canceled = new CancellationTokenSource(TimeSpan.FromMilliseconds(150)))
            await Assert.ThrowsAnyAsync<Exception>(() => waiter.DbProvider.AcquireSplitTableWriteLockAsync(waiter.Ado, name, canceled.Token));
        using (var canceled = new CancellationTokenSource(TimeSpan.FromMilliseconds(150)))
            await Assert.ThrowsAnyAsync<Exception>(() => waiter.DbProvider.AcquireSplitTableWriteLockAsync(waiter.Ado, name, canceled.Token));
        await owner.DbProvider.DiscardSplitTableWriteSessionAsync(owner.Ado.DbConnection);
        using var budget = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        await using var acquired = await waiter.DbProvider.AcquireSplitTableWriteLockAsync(waiter.Ado, name, budget.Token);
    }

    /// <summary>错误分配在写入前失败并回收整批；已开始写入的租约即使未 Complete 也须等事务结束。</summary>
    [Fact]
    public async Task PublicReservations_RejectInvalidAllocationAndRetainInFlightCapacity()
    {
        using var db = CreateSqliteClient();
        var service = new CustomReservationSplitTableService(1) { InvalidAllocation = true };
        db.RowCountSplitTableService = service;
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.Insertable(new SplitOptimizationRow { Id = 1 }).SplitTable().ExecuteAsync());
        Assert.Empty(await db.DbMaintenance!.GetTableNamesAsync());
        service.InvalidAllocation = false;
        await db.Insertable(new SplitOptimizationRow { Id = 1 }).SplitTable().ExecuteAsync();
        Assert.Equal(1, await db.Queryable<SplitOptimizationRow>().As("opt_row_1").CountAsync());
        var leases = await service.ReserveTablesAsync("opt_row", 1, db.Ado);
        var lease = Assert.Single(leases);
        await db.CodeFirst!.EnsureTableAsync(lease.TableName, EntityInfo.GetEntityInfo<SplitOptimizationRow>());
        await db.Ado.BeginTransactionAsync();
        lease.Enlist(db.Ado);
        await db.Insertable(new SplitOptimizationRow { Id = 2 }).As(lease.TableName).ExecuteAsync();
        lease.ReleasePending();
        await db.Ado.CommitTransactionAsync();
        await db.Insertable(new SplitOptimizationRow { Id = 3 }).SplitTable().ExecuteAsync();
        Assert.Equal(1, await db.Queryable<SplitOptimizationRow>().As("opt_row_2").CountAsync());
        Assert.Equal(1, await db.Queryable<SplitOptimizationRow>().As("opt_row_3").CountAsync());
    }

    /// <summary>目录读取倒序不能改变实体首匹配规则；重复主键只修改按名称升序的第一张物理表。</summary>
    [Fact]
    public async Task DuplicateKeys_KeepFirstEntityRoutingTarget()
    {
        using var db = CreateSqliteClient();
        await db.Insertable(new SplitOptimizationRow { Id = 1, Value = "first" }).SplitTable().ExecuteAsync();
        await db.Insertable(new SplitOptimizationRow { Id = 1, Value = "second" }).SplitTable().ExecuteAsync();
        Assert.Equal(1, await db.Updatable(new SplitOptimizationRow { Id = 1, Value = "changed" }).SplitTable().ExecuteAsync());
        Assert.Equal("changed", (await db.Queryable<SplitOptimizationRow>().As("opt_row_1").FirstAsync())!.Value);
        Assert.Equal("second", (await db.Queryable<SplitOptimizationRow>().As("opt_row_2").FirstAsync())!.Value);
        Assert.Equal(1, await db.Deletable(new SplitOptimizationRow { Id = 1 }).Split().ExecuteAsync());
        Assert.Equal(0, await db.Queryable<SplitOptimizationRow>().As("opt_row_1").CountAsync());
        Assert.Equal(1, await db.Queryable<SplitOptimizationRow>().As("opt_row_2").CountAsync());
    }

    /// <summary>构造不同月份的独立唯一业务值，便于检查物理索引及原子修改。</summary>
    private static SplitOptimizationMonth Month(int id, int month, int amount)
        => new() { Id = id, Time = new DateTime(2024, month, 1), Value = "v" + id, Amount = amount };

    /// <summary>每页只取两条，让相同首键及跨表重复完整键都实际经过继续谓词。</summary>
    private static async Task VerifyCompositeCursorAsync(OrmClient db, string name)
    {
        await db.InsertableRange(from month in Enumerable.Range(1, 2)
                                 from part in Enumerable.Range(1, 2)
                                 from id in new[] { "a", "b", "c" }
                                 select new SplitCursorCompositeRow { Part = part, Id = id, Time = new DateTime(2024, month, 1) })
            .As(name).SplitTable().ExecuteAsync();
        string? cursor = null;
        var records = new List<SplitCursorCompositeRow>();
        do
        {
            var page = await db.Queryable<SplitCursorCompositeRow>().As(name).Split().ToCursorPageAsync(2, cursor);
            records.AddRange(page.Records);
            cursor = page.NextCursor;
        } while (cursor != null);
        Assert.Equal(12, records.Count);
        Assert.Equal(12, records.Select(row => (row.Time, row.Part, row.Id)).Distinct().Count());
        Assert.Equal((2, 1, "a"), (records[0].Time.Month, records[0].Part, records[0].Id));
        Assert.Equal((1, 2, "c"), (records[^1].Time.Month, records[^1].Part, records[^1].Id));
    }

    /// <summary>表名中的右引号及最大合法长度不能破坏自动主键约束，建表、写入、读取及删除均走真实入口。</summary>
    private static async Task VerifySqlServerTableNamesAsync(OrmClient db, string name)
    {
        foreach (var table in new[] { name + "]quoted", name.PadRight(db.DbProvider.MaxIdentifierLength, 'x') })
        {
            try
            {
                await db.CodeFirst!.EnsureTableAsync(table, EntityInfo.GetEntityInfo<SplitOptimizationDateKey>());
                await db.Insertable(new SplitOptimizationDateKey { Id = new DateTime(2024, 1, 1) }).As(table).ExecuteAsync();
                Assert.Equal(1, await db.Queryable<SplitOptimizationDateKey>().As(table).CountAsync());
            }
            finally { await db.DbMaintenance!.DropTableAsync(table); }
        }
    }

    /// <summary>不同默认 schema 内同名分表、列和索引必须隔离；连接身份由不同搜索路径或数据库用户明确区分。</summary>
    private static async Task VerifySchemaIsolationAsync(OrmClient admin, string name)
    {
        var schema = name + "_schema";
        var table = name + "_schema_table";
        var login = name + "_user";
        var type = admin.ConnectionConfig.DatabaseType;
        var password = "Torm_" + Guid.NewGuid().ToString("N") + "!A1";
        OrmClient? scoped = null;
        var schemaCreated = false;
        var loginCreated = false;
        var userCreated = false;
        try
        {
            await admin.Ado.ExecuteNonQueryAsync("CREATE SCHEMA " + admin.DbProvider.QuoteName(schema));
            schemaCreated = true;
            string connection;
            if (type == DatabaseType.PostgreSql)
            {
                var options = new Npgsql.NpgsqlConnectionStringBuilder(admin.ConnectionConfig.ConnectionString) { SearchPath = schema };
                connection = options.ConnectionString;
            }
            else
            {
                await admin.Ado.ExecuteNonQueryAsync($"CREATE LOGIN [{login}] WITH PASSWORD='{password}',CHECK_POLICY=OFF");
                loginCreated = true;
                await admin.Ado.ExecuteNonQueryAsync($"CREATE USER [{login}] FOR LOGIN [{login}] WITH DEFAULT_SCHEMA=[{schema}]");
                userCreated = true;
                await admin.Ado.ExecuteNonQueryAsync($"GRANT CONTROL ON SCHEMA::[{schema}] TO [{login}]; GRANT CREATE TABLE TO [{login}]");
                var options = new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(admin.ConnectionConfig.ConnectionString)
                { UserID = login, Password = password, Pooling = false };
                connection = options.ConnectionString;
            }
            scoped = new OrmClient(new ConnectionConfig { DatabaseType = type, ConnectionString = connection, CacheSplitTableCatalog = true });
            await admin.Insertable(Month(1, 1, 10)).As(table).SplitTable().ExecuteAsync();
            await scoped.Insertable(Month(1, 1, 99)).As(table).SplitTable().ExecuteAsync();
            Assert.Equal(99, await scoped.Queryable<SplitOptimizationMonth>().As(table).Split().SumAsync(row => row.Amount));
            Assert.Equal(10, await admin.Queryable<SplitOptimizationMonth>().As(table).Split().SumAsync(row => row.Amount));
            var physical = table + "_202401";
            var index = EntityInfo.GetEntityInfo<SplitOptimizationMonth>().WithTableName(physical).Indexes[0].Name;
            Assert.True(await scoped.DbMaintenance!.TableExistsAsync(physical));
            Assert.True(await scoped.DbMaintenance.IndexExistsAsync(physical, index));
            Assert.Equal(4, (await scoped.DbMaintenance.GetColumnInfosAsync(physical)).Count);
            await scoped.DbMaintenance.DropIndexAsync(physical, index);
            Assert.True(await admin.DbMaintenance!.IndexExistsAsync(physical, index));
            await scoped.CodeFirst!.InitTableAsync(physical, EntityInfo.GetEntityInfo<SplitOptimizationMonth>());
            Assert.True(await scoped.DbMaintenance.IndexExistsAsync(physical, index));
            Assert.Equal(1, await scoped.DbMaintenance.DropSplitTablesAsync<SplitOptimizationMonth>(DateTime.MinValue, DateTime.MaxValue, table));
            Assert.Equal(10, await admin.Queryable<SplitOptimizationMonth>().As(table).Split().SumAsync(row => row.Amount));
        }
        finally
        {
            if (scoped != null)
            {
                await DropTablesByPatternAsync(scoped, table + "%");
                await scoped.DisposeAsync();
            }
            await DropTablesByPatternAsync(admin, table + "%");
            if (userCreated)
                await admin.Ado.ExecuteNonQueryAsync($"DROP USER [{login}]");
            if (schemaCreated)
                await admin.Ado.ExecuteNonQueryAsync("DROP SCHEMA " + admin.DbProvider.QuoteName(schema));
            if (loginCreated)
                await admin.Ado.ExecuteNonQueryAsync($"DROP LOGIN [{login}]");
        }
    }
}
