using Xunit;

namespace TGateway.Test.OrmTest;

/// <summary>复审分表更改时验证活动租约、浅页成本及可空条件列，不依赖内部状态或反射执行。</summary>
public sealed class SplitTableReviewTests : OrmTestBase
{
    /// <summary>同时验证调用方带参数前缀及由驱动补全前缀的标准参数写法。</summary>
    public static IEnumerable<object[]> InternalParameterCases()
        => AllAvailableDbTypes().SelectMany(database => new[] { "", "@" }
            .Select(prefix => new object[] { database[0], database[1], prefix }));

    /// <summary>续读参数不能覆盖筛选参数；相同月份内多行应按主键连续读取，保留原筛选上界。</summary>
    [Theory]
    [MemberData(nameof(InternalParameterCases))]
    public async Task CursorPaging_PreservesCallerParameterNames(DatabaseType databaseType, string connectionString, string parameterPrefix)
    {
        using var db = await CreateClient(databaseType, connectionString);
        var name = "review_cursor_" + Guid.NewGuid().ToString("N")[..12];
        try
        {
            await db.InsertableRange(new[] { 10, 20, 30 }.Select(id => new SplitOptimizationMonth
            {
                Id = id,
                Time = new DateTime(2024, 1, 1),
                Value = "cursor_" + id
            })).As(name).SplitTable().ExecuteAsync();
            var query = db.Queryable<SplitOptimizationMonth>().As(name).Split()
                .Where(db.DbProvider.QuoteName("Id") + " <= @torm_cursor_0", (parameterPrefix + "torm_cursor_0", 30));
            var first = await query.ToCursorPageAsync(1);
            Assert.Equal(10, Assert.Single(first.Records).Id);
            var second = await query.ToCursorPageAsync(1, first.NextCursor);
            Assert.Equal(20, Assert.Single(second.Records).Id);
            var third = await query.ToCursorPageAsync(1, second.NextCursor);
            Assert.Equal(30, Assert.Single(third.Records).Id);
            Assert.False(third.HasMore);
        }
        finally
        {
            await DropTablesByPatternAsync(db, name + "%");
            CleanupDbFile(connectionString);
        }
    }

    /// <summary>分桶内部宽度参数与调用方筛选同名时分别绑定，不能覆盖筛选上界或把桶宽改成筛选值。</summary>
    [Theory]
    [MemberData(nameof(InternalParameterCases))]
    public async Task TimeBuckets_PreserveCallerParameterNames(DatabaseType databaseType, string connectionString, string parameterPrefix)
    {
        using var db = await CreateClient(databaseType, connectionString);
        var name = "review_bucket_" + Guid.NewGuid().ToString("N")[..12];
        var origin = new DateTime(2024, 1, 1);
        try
        {
            await db.InsertableRange(new[] { 10, 20, 100 }.Select((series, index) => new TimeBucketSplitTestEntity
            {
                Id = index + 1,
                SeriesId = series,
                SampleTime = origin.AddMilliseconds(100 * (index + 1)),
                Value = series,
                State = true
            })).As(name).SplitTable().ExecuteAsync();
            var rows = await db.Queryable<TimeBucketSplitTestEntity>().As(name).Split()
                .Where(db.DbProvider.QuoteName("SeriesId") + " <= @torm_bucket_milliseconds_0",
                    (parameterPrefix + "torm_bucket_milliseconds_0", 30))
                .ToTimeBucketListAsync(row => row.SampleTime, row => row.Value, row => row.State,
                    new OrmTimeBucketQuery { Origin = origin, BucketMilliseconds = 1000, Take = 10, Aggregation = OrmTimeBucketAggregation.Average });
            var bucket = Assert.Single(rows);
            Assert.Equal(0, bucket.BucketIndex);
            Assert.Equal(15m, bucket.Value);
            Assert.True(bucket.State);
        }
        finally
        {
            await DropTablesByPatternAsync(db, name + "%");
            CleanupDbFile(connectionString);
        }
    }

    /// <summary>SQLite 表名大小写别名应清空同一物理表，且自增序列必须按同一名称语义复位。</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SqliteTruncate_ResetsRowsAndIdentityThroughTableAlias(bool useUppercaseAlias)
    {
        await using var fixture = new SplitTableTestDatabase();
        var db = fixture.Db;
        var name = "review_truncate_" + Guid.NewGuid().ToString("N")[..12];
        await db.CodeFirst!.InitTableAsync(name, EntityInfo.GetEntityInfo<SplitOptimizationIdentity>());
        Assert.Equal(1, await db.Insertable(new SplitOptimizationIdentity { Time = new DateTime(2024, 1, 1) })
            .As(name).ExecuteReturnIdentityAsync());
        Assert.True(await db.DbMaintenance!.TruncateTableAsync(useUppercaseAlias ? name.ToUpperInvariant() : name));
        Assert.Equal(0, await db.Queryable<SplitOptimizationIdentity>().As(name).CountAsync());
        Assert.Equal(1, await db.Insertable(new SplitOptimizationIdentity { Time = new DateTime(2024, 1, 2) })
            .As(name).ExecuteReturnIdentityAsync());
    }

    /// <summary>同一 SQLite 文件的驱动标准连接串别名必须共享预热计数，避免第二个客户端把已满桶再次写满。</summary>
    [Theory]
    [InlineData("Data Source")]
    [InlineData("DataSource")]
    [InlineData("Filename")]
    public async Task SqliteConnectionAliases_ShareCapacityAndPreserveWal(string sourceKey)
    {
        await using var file = new SplitTableTestDatabase(wal: true);
        using var other = new OrmClient(new ConnectionConfig
        {
            DatabaseType = DatabaseType.Sqlite,
            ConnectionString = file.Db.ConnectionConfig.ConnectionString.Replace("Data Source=", sourceKey + "=")
        });
        await file.Db.GetRowCountSplitTableService<SplitOptimizationHybrid>()!.GetTableNameAsync("opt_hybrid_202401", file.Db.Ado);
        await other.GetRowCountSplitTableService<SplitOptimizationHybrid>()!.GetTableNameAsync("opt_hybrid_202401", other.Ado);
        await file.Db.InsertableRange(new[]
        {
            new SplitOptimizationHybrid { Id = 1, Time = new DateTime(2024, 1, 1) },
            new SplitOptimizationHybrid { Id = 2, Time = new DateTime(2024, 1, 1) }
        }).SplitTable().ExecuteAsync();
        await other.InsertableRange(new[]
        {
            new SplitOptimizationHybrid { Id = 3, Time = new DateTime(2024, 1, 1) },
            new SplitOptimizationHybrid { Id = 4, Time = new DateTime(2024, 1, 1) }
        }).SplitTable().ExecuteAsync();
        Assert.Equal(2, await file.Db.Queryable<SplitOptimizationHybrid>().As("opt_hybrid_202401_1").CountAsync());
        Assert.Equal(2, await file.Db.Queryable<SplitOptimizationHybrid>().As("opt_hybrid_202401_2").CountAsync());
        Assert.Equal("wal", Convert.ToString(await other.Ado.ExecuteScalarAsync("PRAGMA journal_mode")));
    }

    /// <summary>更新和删除分别覆盖实际数据库；PostgreSQL 中只在后缀大小写上不同的物理表是独立对象。</summary>
    public static IEnumerable<object[]> CatalogMutationCases()
        => AllAvailableDbTypes().SelectMany(database => new[] { false, true }
            .Select(delete => new object[] { database[0], database[1], delete }));

    /// <summary>自定义目录的条件修改必须沿用提供程序名称语义，不能在读取目录后用忽略大小写的字典拒绝独立物理表。</summary>
    [Theory]
    [MemberData(nameof(CatalogMutationCases))]
    public async Task ConditionalMutations_RespectCustomCatalogNames(DatabaseType databaseType, string connectionString, bool delete)
    {
        using var db = await CreateClient(databaseType, connectionString);
        var prefix = "review_catalog_" + Guid.NewGuid().ToString("N")[..12];
        var tables = new[] { prefix + "_a", prefix + (databaseType == DatabaseType.PostgreSql ? "_A" : "_b") };
        db.RowCountSplitTableService = new CatalogRowCountSplitTableService(tables);
        try
        {
            for (var index = 0; index < tables.Length; index++)
            {
                await db.CodeFirst!.InitTableAsync(tables[index], EntityInfo.GetEntityInfo<SplitOptimizationRow>());
                await db.Insertable(new SplitOptimizationRow { Id = index + 1, Value = "initial" }).As(tables[index]).ExecuteAsync();
            }
            var affected = delete
                ? await db.Deletable<SplitOptimizationRow>().As(prefix).Split().Where(row => row.Id > 0).ExecuteAsync()
                : await db.Updatable<SplitOptimizationRow>().As(prefix).Split().Where(row => row.Id > 0)
                    .SetColumns(row => new SplitOptimizationRow { Value = "changed" }).ExecuteAsync();
            Assert.Equal(2, affected);
            foreach (var table in tables)
            {
                var rows = await db.Queryable<SplitOptimizationRow>().As(table).ToListAsync();
                if (delete)
                    Assert.Empty(rows);
                else
                    Assert.Equal("changed", Assert.Single(rows).Value);
            }
        }
        finally
        {
            await DropTablesByPatternAsync(db, prefix + "%");
            CleanupDbFile(connectionString);
        }
    }

    /// <summary>空目录的数值聚合、日期列投影及异步 SQL 预览必须可执行，不能由未定类型的空列触发数据库类型错误。</summary>
    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task EmptyCatalog_ExecutesTypedAggregatesAndProjections(DatabaseType databaseType, string connectionString)
    {
        using var db = await CreateClient(databaseType, connectionString);
        var name = "review_empty_" + Guid.NewGuid().ToString("N")[..12];
        try
        {
            Assert.Null(await db.Queryable<SplitOptimizationMonth>().As(name).Split().SumAsync(row => row.Amount));
            Assert.Empty(await db.Queryable<SplitOptimizationMonth>().As(name).Split().Select(row => row.Time).ToListAsync());
            Assert.Equal(0, await db.Queryable<SplitOptimizationMonth>().As(name).Split().Select(row => row.Amount).Count().FirstAsync());
            var source = db.Queryable<SplitOptimizationMonth>().As(name).Split();
            var preview = source.Select(row => row.Amount).Sum<int>();
            var statement = await preview.ToSqlAsync();
            var command = source.ToSqlString(statement.Sql, statement.Parameters);
            Assert.IsType<DBNull>(await db.Ado.ExecuteScalarAsync(command.Sql, command.Parameters));
            Assert.Empty(await db.GetSplitTableNamesAsync<SplitOptimizationMonth>(DateTime.MinValue, DateTime.MaxValue, name));
        }
        finally { CleanupDbFile(connectionString); }
    }

    /// <summary>全库或 schema 内唯一的索引名仍归属指定物理表，误传邻表不能删除其它表的唯一约束。</summary>
    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task DropIndex_PreservesIndexesOwnedByAnotherTable(DatabaseType databaseType, string connectionString)
    {
        using var db = await CreateClient(databaseType, connectionString);
        var prefix = "review_index_" + Guid.NewGuid().ToString("N")[..12];
        var first = prefix + "_a";
        var second = prefix + "_b";
        var index = prefix + "_unique";
        try
        {
            await db.CodeFirst!.InitTableAsync(first, EntityInfo.GetEntityInfo<SplitReviewRow>());
            await db.CodeFirst.InitTableAsync(second, EntityInfo.GetEntityInfo<SplitReviewRow>());
            await db.DbMaintenance!.CreateIndexAsync(first, index, [nameof(SplitReviewRow.Value)], true);
            await db.Insertable(new SplitReviewRow { Id = 1, Value = "same" }).As(first).ExecuteAsync();
            var error = await Record.ExceptionAsync(() => db.DbMaintenance.DropIndexAsync(second, index));
            Assert.True(error == null || error is System.Data.Common.DbException);
            Assert.True(await db.DbMaintenance.IndexExistsAsync(first, index));
            await Assert.ThrowsAnyAsync<System.Data.Common.DbException>(() =>
                db.Insertable(new SplitReviewRow { Id = 2, Value = "same" }).As(first).ExecuteAsync());
            Assert.True(await db.DbMaintenance.DropIndexAsync(
                databaseType == DatabaseType.Sqlite ? first.ToUpperInvariant() : first,
                databaseType == DatabaseType.Sqlite ? index.ToUpperInvariant() : index));
            Assert.False(await db.DbMaintenance.IndexExistsAsync(first, index));
        }
        finally
        {
            await DropTablesByPatternAsync(db, prefix + "%");
            CleanupDbFile(connectionString);
        }
    }

    /// <summary>SQLite 的临时索引可与主库索引同名，删除主库索引时必须保留临时表上的独立索引。</summary>
    [Fact]
    public async Task SqliteDropIndex_DoesNotDeleteShadowingTemporaryIndex()
    {
        using var db = CreateSqliteClient();
        await db.CodeFirst!.InitTableAsync("review_main", EntityInfo.GetEntityInfo<SplitReviewRow>());
        await db.DbMaintenance!.CreateIndexAsync("review_main", "review_shared_index", [nameof(SplitReviewRow.Value)]);
        await db.Ado.ExecuteNonQueryAsync("CREATE TEMP TABLE review_temporary (Value TEXT)");
        await db.Ado.ExecuteNonQueryAsync("CREATE INDEX temp.review_shared_index ON review_temporary (Value)");
        Assert.True(await db.DbMaintenance.DropIndexAsync("review_main", "review_shared_index"));
        Assert.False(await db.DbMaintenance.IndexExistsAsync("review_main", "review_shared_index"));
        Assert.True(await db.DbMaintenance.IndexExistsAsync("review_temporary", "review_shared_index", "temp"));
    }

    /// <summary>显式同步其它表不能使已发放但尚未写入的容量再次分配，当前表同步也必须保留活动额度。</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ExplicitSchemaSync_PreservesOutstandingReservations(bool sameTable)
    {
        using var db = CreateSqliteClient();
        var service = new RowCountSplitTableService(2);
        var first = await service.ReserveTablesAsync("review_reserved", 2, db.Ado);
        IReadOnlyList<IRowCountTableReservation> second = [];
        try
        {
            await db.CodeFirst!.InitTableAsync(sameTable ? "review_reserved_1" : "review_unrelated",
                EntityInfo.GetEntityInfo<SplitOptimizationDateKey>());
            second = await service.ReserveTablesAsync("review_reserved", 2, db.Ado);
            Assert.Equal("review_reserved_1", Assert.Single(first).TableName);
            Assert.Equal("review_reserved_2", Assert.Single(second).TableName);
        }
        finally
        {
            foreach (var lease in first.Concat(second)) lease.ReleasePending();
        }
    }

    /// <summary>有界浅页只读取所需的物理表，不为 First 或 Take 扫描全部历史表计数；空表和筛选未命中继续向后读取。</summary>
    [Fact]
    public async Task ShallowReads_DoNotCountHistoricalTables()
    {
        using var db = CreateSqliteClient();
        await db.InsertableRange(Enumerable.Range(1, 12).Select(month => new SplitOptimizationMonth
        {
            Id = month,
            Time = new DateTime(2024, month, 1),
            Value = "month_" + month
        })).SplitTable().ExecuteAsync();
        var commands = new List<string>();
        db.Aop.OnLogExecuting = (sql, _) => commands.Add(sql);
        Assert.Equal(12, (await db.Queryable<SplitOptimizationMonth>().Split().FirstAsync())!.Id);
        Assert.Equal(new[] { 12, 11, 10 }, (await db.Queryable<SplitOptimizationMonth>().Split().Take(3).ToListAsync()).Select(row => row.Id));
        Assert.Equal(1, (await db.Queryable<SplitOptimizationMonth>().Split().Where(row => row.Id == 1).FirstAsync())!.Id);
        Assert.Empty(await db.Queryable<SplitOptimizationMonth>().Split().Where(row => row.Id == 100).Take(3).ToListAsync());
        Assert.DoesNotContain(commands, sql => sql.Contains("COUNT(", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>可空自定义条件应与非分表保存使用相同的分类规则，单个空值和混合批次都不能把存量行误判为插入。</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task NullableRoutingKeys_RecognizeExistingRows(int count)
    {
        using var db = CreateSqliteClient();
        var rows = Enumerable.Range(1, count).Select(day => new SplitOptimizationDateKey
        {
            Id = new DateTime(2024, 1, day),
            Value = day == 1 ? null : "existing"
        }).ToArray();
        await db.InsertableRange(rows).SplitTable().ExecuteAsync();
        var separated = await db.Savable(rows).WhereColumns(row => row.Value).SplitTable().SplitAsync();
        Assert.Empty(separated.ToInsert);
        Assert.Equal(count, separated.ToUpdate.Count);
    }

    /// <summary>可空整数条件键在四库实际执行单行与多行路由及所有修改入口，既检查空值分类也检查更新结果。</summary>
    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task NullableKeys_ModifyThroughEverySplitEntry(DatabaseType databaseType, string connectionString)
    {
        using var db = await CreateClient(databaseType, connectionString);
        var prefix = "review_keys_" + Guid.NewGuid().ToString("N")[..12];
        try
        {
            for (var count = 1; count <= 2; count++)
            {
                var name = prefix + "_" + count;
                var rows = Enumerable.Range(1, count).Select(id => new SplitReviewRow { Id = id, Key = null, Value = "initial" }).ToArray();
                await db.InsertableRange(rows).As(name).SplitTable().ExecuteAsync();
                foreach (var row in rows) row.Value = "update";
                Assert.Equal(count, await db.UpdatableRange(rows).As(name).WhereColumns(row => new { row.Id, row.Key })
                    .UpdateColumns(row => row.Value).SplitTable().ExecuteAsync());
                foreach (var row in rows) row.Value = "save";
                Assert.Equal(count, await db.Savable(rows).As(name).WhereColumns(row => new { row.Id, row.Key })
                    .UpdateColumns(row => row.Value).SplitTable().ExecuteAsync());
                foreach (var row in rows) row.Value = "bulk_update";
                Assert.Equal(count, await db.BulkCopy<SplitReviewRow>().As(name).WhereColumns(row => new { row.Id, row.Key })
                    .SplitTable().BulkUpdateAsync(rows));
                foreach (var row in rows) row.Value = "bulk_merge";
                Assert.Equal(count, await db.BulkCopy<SplitReviewRow>().As(name).WhereColumns(row => new { row.Id, row.Key })
                    .SplitTable().BulkMergeAsync(rows));
                Assert.All(await db.Queryable<SplitReviewRow>().As(name).Split().ToListAsync(), row => Assert.Equal("bulk_merge", row.Value));
            }
        }
        finally
        {
            await DropTablesByPatternAsync(db, prefix + "%");
            CleanupDbFile(connectionString);
        }
    }

    /// <summary>大量桶中间的额度先归还后应优先复用，部分桶补满、重复归还及推进新桶都保持原有分配顺序。</summary>
    [Fact]
    public async Task Reservations_ReuseReleasedBucketsAndPartialCapacity()
    {
        using var db = CreateSqliteClient();
        var service = new RowCountSplitTableService(3);
        var first = await service.ReserveTablesAsync("review_capacity", 3001, db.Ado);
        var second = await service.ReserveTablesAsync("review_capacity", 5, db.Ado);
        IReadOnlyList<IRowCountTableReservation> recycled = [];
        try
        {
            Assert.Equal("review_capacity_1001", first[^1].TableName);
            Assert.Equal(1, first[^1].Count);
            Assert.Equal(new[] { 2, 3 }, second.Select(lease => lease.Count));
            first[1].ReleasePending();
            first[1].ReleasePending();
            recycled = await service.ReserveTablesAsync("review_capacity", 4, db.Ado);
            Assert.Equal(new[] { "review_capacity_2", "review_capacity_1003" }, recycled.Select(lease => lease.TableName));
            Assert.Equal(new[] { 3, 1 }, recycled.Select(lease => lease.Count));
        }
        finally
        {
            foreach (var lease in first.Concat(second).Concat(recycled)) lease.ReleasePending();
        }
        Assert.Equal("review_capacity_1", await service.GetTableNameAsync("review_capacity", db.Ado));
    }

    /// <summary>SQLite 中大小写不同的逻辑名称指向同一物理表，尚未写入的额度也必须共享，不能分别发放首桶。</summary>
    [Fact]
    public async Task SqliteTableCase_SharesOutstandingCapacity()
    {
        using var db = CreateSqliteClient();
        var service = new RowCountSplitTableService(1);
        var lower = await service.ReserveTablesAsync("review_case", 1, db.Ado);
        var upper = await service.ReserveTablesAsync("REVIEW_CASE", 1, db.Ado);
        try { Assert.Equal("REVIEW_CASE_2", Assert.Single(upper).TableName); }
        finally { foreach (var lease in lower.Concat(upper)) lease.ReleasePending(); }
    }

    /// <summary>自定义策略通过数字后缀契约参与一次目录解析，跨月查询与修改不能依赖内置策略的具体类型。</summary>
    [Fact]
    public async Task CustomNumericStrategy_UsesHybridCatalogContract()
    {
        using var db = CreateSqliteClient();
        db.RowCountSplitTableService = new CustomReservationSplitTableService(2);
        var rows = Enumerable.Range(1, 4).Select(id => new SplitOptimizationHybrid
        {
            Id = id,
            Time = new DateTime(2024, id <= 2 ? 1 : 2, 1),
            Value = "initial"
        }).ToArray();
        await db.InsertableRange(rows).SplitTable().ExecuteAsync();
        Assert.Equal(4, await db.Queryable<SplitOptimizationHybrid>().Split().CountAsync());
        foreach (var row in rows) row.Value = "changed";
        Assert.Equal(4, await db.UpdatableRange(rows).SplitTable().ExecuteAsync());
        Assert.All(await db.Queryable<SplitOptimizationHybrid>().Split().ToListAsync(), row => Assert.Equal("changed", row.Value));
    }

    /// <summary>删除独立物理表不得撤销另一张逻辑表的在途额度，PostgreSQL 中仅大小写不同的名称也是独立对象。</summary>
    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Maintenance_PreservesOtherLogicalTableReservations(DatabaseType databaseType, string connectionString)
    {
        using var db = await CreateClient(databaseType, connectionString);
        var name = "review_case_" + Guid.NewGuid().ToString("N")[..12];
        var other = databaseType == DatabaseType.PostgreSql ? name.ToUpperInvariant() : name + "_other";
        var service = new RowCountSplitTableService(1);
        var held = await service.ReserveTablesAsync(name, 1, db.Ado);
        IReadOnlyList<IRowCountTableReservation> next = [];
        try
        {
            await db.CodeFirst!.InitTableAsync(other + "_1", EntityInfo.GetEntityInfo<SplitOptimizationRow>());
            await db.DbMaintenance!.DropTableAsync(other + "_1");
            next = await service.ReserveTablesAsync(name, 1, db.Ado);
            Assert.Equal(name + "_2", Assert.Single(next).TableName);
        }
        finally
        {
            foreach (var lease in held.Concat(next)) lease.ReleasePending();
            await db.DbMaintenance!.DropTableAsync(other + "_1");
            CleanupDbFile(connectionString);
        }
    }
}
