using Xunit;

using DatabaseType = TORM.DatabaseType;

namespace TGateway.Test.OrmTest;

/// <summary>
/// 覆盖表达式、去重、投影、分页和分表实体路由行为。
/// </summary>
public sealed class QueryableContractIntegrationTests : OrmTestBase
{
    /// <summary>超大页码或页容量只返回空页及真实总数，并保留调用方的筛选、排序和分页状态。</summary>
    [Theory]
    [InlineData(false, int.MaxValue, 2)]
    [InlineData(true, int.MaxValue, 2)]
    [InlineData(false, 214748365, 10)]
    [InlineData(true, 214748365, 10)]
    [InlineData(false, 2, int.MaxValue)]
    [InlineData(true, 2, int.MaxValue)]
    public async Task PageBounds_Sqlite_ExtremeRequestsReturnEmptyWithoutReadingRows(bool projected, int pageNumber, int pageSize)
    {
        using var db = CreateSqliteClient();
        await db.CodeFirst!.InitTableAsync<TestUser>();
        await db.InsertableRange(CreateTestUsers()).ExecuteAsync();
        var query = db.Queryable<TestUser>().Where(static row => row.IsActive).OrderByDescending(static row => row.Age).Skip(1).Take(1);
        var projection = projected ? query.Select(static row => new TestUser { Name = row.Name, Age = row.Age }) : null;
        var originalSql = query.ToSql().Sql;
        var statements = new List<string>();
        db.Aop.OnLogExecuting = (sql, _) => statements.Add(sql);

        var page = projection == null
            ? await query.ToPageListAsync(pageNumber, pageSize)
            : await projection.ToPageListAsync(pageNumber, pageSize);

        Assert.Equal(2, page.Total);
        Assert.Equal(pageNumber, page.Current);
        Assert.Equal(pageSize, page.Size);
        Assert.Equal(1, page.Pages);
        Assert.Empty(page.Records);
        Assert.True(page.HasPrevPages);
        Assert.False(page.HasNextPages);
        Assert.Single(statements);
        Assert.Equal(originalSql, query.ToSql().Sql);
        var remaining = projection == null ? await query.ToListAsync() : await projection.ToListAsync();
        Assert.Equal("Alice", Assert.Single(remaining).Name);
    }

    /// <summary>正常首末页、越界页、默认参数和空筛选共用一致的页数与前后页标记。</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PageBounds_Sqlite_NormalPagesAndEmptyFiltersRemainConsistent(bool projected)
    {
        using var db = CreateSqliteClient();
        await db.CodeFirst!.InitTableAsync<TestUser>();
        await db.InsertableRange(CreateTestUsers()).ExecuteAsync();
        var query = db.Queryable<TestUser>().OrderByDescending(static row => row.Age);
        var projection = projected ? query.Select(static row => new TestUser { Name = row.Name, Age = row.Age }) : null;

        var first = projection == null ? await query.ToPageListAsync(1, 2) : await projection.ToPageListAsync(1, 2);
        var last = projection == null ? await query.ToPageListAsync(2, 2) : await projection.ToPageListAsync(2, 2);
        var outside = projection == null ? await query.ToPageListAsync(3, 2) : await projection.ToPageListAsync(3, 2);
        var normalized = projection == null ? await query.ToPageListAsync(0, 0) : await projection.ToPageListAsync(0, 0);

        Assert.Equal(["Charlie", "Bob"], first.Records.Select(static row => row.Name));
        Assert.Equal(3, first.Total);
        Assert.Equal(2, first.Pages);
        Assert.False(first.HasPrevPages);
        Assert.True(first.HasNextPages);
        Assert.Equal("Alice", Assert.Single(last.Records).Name);
        Assert.Equal(3, last.Total);
        Assert.Equal(2, last.Pages);
        Assert.True(last.HasPrevPages);
        Assert.False(last.HasNextPages);
        Assert.Empty(outside.Records);
        Assert.Equal(3, outside.Total);
        Assert.False(outside.HasNextPages);
        Assert.Equal(1, normalized.Current);
        Assert.Equal(10, normalized.Size);
        Assert.Equal(3, normalized.Records.Count);
        Assert.False(normalized.HasNextPages);

        query.Where(static row => row.Age < 0);
        var statements = new List<string>();
        db.Aop.OnLogExecuting = (sql, _) => statements.Add(sql);
        var empty = projection == null ? await query.ToPageListAsync(1, 2) : await projection.ToPageListAsync(1, 2);
        Assert.Equal(0, empty.Total);
        Assert.Equal(0, empty.Pages);
        Assert.Empty(empty.Records);
        Assert.False(empty.HasPrevPages);
        Assert.False(empty.HasNextPages);
        Assert.Single(statements);
    }

    /// <summary>有序与逐表分页均保留跨月过滤结果，极大页码不能溢出后读回较早记录。</summary>
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task PageBounds_Sqlite_SplitTablesPreserveGlobalResults(bool projected, bool ordered)
    {
        using var db = CreateSqliteClient();
        await db.InsertableRange(new[]
        {
            new SplitOptimizationMonth { Id = 1, Time = new DateTime(2024, 1, 1), Value = "one", Amount = 1 },
            new SplitOptimizationMonth { Id = 2, Time = new DateTime(2024, 1, 2), Value = "two", Amount = 2 },
            new SplitOptimizationMonth { Id = 3, Time = new DateTime(2024, 2, 1), Value = "three", Amount = 3 },
            new SplitOptimizationMonth { Id = 4, Time = new DateTime(2024, 2, 2), Value = "four", Amount = 4 }
        }).SplitTable().ExecuteAsync();
        var query = db.Queryable<SplitOptimizationMonth>().Split().Where(static row => row.Amount >= 2);
        if (ordered) query.OrderBy(static row => row.Id);
        var projection = projected ? query.Select(static row => new SplitOptimizationMonth { Id = row.Id, Value = row.Value }) : null;
        var expected = projection == null ? await query.ToListAsync() : await projection.ToListAsync();
        var outside = projection == null ? await query.ToPageListAsync(int.MaxValue, 2) : await projection.ToPageListAsync(int.MaxValue, 2);
        var first = projection == null ? await query.ToPageListAsync(1, 2) : await projection.ToPageListAsync(1, 2);
        var last = projection == null ? await query.ToPageListAsync(2, 2) : await projection.ToPageListAsync(2, 2);

        Assert.Equal(3, outside.Total);
        Assert.Empty(outside.Records);
        Assert.False(outside.HasNextPages);
        Assert.Equal(2, first.Pages);
        Assert.True(first.HasNextPages);
        Assert.False(last.HasNextPages);
        Assert.Equal(expected.Select(static row => row.Id), first.Records.Concat(last.Records).Select(static row => row.Id));
        Assert.Equal([2, 3, 4], expected.Select(static row => row.Id).Order());
    }

    /// <summary>投影读取发生类型转换异常后仍恢复原分页，后续有效转换可以继续查询。</summary>
    [Fact]
    public async Task PageBounds_Sqlite_ProjectionFailureRestoresQueryState()
    {
        using var db = CreateSqliteClient();
        await db.CodeFirst!.InitTableAsync<TestUser>();
        await db.InsertableRange(CreateTestUsers()).ExecuteAsync();
        var projection = db.Queryable<TestUser>().OrderBy(static row => row.Age).Skip(1).Take(1)
            .Select(static row => row.Name).Cast(typeof(int));
        var originalSql = projection.ToSql().Sql;

        await Assert.ThrowsAsync<InvalidCastException>(() => projection.ToPageListAsync(1, 2));

        Assert.Equal(originalSql, projection.ToSql().Sql);
        var rows = await projection.Cast(typeof(string)).ToListAsync();
        Assert.Equal("Bob", Assert.Single(rows));
    }

    /// <summary>聚合结果保留现有标量合同，源表没有匹配记录时计数仍返回一行零。</summary>
    [Theory]
    [InlineData(false, 1)]
    [InlineData(false, int.MaxValue)]
    [InlineData(true, 1)]
    [InlineData(true, int.MaxValue)]
    public async Task PageBounds_Sqlite_AggregatesPreserveScalarResults(bool empty, int pageNumber)
    {
        using var db = CreateSqliteClient();
        await db.CodeFirst!.InitTableAsync<TestUser>();
        await db.InsertableRange(CreateTestUsers()).ExecuteAsync();
        var query = db.Queryable<TestUser>();
        if (empty) query.Where(static row => row.Age < 0);
        var projection = query.Select<int>(nameof(TestUser.Age)).Count();
        var expected = await projection.ToListAsync();
        var sql = projection.ToSql().Sql;

        var page = await projection.ToPageListAsync(pageNumber, 2);

        Assert.Equal(empty ? 0 : 3, Assert.Single(expected));
        Assert.Equal(expected, page.Records);
        Assert.Equal(empty ? 0 : 3, page.Total);
        Assert.Equal(pageNumber, page.Current);
        Assert.Equal(sql, projection.ToSql().Sql);
        Assert.Equal(expected, await projection.ToListAsync());
    }

    /// <summary>
    /// 验证Select接受属性名和数据库列名，并统一拒绝未知列及负分页参数。
    /// </summary>
    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void QueryContract_AllProviders_ValidatesColumnsAndPaging(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);

        var propertySql = db.Queryable<TestUser>().Select(nameof(TestUser.Name)).ToSql().Sql;
        var columnSql = db.Queryable<TestUser>().Select("user_name").ToSql().Sql;
        var caseVariantSql = db.Queryable<TestUser>().Select("USER_NAME").ToSql().Sql;

        Assert.Contains(db.DbProvider.QuoteName("user_name"), propertySql, StringComparison.Ordinal);
        Assert.Contains(db.DbProvider.QuoteName("user_name"), columnSql, StringComparison.Ordinal);
        Assert.Contains(db.DbProvider.QuoteName("user_name"), caseVariantSql, StringComparison.Ordinal);
        Assert.Throws<InvalidOperationException>(() => db.Queryable<TestUser>().Select("missing_column").ToSql());
        Assert.Throws<ArgumentOutOfRangeException>(() => db.Queryable<TestUser>().Skip(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => db.Queryable<TestUser>().Take(-1));
        Assert.Equal(dbType == DatabaseType.MySql ? " ESCAPE '\\\\'" : " ESCAPE '\\'", db.DbProvider.SqlBuilder.LikeEscapeClause);
    }

    /// <summary>
    /// 验证LIKE把百分号、下划线和反斜杠按字面量匹配，并执行明确的大小写策略。
    /// </summary>
    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task LikeContract_AllProviders_EscapesLiteralsAndMapsStringComparison(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();
            await db.InsertableRange(new[]
            {
                new TestUser { Name = "Ab%_\\Cd", CreateTime = DateTime.UtcNow },
                new TestUser { Name = "AbXXCd", CreateTime = DateTime.UtcNow },
                new TestUser { Name = "Other", CreateTime = DateTime.UtcNow },
            }).ExecuteAsync();

            var contains = await db.Queryable<TestUser>().Where(x => x.Name!.Contains("%_\\", StringComparison.OrdinalIgnoreCase)).ToListAsync();
            var startsWith = await db.Queryable<TestUser>().Where(x => x.Name!.StartsWith("ab%_\\", StringComparison.OrdinalIgnoreCase)).ToListAsync();
            var endsWith = await db.Queryable<TestUser>().Where(x => x.Name!.EndsWith("\\cd", StringComparison.OrdinalIgnoreCase)).ToListAsync();
            var negated = await db.Queryable<TestUser>().Where(x => !x.Name!.Contains("%_\\", StringComparison.OrdinalIgnoreCase)).ToListAsync();
            var selectedByColumn = await db.Queryable<TestUser>().Select("USER_NAME").ToListAsync();

            Assert.Single(contains);
            Assert.Single(startsWith);
            Assert.Single(endsWith);
            Assert.Equal("Ab%_\\Cd", contains[0].Name);
            Assert.Equal(2, negated.Count);
            Assert.Equal(3, selectedByColumn.Count);
            Assert.All(selectedByColumn, row => Assert.NotNull(row.Name));

            foreach (var comparison in Enum.GetValues<StringComparison>())
            {
                var sql = db.Queryable<TestUser>().Where(x => x.Name!.Contains("ab", comparison)).ToSql().Sql;
                var ignoreCase = comparison is StringComparison.CurrentCultureIgnoreCase or StringComparison.InvariantCultureIgnoreCase or StringComparison.OrdinalIgnoreCase;
                if (dbType == DatabaseType.PostgreSql && ignoreCase)
                    Assert.Contains("ILIKE", sql, StringComparison.OrdinalIgnoreCase);
                else
                    Assert.DoesNotContain("LOWER(", sql, StringComparison.OrdinalIgnoreCase);
                Assert.Contains("ESCAPE", sql, StringComparison.OrdinalIgnoreCase);
            }

            var invalidComparison = (StringComparison)999;
            Assert.Throws<NotSupportedException>(() => db.Queryable<TestUser>().Where(x => x.Name!.Contains("ab", invalidComparison)).ToSql());
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "test_user");
        }
    }

    /// <summary>
    /// 验证单列、多列、实体和带Where条件的Distinct计数都使用去重状态。
    /// </summary>
    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task DistinctCount_AllProviders_CoversSingleMultiEntityAndWhere(DatabaseType dbType, string connectionString)
    {
        const string tableName = "contract_distinct";
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.As(tableName).InitTableAsync<DistinctRowEntity>();
            await db.InsertableRange(new[]
            {
                new DistinctRowEntity { Name = "same", Age = 1 },
                new DistinctRowEntity { Name = "same", Age = 1 },
                new DistinctRowEntity { Name = "other", Age = 2 },
                new DistinctRowEntity { Name = null, Age = 3 },
                new DistinctRowEntity { Name = null, Age = 3 },
            }).As(tableName).ExecuteAsync();

            Assert.Equal(3, await db.Queryable<DistinctRowEntity>().As(tableName).Select(nameof(DistinctRowEntity.Name)).Distinct().CountAsync());
            Assert.Equal(3, await db.Queryable<DistinctRowEntity>().As(tableName).Select(nameof(DistinctRowEntity.Name), nameof(DistinctRowEntity.Age)).Distinct().CountAsync());
            Assert.Equal(3, await db.Queryable<DistinctRowEntity>().As(tableName).Distinct().CountAsync());
            Assert.Equal(1, await db.Queryable<DistinctRowEntity>().As(tableName).Where(x => x.Age == 1).Distinct().CountAsync());
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, tableName);
        }
    }

    /// <summary>
    /// 验证跨时间分表的全局Distinct、投影别名、排序分页、HashSet和异步流结果一致。
    /// </summary>
    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task SplitQuery_AllProviders_UsesGlobalMergeSemantics(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            db.SplitTableService = new DefaultSplitTableService(SplitTableType.Month);
            await db.InsertableRange(new[]
            {
                new SplitLogEntity { Id = 1, Message = "same", CreateTime = new DateTime(2024, 1, 1) },
                new SplitLogEntity { Id = 2, Message = "jan", CreateTime = new DateTime(2024, 1, 2) },
                new SplitLogEntity { Id = 1, Message = "same", CreateTime = new DateTime(2024, 2, 1) },
                new SplitLogEntity { Id = 3, Message = "feb", CreateTime = new DateTime(2024, 2, 2) },
                new SplitLogEntity { Id = 4, Message = "feb-2", CreateTime = new DateTime(2024, 2, 3) },
                new SplitLogEntity { Id = 5, Message = null, CreateTime = new DateTime(2024, 1, 3) },
                new SplitLogEntity { Id = 5, Message = null, CreateTime = new DateTime(2024, 2, 4) },
            }).SplitTable().ExecuteAsync();
            var start = new DateTime(2024, 1, 1);
            var end = new DateTime(2024, 2, 29);

            var distinct = await db.Queryable<SplitLogEntity>().Split(start, end).Select(nameof(SplitLogEntity.Message)).Distinct().OrderBy(x => x.Message!).ToListAsync();
            var distinctCount = await db.Queryable<SplitLogEntity>().Split(start, end).Select(nameof(SplitLogEntity.Message)).Distinct().CountAsync();
            var distinctMultiColumnCount = await db.Queryable<SplitLogEntity>().Split(start, end)
                .Select(nameof(SplitLogEntity.Id), nameof(SplitLogEntity.Message))
                .Distinct()
                .CountAsync();
            var filteredDistinctCount = await db.Queryable<SplitLogEntity>().Split(start, end)
                .Where(x => x.Message == "same")
                .Select(nameof(SplitLogEntity.Message))
                .Distinct()
                .CountAsync();
            var distinctPage = await db.Queryable<SplitLogEntity>().Split(start, end)
                .Select(nameof(SplitLogEntity.Message))
                .Distinct()
                .OrderBy(x => x.Message!)
                .Skip(1)
                .Take(2)
                .ToListAsync();
            var distinctSet = await db.Queryable<SplitLogEntity>().Split(start, end)
                .Select(nameof(SplitLogEntity.Message))
                .Distinct()
                .ToHashSetAsync();
            var projection = await db.Queryable<SplitLogEntity>().Split(start, end)
                .Select<MessageProjection>(x => new MessageProjection { Label = x.Message })
                .Distinct()
                .ToListAsync();
            var scalarProjection = await db.Queryable<SplitLogEntity>().Split(start, end)
                .Select<string>(nameof(SplitLogEntity.Message))
                .Distinct()
                .ToListAsync();
            var projectionPage = await db.Queryable<SplitLogEntity>().Split(start, end)
                .Select<MessageProjection>(x => new MessageProjection { Label = x.Message })
                .Distinct()
                .ToPageListAsync(1, 2);
            var projectedStream = new List<MessageProjection>();
            await foreach (var item in db.Queryable<SplitLogEntity>().Split(start, end)
                .Select<MessageProjection>(x => new MessageProjection { Label = x.Message })
                .Distinct()
                .Take(2)
                .ToAsyncEnumerable())
                projectedStream.Add(item);
            var list = await BuildPagedSplitQuery(db, start, end).ToListAsync();
            var set = await BuildPagedSplitQuery(db, start, end).ToHashSetAsync();
            var stream = new List<SplitLogEntity>();
            await foreach (var item in BuildPagedSplitQuery(db, start, end).ToAsyncEnumerable())
                stream.Add(item);

            Assert.Equal(5, distinct.Count);
            Assert.Equal(5, distinctCount);
            Assert.Equal(5, distinctMultiColumnCount);
            Assert.Equal(1, filteredDistinctCount);
            Assert.Equal(2, distinctPage.Count);
            Assert.Equal(2, distinctPage.Select(x => x.Message).Distinct().Count());
            Assert.Equal(5, distinctSet.Count);
            Assert.Equal(5, projection.Count);
            Assert.Equal(5, scalarProjection.Count);
            Assert.Equal(5, projectionPage.Total);
            Assert.Equal(2, projectionPage.Records.Count);
            Assert.Equal(2, projectedStream.Count);
            Assert.Equal([2, 3, 4], list.Select(x => x.Id));
            Assert.Equal(list.Select(x => x.Id).OrderBy(x => x), set.Select(x => x.Id).OrderBy(x => x));
            Assert.Equal(list.Select(x => x.Id), stream.Select(x => x.Id));

            var noOrderList = await db.Queryable<SplitLogEntity>().Split(start, end).Skip(3).Take(2).ToListAsync();
            var noOrderSet = await db.Queryable<SplitLogEntity>().Split(start, end).Skip(3).Take(2).ToHashSetAsync();
            var noOrderStream = new List<SplitLogEntity>();
            await foreach (var item in db.Queryable<SplitLogEntity>().Split(start, end).Skip(3).Take(2).ToAsyncEnumerable())
                noOrderStream.Add(item);
            Assert.Equal(noOrderList.Select(x => (x.Id, x.Message)), noOrderStream.Select(x => (x.Id, x.Message)));
            Assert.Equal(noOrderList.Select(x => (x.Id, x.Message)).OrderBy(x => x), noOrderSet.Select(x => (x.Id, x.Message)).OrderBy(x => x));

            Assert.Empty(await db.Queryable<SplitLogEntity>().Split(start, end).Skip(100).Take(2).ToListAsync());
            Assert.Empty(await db.Queryable<SplitLogEntity>().Split(start, end).Skip(100).Take(2).ToHashSetAsync());
            var emptyStream = new List<SplitLogEntity>();
            await foreach (var item in db.Queryable<SplitLogEntity>().Split(start, end).Skip(100).Take(2).ToAsyncEnumerable())
                emptyStream.Add(item);
            Assert.Empty(emptyStream);

            var largeTakeList = await db.Queryable<SplitLogEntity>().Split(start, end).Take(100).ToListAsync();
            var largeTakeSet = await db.Queryable<SplitLogEntity>().Split(start, end).Take(100).ToHashSetAsync();
            var largeTakeStream = new List<SplitLogEntity>();
            await foreach (var item in db.Queryable<SplitLogEntity>().Split(start, end).Take(100).ToAsyncEnumerable())
                largeTakeStream.Add(item);
            Assert.Equal(7, largeTakeList.Count);
            Assert.Equal(7, largeTakeSet.Count);
            Assert.Equal(7, largeTakeStream.Count);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "split_log_202401", "split_log_202402");
        }
    }

    /// <summary>
    /// 验证批量SetColumns的多个表达式参数和自定义Where参数在每行SQL中同步绑定。
    /// </summary>
    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task UpdatableExpression_AllProviders_BindsEveryBatchRow(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();
            var users = new[]
            {
                new TestUser { Name = "one", Age = 1, Score = 10, CreateTime = DateTime.UtcNow },
                new TestUser { Name = "two", Age = 2, Score = 20, CreateTime = DateTime.UtcNow },
                new TestUser { Name = "three", Age = 3, Score = 30, CreateTime = DateTime.UtcNow },
            };
            await db.InsertableRange(users).ExecuteAsync();
            var persisted = await db.Queryable<TestUser>().OrderBy(x => x.Id).ToListAsync();
            const int ageDelta = 2;
            const double scoreFactor = 1.5;

            var affected = await db.UpdatableRange(persisted)
                .SetColumns(x => new TestUser { Age = x.Age + ageDelta, Score = x.Score * scoreFactor })
                .BatchSize(2)
                .ExecuteAsync();

            Assert.Equal(3, affected);
            var updated = await db.Queryable<TestUser>().OrderBy(x => x.Id).ToListAsync();
            Assert.Equal([3, 4, 5], updated.Select(x => x.Age));
            Assert.Equal([15d, 30d, 45d], updated.Select(x => x.Score));

            const double threshold = 20;
            var customWhere = db.UpdatableRange(updated)
                .SetColumns(x => new TestUser { Score = x.Score + scoreFactor })
                .Where(x => x.Score > threshold)
                .BatchSize(2)
                .ToSqlList();
            Assert.All(customWhere, batch => Assert.All(batch.Parameters.Keys, parameter => Assert.Contains(parameter, batch.Sql, StringComparison.Ordinal)));
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "test_user");
        }
    }

    /// <summary>
    /// 验证短参数名和长参数名同时存在时不会发生ep_1误改ep_10的前缀碰撞。
    /// </summary>
    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void UpdatableExpression_ParameterTokenRewrite_AvoidsPrefixCollisions(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var p0 = 0;
        var p1 = 1;
        var p2 = 2;
        var p3 = 3;
        var p4 = 4;
        var p5 = 5;
        var p6 = 6;
        var p7 = 7;
        var p8 = 8;
        var p9 = 9;
        var p10 = 10;
        var rows = new[] { new TestUser { Id = 1 }, new TestUser { Id = 2 } };

        var batches = db.UpdatableRange(rows)
            .SetColumns(x => new TestUser { Age = x.Age + p0 + p1 + p2 + p3 + p4 + p5 + p6 + p7 + p8 + p9 + p10 })
            .BatchSize(2)
            .ToSqlList();

        var batch = Assert.Single(batches);
        Assert.Equal(batch.Parameters.Count, batch.Parameters.Keys.Distinct(StringComparer.Ordinal).Count());
        Assert.All(batch.Parameters.Keys, parameter => Assert.Contains(parameter, batch.Sql, StringComparison.Ordinal));
        Assert.Contains(batch.Parameters.Keys, parameter => parameter.EndsWith("ep_1_0", StringComparison.Ordinal));
        Assert.Contains(batch.Parameters.Keys, parameter => parameter.EndsWith("ep_10_0", StringComparison.Ordinal));
        Assert.Contains(batch.Parameters.Keys, parameter => parameter.EndsWith("ep_1_1", StringComparison.Ordinal));
        Assert.Contains(batch.Parameters.Keys, parameter => parameter.EndsWith("ep_10_1", StringComparison.Ordinal));
    }

    /// <summary>
    /// 验证普通SetColumns值配合表达式Where时，批量条件参数名和SQL同步改写。
    /// </summary>
    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void UpdatableExpression_CustomWhereWithoutSqlSet_RewritesEachBatchRow(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var threshold = 10;
        var rows = new[] { new TestUser { Id = 1 }, new TestUser { Id = 2 } };

        var batch = Assert.Single(db.UpdatableRange(rows)
            .SetColumns(x => new TestUser { Age = 20 })
            .Where(x => x.Score > threshold)
            .BatchSize(2)
            .ToSqlList());

        Assert.All(batch.Parameters.Keys, parameter => Assert.Contains(parameter, batch.Sql, StringComparison.Ordinal));
        Assert.Equal(2, batch.Parameters.Keys.Count(parameter => parameter.Contains("ep_", StringComparison.Ordinal)));
    }

    /// <summary>
    /// 验证一次性枚举器通过Split跨表更新和删除时只枚举一次，并按SplitColumn命中目标表。
    /// </summary>
    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task SplitEntityRouting_AllProviders_ConsumesIteratorOnceAndAvoidsBroadcast(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            db.SplitTableService = new DefaultSplitTableService(SplitTableType.Month);
            var january = new SplitLogEntity { Id = 1, Message = "January", CreateTime = new DateTime(2024, 1, 15) };
            var february = new SplitLogEntity { Id = 1, Message = "February", CreateTime = new DateTime(2024, 2, 15) };
            await db.InsertableRange([january, february]).SplitTable().ExecuteAsync();

            january.Message = "January updated";
            var updateEnumerations = 0;
            var updated = await db.UpdatableRange(EnumerateOnce(january, () => updateEnumerations++))
                .Split(new DateTime(2024, 1, 1), new DateTime(2024, 2, 29))
                .ExecuteAsync();
            Assert.Equal(1, updated);
            Assert.Equal(1, updateEnumerations);

            var januaryRow = await db.Queryable<SplitLogEntity>().Split(new DateTime(2024, 1, 1), new DateTime(2024, 1, 31)).FirstAsync();
            var februaryRow = await db.Queryable<SplitLogEntity>().Split(new DateTime(2024, 2, 1), new DateTime(2024, 2, 29)).FirstAsync();
            Assert.Equal("January updated", januaryRow!.Message);
            Assert.Equal("February", februaryRow!.Message);

            var broadcastUpdated = await db.Updatable<SplitLogEntity>()
                .SetColumns(x => new SplitLogEntity { Message = "broadcast" })
                .Where(x => x.Id == 1)
                .Split(new DateTime(2024, 1, 1), new DateTime(2024, 2, 29))
                .ExecuteAsync();
            Assert.Equal(2, broadcastUpdated);

            var deleteEnumerations = 0;
            var deleted = await db.DeletableRange(EnumerateOnce(january, () => deleteEnumerations++))
                .Split(new DateTime(2024, 1, 1), new DateTime(2024, 2, 29))
                .ExecuteAsync();
            Assert.Equal(1, deleted);
            Assert.Equal(1, deleteEnumerations);
            Assert.Null(await db.Queryable<SplitLogEntity>().Split(new DateTime(2024, 1, 1), new DateTime(2024, 1, 31)).FirstAsync());
            var remaining = await db.Queryable<SplitLogEntity>().Split(new DateTime(2024, 2, 1), new DateTime(2024, 2, 29)).FirstAsync();
            Assert.Equal("broadcast", remaining!.Message);

            var broadcastDeleted = await db.Deletable<SplitLogEntity>()
                .Where(x => x.Id == 1)
                .Split(new DateTime(2024, 1, 1), new DateTime(2024, 2, 29))
                .ExecuteAsync();
            Assert.Equal(1, broadcastDeleted);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "split_log_202401", "split_log_202402");
        }
    }

    /// <summary>
    /// 验证纯记录数分表的实体根据主键存在性路由，不会广播到所有物理表。
    /// </summary>
    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task RowCountRouting_AllProviders_TargetsExistingPhysicalTable(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.InsertableRange(new[]
            {
                new RowCountRoutingEntity { Id = 1, Value = "one" },
                new RowCountRoutingEntity { Id = 2, Value = "two" },
            }).SplitTable().ExecuteAsync();

            var update = new RowCountRoutingEntity { Id = 2, Value = "two-updated" };
            Assert.Equal(1, await db.UpdatableRange([update]).SplitTable().ExecuteAsync());
            Assert.Equal(1, await db.DeletableRange([new RowCountRoutingEntity { Id = 1 }]).SplitTable().ExecuteAsync());

            var rows = await db.Queryable<RowCountRoutingEntity>().Split().ToListAsync();
            var remaining = Assert.Single(rows);
            Assert.Equal(2, remaining.Id);
            Assert.Equal("two-updated", remaining.Value);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "contract_row_count_1", "contract_row_count_2");
        }
    }

    /// <summary>
    /// 验证记录数分表允许重复主键时，实体更新和删除只命中第一张匹配物理表。
    /// </summary>
    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task RowCountRouting_DuplicatePrimaryKey_DoesNotBroadcast(DatabaseType dbType, string connectionString)
    {
        const string firstTable = "contract_row_count_1";
        const string secondTable = "contract_row_count_2";
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.As(firstTable).InitTableAsync<RowCountRoutingEntity>();
            await db.CodeFirst.As(secondTable).InitTableAsync<RowCountRoutingEntity>();
            await db.Insertable(new RowCountRoutingEntity { Id = 1, Value = "first" }).As(firstTable).ExecuteAsync();
            await db.Insertable(new RowCountRoutingEntity { Id = 1, Value = "second" }).As(secondTable).ExecuteAsync();

            var affected = await db.UpdatableRange([new RowCountRoutingEntity { Id = 1, Value = "target" }]).SplitTable().ExecuteAsync();
            var first = await db.Queryable<RowCountRoutingEntity>().As(firstTable).FirstAsync();
            var second = await db.Queryable<RowCountRoutingEntity>().As(secondTable).FirstAsync();

            Assert.Equal(1, affected);
            Assert.Equal(1, new[] { first!.Value, second!.Value }.Count(value => value == "target"));

            var deleted = await db.DeletableRange([new RowCountRoutingEntity { Id = 1 }]).SplitTable().ExecuteAsync();
            var remainingCount = await db.Queryable<RowCountRoutingEntity>().As(firstTable).CountAsync() + await db.Queryable<RowCountRoutingEntity>().As(secondTable).CountAsync();
            Assert.Equal(1, deleted);
            Assert.Equal(1, remainingCount);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, firstTable, secondTable);
        }
    }

    /// <summary>
    /// 验证时间加记录数混合分表先按时间分组，再按主键存在性命中唯一物理表。
    /// </summary>
    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task HybridRouting_AllProviders_TargetsTimeAndRowCountTable(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var january = new HybridRoutingEntity { Id = 1, Value = "January", CreateTime = new DateTime(2024, 1, 15) };
            var february = new HybridRoutingEntity { Id = 1, Value = "February", CreateTime = new DateTime(2024, 2, 15) };
            await db.InsertableRange([january, february]).SplitTable().ExecuteAsync();

            january.Value = "January updated";
            Assert.Equal(1, await db.UpdatableRange([january]).SplitTable().ExecuteAsync());
            Assert.Equal(1, await db.DeletableRange([february]).SplitTable().ExecuteAsync());

            var rows = await db.Queryable<HybridRoutingEntity>().Split(new DateTime(2024, 1, 1), new DateTime(2024, 2, 29)).ToListAsync();
            var remaining = Assert.Single(rows);
            Assert.Equal("January updated", remaining.Value);
            Assert.Equal(new DateTime(2024, 1, 15), remaining.CreateTime);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "contract_hybrid_202401_1", "contract_hybrid_202402_1");
        }
    }

    /// <summary>
    /// 验证记录数分表实体缺少主键时拒绝执行无法安全定位的更新。
    /// </summary>
    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task RowCountRouting_EntityWithoutPrimaryKey_ShouldThrow(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entity = new NoKeyRowCountEntity { Value = "value" };
            await db.Insertable(entity).SplitTable().ExecuteAsync();

            var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => db.UpdatableRange([entity]).SplitTable().ExecuteAsync());

            Assert.Contains("no primary key", exception.Message, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "contract_no_key_row_count_1");
        }
    }

    /// <summary>
    /// 构造统一的跨分表排序分页查询，供列表、集合和异步流对比。
    /// </summary>
    private static OrmQueryableProvider<SplitLogEntity> BuildPagedSplitQuery(OrmClient db, DateTime start, DateTime end)
    {
        return db.Queryable<SplitLogEntity>().Split(start, end).OrderBy(x => x.Id).OrderBy(x => x.CreateTime).Skip(2).Take(3);
    }

    /// <summary>
    /// 生成只能可靠枚举一次的实体序列，并记录实际枚举次数。
    /// </summary>
    private static IEnumerable<T> EnumerateOnce<T>(T item, Action onEnumerated)
    {
        onEnumerated();
        yield return item;
    }
}

/// <summary>
/// 没有主键的重复行实体，用于验证实体级Distinct计数。
/// </summary>
[OrmTable(TableName = "contract_distinct")]
public sealed class DistinctRowEntity
{
    /// <summary>重复文本。</summary>
    [OrmColumn(IsNullable = NullableState.Nullable)]
    public string? Name { get; set; }

    /// <summary>重复数值。</summary>
    public int Age { get; set; }
}

/// <summary>
/// 验证单列复杂投影不会误按标量读取。
/// </summary>
public sealed class MessageProjection
{
    /// <summary>投影别名。</summary>
    public string? Label { get; set; }
}

/// <summary>
/// 每张物理表只容纳一行的记录数分表实体。
/// </summary>
[OrmTable(TableName = "contract_row_count", MaxRowCount = 1)]
public sealed class RowCountRoutingEntity
{
    /// <summary>跨物理表唯一定位使用的主键。</summary>
    [OrmColumn(IsPrimaryKey = true)]
    public int Id { get; set; }

    /// <summary>更新结果。</summary>
    public string? Value { get; set; }
}

/// <summary>
/// 每个月每张物理表只容纳一行的混合分表实体。
/// </summary>
[OrmTable(TableName = "contract_hybrid", SplitType = SplitTableType.Month, SplitColumn = nameof(CreateTime), MaxRowCount = 1)]
public sealed class HybridRoutingEntity
{
    /// <summary>允许不同月份复用的主键。</summary>
    [OrmColumn(IsPrimaryKey = true)]
    public int Id { get; set; }

    /// <summary>路由后的更新值。</summary>
    public string? Value { get; set; }

    /// <summary>时间分表依据。</summary>
    public DateTime CreateTime { get; set; }
}

/// <summary>
/// 缺少主键的记录数分表实体，用于验证安全拒绝路径。
/// </summary>
[OrmTable(TableName = "contract_no_key_row_count", MaxRowCount = 1)]
public sealed class NoKeyRowCountEntity
{
    /// <summary>无法用于物理表定位的普通字段。</summary>
    public string? Value { get; set; }
}
