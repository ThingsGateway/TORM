using Xunit;

using DatabaseType = TORM.DatabaseType;

namespace ThingsGatewayRuntime.Test.OrmTest;

/// <summary>
/// 覆盖本轮并发、分表、表达式参数和列语义修复的回归测试。
/// </summary>
public sealed class RequestedFixTests : OrmTestBase
{
    /// <summary>
    /// 验证普通查询Distinct().CountAsync()按去重后的行数统计。
    /// </summary>
    [Fact]
    public async Task Queryable_DistinctCount_UsesDistinctState()
    {
        await using var db = CreateSqliteClient();
        await db.CodeFirst!.InitTableAsync<TestUser>();
        await db.InsertableRange(new[]
        {
            new TestUser { Id = 1, Name = "same", Age = 1, CreateTime = DateTime.UtcNow },
            new TestUser { Id = 2, Name = "same", Age = 2, CreateTime = DateTime.UtcNow },
            new TestUser { Id = 3, Name = "other", Age = 3, CreateTime = DateTime.UtcNow },
        }).ExecuteAsync();

        var count = await db.Queryable<TestUser>().Select("user_name").Distinct().CountAsync();

        Assert.Equal(2, count);
    }

    /// <summary>
    /// 验证Select同时接受实体属性名和数据库列名，并拒绝未知列。
    /// </summary>
    [Fact]
    public void Queryable_Select_ResolvesPropertyAndColumnNames()
    {
        using var db = CreateNoConnectionStringClient(DatabaseType.Sqlite);
        var byProperty = db.Queryable<TestUser>().Select("Name").ToSql().Sql;
        var byColumn = db.Queryable<TestUser>().Select("user_name").ToSql().Sql;

        Assert.Contains(db.DbProvider.QuoteName("user_name"), byProperty);
        Assert.Contains(db.DbProvider.QuoteName("user_name"), byColumn);
        Assert.Throws<InvalidOperationException>(() => db.Queryable<TestUser>().Select("missing_column").ToSql());
    }

    /// <summary>
    /// 验证回退Savable的存在性查询在写入事务内执行。
    /// </summary>
    [Fact]
    public async Task SavableFallback_ExistenceQueryRunsInsideTransaction()
    {
        await using var db = CreateSqliteClient();
        await db.CodeFirst!.InitTableAsync<FallbackSavableEntity>();
        var observedTransactions = new List<bool>();
        db.Aop.OnLogExecuting = (_, _) => observedTransactions.Add(db.Ado.Transaction != null);

        await db.Savable(new FallbackSavableEntity { Id = 1, Code = "A", Name = "first" })
            .WhereColumns(nameof(FallbackSavableEntity.Code))
            .ExecuteAsync();

        Assert.NotEmpty(observedTransactions);
        Assert.All(observedTransactions, Assert.True);
    }

    /// <summary>
    /// 验证批量SetColumns表达式的捕获参数按行绑定且不会跨行复用。
    /// </summary>
    [Fact]
    public async Task Updatable_SetColumnsExpression_BindsCapturedParameterPerRow()
    {
        await using var db = CreateSqliteClient();
        await db.CodeFirst!.InitTableAsync<TestUser>();
        var users = new List<TestUser>
        {
            new() { Id = 1, Name = "one", Age = 1, Score = 10, CreateTime = DateTime.UtcNow },
            new() { Id = 2, Name = "two", Age = 2, Score = 20, CreateTime = DateTime.UtcNow },
            new() { Id = 3, Name = "three", Age = 3, Score = 30, CreateTime = DateTime.UtcNow },
        };
        await db.InsertableRange(users).ExecuteAsync();

        const double delta = 7.5;
        var affected = await db.UpdatableRange(users)
            .SetColumns(x => new TestUser { Score = x.Score + delta })
            .BatchSize(2)
            .ExecuteAsync();

        Assert.Equal(3, affected);
        var scores = (await db.Queryable<TestUser>().OrderBy(x => x.Id).ToListAsync()).Select(x => x.Score).ToList();
        Assert.Equal([17.5, 27.5, 37.5], scores);
    }

    /// <summary>
    /// 验证批量SetColumns同时带表达式Where参数时，条件参数也按行绑定。
    /// </summary>
    [Fact]
    public async Task Updatable_SetColumnsExpression_RewritesCustomWhereParametersPerRow()
    {
        await using var db = CreateSqliteClient();
        await db.CodeFirst!.InitTableAsync<TestUser>();
        var users = new List<TestUser>
        {
            new() { Id = 1, Name = "one", Score = 10, CreateTime = DateTime.UtcNow },
            new() { Id = 2, Name = "two", Score = 20, CreateTime = DateTime.UtcNow },
            new() { Id = 3, Name = "three", Score = 30, CreateTime = DateTime.UtcNow },
        };
        await db.InsertableRange(users).ExecuteAsync();

        const double delta = 5;
        const double threshold = 15;
        var affected = await db.UpdatableRange(users)
            .SetColumns(x => new TestUser { Score = x.Score + delta })
            .Where(x => x.Score > threshold)
            .BatchSize(2)
            .ExecuteAsync();

        Assert.Equal(6, affected);
        var scores = (await db.Queryable<TestUser>().OrderBy(x => x.Id).ToListAsync()).Select(x => x.Score).ToList();
        Assert.Equal([10, 35, 45], scores);
    }

    /// <summary>
    /// 验证带相同主键的时间分表实体更新和删除只命中实体所属物理表。
    /// </summary>
    [Fact]
    public async Task SplitTable_EntityUpdateAndDelete_RouteBySplitColumn()
    {
        await using var db = CreateSqliteClient();
        db.SplitTableService = new DefaultSplitTableService(SplitTableType.Month);
        var entities = new List<SplitLogEntity>
        {
            new() { Id = 1, Message = "January", CreateTime = new DateTime(2024, 1, 15) },
            new() { Id = 1, Message = "February", CreateTime = new DateTime(2024, 2, 15) },
        };
        await db.InsertableRange(entities).SplitTable().ExecuteAsync();

        entities[0].Message = "January updated";
        Assert.Equal(1, await db.UpdatableRange([entities[0]]).SplitTable().ExecuteAsync());

        var january = await db.Queryable<SplitLogEntity>().Split(new DateTime(2024, 1, 1), new DateTime(2024, 1, 31)).FirstAsync();
        var february = await db.Queryable<SplitLogEntity>().Split(new DateTime(2024, 2, 1), new DateTime(2024, 2, 29)).FirstAsync();
        Assert.Equal("January updated", january!.Message);
        Assert.Equal("February", february!.Message);

        Assert.Equal(1, await db.DeletableRange([entities[0]]).SplitTable().ExecuteAsync());
        Assert.Null(await db.Queryable<SplitLogEntity>().Split(new DateTime(2024, 1, 1), new DateTime(2024, 1, 31)).FirstAsync());
        Assert.NotNull(await db.Queryable<SplitLogEntity>().Split(new DateTime(2024, 2, 1), new DateTime(2024, 2, 29)).FirstAsync());
    }

    /// <summary>
    /// 验证实体分表路由按物理表批量查询主键，而不是按实体逐次执行存在性查询。
    /// </summary>
    [Fact]
    public async Task SplitTable_RowCountRouting_BatchesExistenceQueriesPerTable()
    {
        await using var db = CreateSqliteClient();
        db.RowCountSplitTableService = new RowCountSplitTableService(2);
        var entities = Enumerable.Range(1, 6)
            .Select(id => new RowCountLogEntity { Id = id, Message = $"row-{id}", CreateTime = DateTime.UtcNow })
            .ToList();
        await db.InsertableRange(entities).SplitTable().ExecuteAsync();

        var routeQueries = 0;
        db.Aop.OnLogExecuting = (sql, _) =>
        {
            if (sql.Contains("SELECT", StringComparison.OrdinalIgnoreCase) && sql.Contains("\"Id\"", StringComparison.OrdinalIgnoreCase))
                routeQueries++;
        };
        await db.UpdatableRange(entities).SplitTable().ExecuteAsync();

        Assert.InRange(routeQueries, 1, 3);
    }

    /// <summary>
    /// 验证跨分表Distinct在列表、投影和Count中执行全局去重。
    /// </summary>
    [Fact]
    public async Task SplitTable_Distinct_IsGlobalForListProjectionAndCount()
    {
        await using var db = CreateSqliteClient();
        db.SplitTableService = new DefaultSplitTableService(SplitTableType.Month);
        await db.InsertableRange(new[]
        {
            new SplitLogEntity { Id = 1, Message = "same", CreateTime = new DateTime(2024, 1, 1) },
            new SplitLogEntity { Id = 1, Message = "same", CreateTime = new DateTime(2024, 2, 1) },
            new SplitLogEntity { Id = 2, Message = "other", CreateTime = new DateTime(2024, 2, 2) },
        }).SplitTable().ExecuteAsync();

        var rangeStart = new DateTime(2024, 1, 1);
        var rangeEnd = new DateTime(2024, 2, 28);
        var list = await db.Queryable<SplitLogEntity>().Split(rangeStart, rangeEnd).Select("Message").Distinct().ToListAsync();
        var count = await db.Queryable<SplitLogEntity>().Split(rangeStart, rangeEnd).Select("Message").Distinct().CountAsync();
        var projection = await db.Queryable<SplitLogEntity>().Split(rangeStart, rangeEnd)
            .Select<SplitMessageProjection>(x => new SplitMessageProjection { Message = x.Message })
            .Distinct()
            .ToListAsync();

        Assert.Equal(2, list.Count);
        Assert.Equal(2, count);
        Assert.Equal(2, projection.Count);
    }

    /// <summary>
    /// 验证HashSet和异步流复用跨表全局分页结果。
    /// </summary>
    [Fact]
    public async Task SplitTable_Paging_IsConsistentAcrossListHashSetAndAsyncEnumerable()
    {
        await using var db = CreateSqliteClient();
        db.SplitTableService = new DefaultSplitTableService(SplitTableType.Month);
        await db.InsertableRange(Enumerable.Range(1, 6).Select(index => new SplitLogEntity
        {
            Id = index,
            Message = index.ToString(),
            CreateTime = new DateTime(2024, index <= 3 ? 1 : 2, index <= 3 ? index : index - 3),
        })).SplitTable().ExecuteAsync();

        var list = await db.Queryable<SplitLogEntity>()
            .Split(new DateTime(2024, 1, 1), new DateTime(2024, 2, 28))
            .OrderBy(x => x.Id)
            .Skip(2)
            .Take(3)
            .ToListAsync();
        var set = await db.Queryable<SplitLogEntity>()
            .Split(new DateTime(2024, 1, 1), new DateTime(2024, 2, 28))
            .OrderBy(x => x.Id)
            .Skip(2)
            .Take(3)
            .ToHashSetAsync();
        var stream = new List<SplitLogEntity>();
        await foreach (var item in db.Queryable<SplitLogEntity>()
            .Split(new DateTime(2024, 1, 1), new DateTime(2024, 2, 28))
            .OrderBy(x => x.Id)
            .Skip(2)
            .Take(3)
            .ToAsyncEnumerable())
            stream.Add(item);

        Assert.Equal([3, 4, 5], list.Select(x => x.Id));
        Assert.Equal(list.Select(x => x.Id).OrderBy(x => x), set.Select(x => x.Id).OrderBy(x => x));
        Assert.Equal(list.Select(x => x.Id), stream.Select(x => x.Id));
    }

    /// <summary>
    /// 验证LIKE字面量中的通配符会转义，并支持忽略大小写比较方式。
    /// </summary>
    [Fact]
    public void ExpressionVisitor_LikeEscapesLiteralWildcardsAndHonorsComparison()
    {
        using var db = CreateNoConnectionStringClient(DatabaseType.Sqlite);
        var (sql, parameters) = db.Queryable<TestUser>()
            .Where(x => x.Name!.Contains("50%_\\", StringComparison.OrdinalIgnoreCase))
            .ToSql();

        Assert.Contains("ESCAPE", sql, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("LOWER(", sql, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(parameters.Values, value => value is string text && text.Contains("\\%", StringComparison.Ordinal) && text.Contains("\\_", StringComparison.Ordinal));
    }

    /// <summary>
    /// 验证所有内置数据库提供程序都会转义右引号标识符。
    /// </summary>
    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void DbProvider_QuoteName_EscapesClosingQuote(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var quoted = db.DbProvider.QuoteName(db.DbProvider.QuoteRight == "]" ? "a]b" : db.DbProvider.QuoteRight == "`" ? "a`b" : "a\"b");
        var doubled = db.DbProvider.QuoteRight + db.DbProvider.QuoteRight;
        Assert.Contains(doubled, quoted);
    }

    /// <summary>
    /// 验证索引存在性查询限定目标表，而不是只按索引名称全局判断。
    /// </summary>
    [Fact]
    public async Task DbMaintenance_IndexExists_IsTableScoped()
    {
        await using var db = CreateSqliteClient();
        await db.CodeFirst!.InitTableAsync<TestUser>();
        await db.DbMaintenance.CreateIndexAsync("test_user", "requested_index", ["Age"]);

        Assert.True(await db.DbMaintenance.IndexExistsAsync("test_user", "requested_index"));
        Assert.False(await db.DbMaintenance.IndexExistsAsync("missing_table", "requested_index"));
    }

    /// <summary>
    /// 验证CodeFirst新增非空列不拼接不类型安全的字符串默认值。
    /// </summary>
    [Fact]
    public async Task DbMaintenance_AddColumn_DoesNotUseStringDefault()
    {
        await using var db = CreateSqliteClient();
        await db.CodeFirst!.InitTableAsync<TestUser>();
        var sqlStatements = new List<string>();
        db.Aop.OnLogExecuting = (sql, _) => sqlStatements.Add(sql);

        await db.DbMaintenance.AddColumnAsync("test_user", new DbColumnInfo
        {
            ColumnName = "NewValue",
            DbTypeName = "INTEGER",
            IsNullable = false,
        });

        Assert.DoesNotContain(sqlStatements, sql => sql.Contains("DEFAULT ''", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// 验证批量导入复用普通插入的IsOnlyIgnoreInsert列策略。
    /// </summary>
    [Fact]
    public async Task BulkCopy_IgnoresOnlyInsertColumn()
    {
        await using var db = CreateSqliteClient();
        await db.CodeFirst!.InitTableAsync<InsertSemanticEntity>();
        var affected = await db.BulkCopy<InsertSemanticEntity>().BulkInsertAsync(new[]
        {
            new InsertSemanticEntity { Id = 1, Name = "value", AuditValue = "must be ignored" },
        });

        var row = await db.Queryable<InsertSemanticEntity>().FirstAsync();
        Assert.Equal(1, affected);
        Assert.Null(row!.AuditValue);
    }
}

/// <summary>
/// 没有覆盖唯一约束的Savable回退测试实体。
/// </summary>
[OrmTable(TableName = "requested_fallback_savable")]
public sealed class FallbackSavableEntity
{
    /// <summary>主键。</summary>
    [OrmColumn(IsPrimaryKey = true)]
    public int Id { get; set; }

    /// <summary>回退查询条件。</summary>
    public string? Code { get; set; }

    /// <summary>实体名称。</summary>
    public string? Name { get; set; }
}

/// <summary>
/// 投影Distinct测试实体。
/// </summary>
public sealed class SplitMessageProjection
{
    /// <summary>消息文本。</summary>
    public string? Message { get; set; }
}

/// <summary>
/// 批量插入列语义测试实体。
/// </summary>
[OrmTable(TableName = "requested_insert_semantics")]
public sealed class InsertSemanticEntity
{
    /// <summary>主键。</summary>
    [OrmColumn(IsPrimaryKey = true)]
    public int Id { get; set; }

    /// <summary>正常插入列。</summary>
    public string? Name { get; set; }

    /// <summary>仅允许更新、插入时由数据库处理的列。</summary>
    [OrmColumn(IsOnlyIgnoreInsert = true, IsNullable = NullableState.Nullable)]
    public string? AuditValue { get; set; }
}
