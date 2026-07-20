using Xunit;

namespace ThingsGatewayRuntime.Test.OrmTest;

/// <summary>
/// 使用真实 SQLite 文件验证 TORM 时间桶查询的筛选、聚合和跨分表行为。
/// </summary>
public sealed class OrmTimeBucketQueryTests : OrmTestBase
{
    /// <summary>
    /// 验证各标准数据库提供程序生成自己的时间差和布尔转换表达式。
    /// </summary>
    /// <param name="databaseType">待验证的数据库类型。</param>
    /// <param name="expectedBucketSql">桶编号表达式必须包含的方言关键字。</param>
    /// <param name="expectedStateSql">状态表达式必须包含的方言片段。</param>
    [Theory]
    [InlineData(DatabaseType.Sqlite, "strftime", "= 1")]
    [InlineData(DatabaseType.MySql, "TIMESTAMPDIFF", "= 1")]
    [InlineData(DatabaseType.PostgreSql, "EXTRACT(EPOCH", "WHEN \"State\" THEN")]
    [InlineData(DatabaseType.SqlServer, "DATEDIFF_BIG", "= 1")]
    public void TimeBucketQuery_UsesDatabaseDialect(
        DatabaseType databaseType,
        string expectedBucketSql,
        string expectedStateSql)
    {
        using var db = CreateNoConnectionStringClient(databaseType);
        var bucketSql = db.DbProvider.SqlBuilder.GetTimeBucketIndexExpression("\"SampleTime\"", "@origin", "@bucket");
        var stateSql = db.DbProvider.SqlBuilder.GetBooleanToIntegerExpression("\"State\"");

        Assert.Contains(expectedBucketSql, bucketSql, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(expectedStateSql, stateSql, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// 验证五种聚合均在 SQLite 存储侧完成，并保留各自的状态语义。
    /// </summary>
    [Fact]
    public async Task TimeBucketQuery_AggregatesFilteredSqliteRows()
    {
        var databasePath = CreateDatabasePath();
        var db = CreateSqliteClient(databasePath);
        try
        {
            await db.CodeFirst!.InitTableAsync<TimeBucketTestEntity>();
            var journalMode = await db.Ado.ExecuteScalarAsync("PRAGMA journal_mode;");
            Assert.Equal("wal", Convert.ToString(journalMode, System.Globalization.CultureInfo.InvariantCulture), ignoreCase: true);
            var origin = new DateTime(2026, 7, 20, 0, 0, 0, DateTimeKind.Utc);
            await db.InsertableRange(new[]
            {
                CreateSample(1, 101, origin.AddMilliseconds(100), 1m, true),
                CreateSample(2, 101, origin.AddMilliseconds(400), 3m, false),
                CreateSample(3, 101, origin.AddMilliseconds(1000), 7m, true),
                CreateSample(4, 101, origin.AddMilliseconds(1400), 9m, true),
                CreateSample(5, 202, origin.AddMilliseconds(200), 999m, true)
            }).ExecuteAsync();

            await AssertAggregationAsync(db, origin, OrmTimeBucketAggregation.Average, [2m, 8m], [false, true]);
            await AssertAggregationAsync(db, origin, OrmTimeBucketAggregation.Minimum, [1m, 7m], [false, true]);
            await AssertAggregationAsync(db, origin, OrmTimeBucketAggregation.Maximum, [3m, 9m], [false, true]);
            await AssertAggregationAsync(db, origin, OrmTimeBucketAggregation.First, [1m, 7m], [true, true]);
            await AssertAggregationAsync(db, origin, OrmTimeBucketAggregation.Last, [3m, 9m], [false, true]);
        }
        finally
        {
            await db.DisposeAsync();
            DeleteDatabase(databasePath);
        }
    }

    /// <summary>
    /// 验证时间桶聚合先联合实际 SQLite 月分表，再执行全局分桶和排序。
    /// </summary>
    [Fact]
    public async Task TimeBucketQuery_AggregatesAcrossSqliteSplitTables()
    {
        var databasePath = CreateDatabasePath();
        var db = CreateSqliteClient(databasePath);
        try
        {
            var origin = new DateTime(2026, 1, 31, 23, 59, 59, DateTimeKind.Utc);
            await db.InsertableRange(new[]
            {
                new TimeBucketSplitTestEntity { Id = 1, SeriesId = 101, SampleTime = origin.AddMilliseconds(100), Value = 2m, State = true },
                new TimeBucketSplitTestEntity { Id = 2, SeriesId = 101, SampleTime = origin.AddMilliseconds(1000), Value = 4m, State = true }
            }).SplitTable().ExecuteAsync();

            var rows = await db.Queryable<TimeBucketSplitTestEntity>()
                .Split(origin, origin.AddSeconds(2))
                .Where(a => a.SeriesId == 101 && a.SampleTime >= origin && a.SampleTime <= origin.AddSeconds(2))
                .ToTimeBucketListAsync(
                    a => a.SampleTime,
                    a => a.Value,
                    a => a.State,
                    new OrmTimeBucketQuery
                    {
                        Origin = origin,
                        BucketMilliseconds = 1000,
                        Aggregation = OrmTimeBucketAggregation.Average,
                        Take = 10
                    });

            Assert.Equal([0L, 1L], rows.Select(row => row.BucketIndex).ToArray());
            Assert.Equal([2m, 4m], rows.Select(row => row.Value).ToArray());
        }
        finally
        {
            await db.DisposeAsync();
            DeleteDatabase(databasePath);
        }
    }

    /// <summary>
    /// 执行单种聚合并校验桶编号、数值和状态。
    /// </summary>
    /// <param name="db">SQLite TORM 客户端。</param>
    /// <param name="origin">时间桶查询起点。</param>
    /// <param name="aggregation">待验证的聚合方式。</param>
    /// <param name="expectedValues">预期聚合数值。</param>
    /// <param name="expectedStates">预期聚合状态。</param>
    private static async Task AssertAggregationAsync(
        OrmClient db,
        DateTime origin,
        OrmTimeBucketAggregation aggregation,
        decimal[] expectedValues,
        bool[] expectedStates)
    {
        var rows = await db.Queryable<TimeBucketTestEntity>()
            .Where(a => a.SeriesId == 101 && a.SampleTime >= origin && a.SampleTime <= origin.AddSeconds(2))
            .ToTimeBucketListAsync(
                a => a.SampleTime,
                a => a.Value,
                a => a.State,
                new OrmTimeBucketQuery
                {
                    Origin = origin,
                    BucketMilliseconds = 1000,
                    Aggregation = aggregation,
                    Take = 10
                });

        Assert.Equal([0L, 1L], rows.Select(row => row.BucketIndex).ToArray());
        Assert.Equal(expectedValues, rows.Select(row => row.Value).ToArray());
        Assert.Equal(expectedStates, rows.Select(row => row.State).ToArray());
    }

    /// <summary>
    /// 创建普通表使用的时间序列测试记录。
    /// </summary>
    /// <param name="id">记录主键。</param>
    /// <param name="seriesId">序列标识。</param>
    /// <param name="sampleTime">采样时间。</param>
    /// <param name="value">采样值。</param>
    /// <param name="state">采样状态。</param>
    /// <returns>可直接写入 SQLite 的测试实体。</returns>
    private static TimeBucketTestEntity CreateSample(int id, long seriesId, DateTime sampleTime, decimal value, bool state)
    {
        return new TimeBucketTestEntity
        {
            Id = id,
            SeriesId = seriesId,
            SampleTime = sampleTime,
            Value = value,
            State = state
        };
    }

    /// <summary>
    /// 创建启用 WAL 且禁用连接池的真实 SQLite 文件客户端。
    /// </summary>
    /// <param name="databasePath">SQLite 文件路径。</param>
    /// <returns>独占测试数据库文件的 TORM 客户端。</returns>
    private static OrmClient CreateSqliteClient(string databasePath)
    {
        return new OrmClient(new ConnectionConfig
        {
            DatabaseType = DatabaseType.Sqlite,
            ConnectionString = $"Data Source={databasePath};journal mode=WAL;Pooling=False"
        });
    }

    /// <summary>
    /// 为当前测试创建互不冲突的 SQLite 文件路径。
    /// </summary>
    /// <returns>尚未创建的临时数据库文件路径。</returns>
    private static string CreateDatabasePath()
    {
        var directory = Path.Combine(Path.GetTempPath(), "TORM.Tests", "TimeBucket");
        Directory.CreateDirectory(directory);
        return Path.Combine(directory, $"{Guid.NewGuid():N}.db");
    }

    /// <summary>
    /// 删除 SQLite 主文件及 WAL 伴随文件。
    /// </summary>
    /// <param name="databasePath">SQLite 主文件路径。</param>
    private static void DeleteDatabase(string databasePath)
    {
        foreach (var path in new[] { databasePath, $"{databasePath}-wal", $"{databasePath}-shm" })
        {
            if (File.Exists(path))
                File.Delete(path);
        }
    }
}

/// <summary>
/// 普通表时间桶查询使用的 SQLite 测试实体。
/// </summary>
[OrmTable("torm_time_bucket")]
internal sealed class TimeBucketTestEntity
{
    /// <summary>
    /// 测试记录主键。
    /// </summary>
    [OrmColumn(IsPrimaryKey = true)]
    public int Id { get; set; }

    /// <summary>
    /// 用于验证筛选条件的序列标识。
    /// </summary>
    public long SeriesId { get; set; }

    /// <summary>
    /// 用于计算桶编号和桶内顺序的采样时间。
    /// </summary>
    public DateTime SampleTime { get; set; }

    /// <summary>
    /// 参与时间桶聚合的数值。
    /// </summary>
    public decimal Value { get; set; }

    /// <summary>
    /// 参与时间桶状态聚合的布尔值。
    /// </summary>
    public bool State { get; set; }
}

/// <summary>
/// 跨月分表时间桶查询使用的 SQLite 测试实体。
/// </summary>
[OrmTable("torm_time_bucket_split", SplitType = SplitTableType.Month, SplitColumn = nameof(SampleTime))]
internal sealed class TimeBucketSplitTestEntity
{
    /// <summary>
    /// 测试记录主键。
    /// </summary>
    [OrmColumn(IsPrimaryKey = true)]
    public int Id { get; set; }

    /// <summary>
    /// 用于验证筛选条件的序列标识。
    /// </summary>
    public long SeriesId { get; set; }

    /// <summary>
    /// 同时用于月分表和时间桶计算的采样时间。
    /// </summary>
    public DateTime SampleTime { get; set; }

    /// <summary>
    /// 参与时间桶聚合的数值。
    /// </summary>
    public decimal Value { get; set; }

    /// <summary>
    /// 参与时间桶状态聚合的布尔值。
    /// </summary>
    public bool State { get; set; }
}
