using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Jobs;

using FreeSql;

using SqlSugar;

using TORM;

using TUtility;

using OrmConnectionConfig = TORM.ConnectionConfig;
using OrmDbType = TORM.DatabaseType;

namespace ThingsGatewayRuntime.Benchmark;

[MemoryDiagnoser]
[SimpleJob(RuntimeMoniker.Net10_0, baseline: true)]
public class OrmBenchmark
{
    private OrmClient _ormClient;
    private SqlSugarClient _sqlSugarClient;
    private IFreeSql _freeSqlClient;

    private string _ormdbPath;
    private string _sugardbPath;
    private string _freeSqldbPath;

    private const int DataSize10000 = 10000;
    private const int DataSize50000 = 50000;

    private List<TestUser> _users10000;
    private List<TestUser> _users1000;
    private List<TestUser> _users50000;

    [GlobalSetup]
    public async Task Setup()
    {
        _ormdbPath = Path.Combine(Path.GetTempPath(), $"benchmark_orm_{Guid.NewGuid():N}.db");
        _sugardbPath = Path.Combine(Path.GetTempPath(), $"benchmark_sugar_{Guid.NewGuid():N}.db");
        _freeSqldbPath = Path.Combine(Path.GetTempPath(), $"benchmark_freesql_{Guid.NewGuid():N}.db");

        YitIdHelper.SetIdGenerator(new IdGeneratorOptions(1));

        await InitializeOrmClient().ConfigureAwait(false);
        InitializeSqlSugarClient();
        InitializeFreeSqlClient();

        _users10000 = GenerateTestUsers(DataSize10000);
        _users1000 = GenerateTestUsers(1000);
        _users50000 = GenerateTestUsers(DataSize50000);
    }

    [GlobalCleanup]
    public void Cleanup()
    {
        _freeSqlClient?.Dispose();

        if (File.Exists(_sugardbPath))
        {
            try { File.Delete(_sugardbPath); } catch { }
        }

        if (File.Exists(_ormdbPath))
        {
            try { File.Delete(_ormdbPath); } catch { }
        }

        if (File.Exists(_freeSqldbPath))
        {
            try { File.Delete(_freeSqldbPath); } catch { }
        }
    }

    private async Task InitializeOrmClient()
    {
        _ormClient = new OrmClient(new OrmConnectionConfig
        {
            DatabaseType = OrmDbType.Sqlite,
            ConnectionString = $"Data Source={_ormdbPath};"
        });


        if (_ormClient.CodeFirst != null)
        {
            await _ormClient.CodeFirst.InitTableAsync<TestUser>().ConfigureAwait(false);
        }
    }

    private void InitializeSqlSugarClient()
    {
        _sqlSugarClient = new SqlSugarClient(new SqlSugar.ConnectionConfig
        {
            DbType = SqlSugar.DbType.Sqlite,
            ConnectionString = $"Data Source={_sugardbPath};",

        });

        _sqlSugarClient.CodeFirst.InitTables<TestUser>();
    }

    private void InitializeFreeSqlClient()
    {
        _freeSqlClient = new FreeSqlBuilder()
            .UseConnectionString(DataType.Sqlite, $"Data Source={_freeSqldbPath};")
            .UseAutoSyncStructure(true)
            .Build();
    }

    private static List<TestUser> GenerateTestUsers(int count)
    {
        var list = new List<TestUser>(count);

        for (int i = 1; i <= count; i++)
        {
            list.Add(new TestUser
            {
                Id = YitIdHelper.NextId(),
                Name = $"User_{i}",
                Age = i % 100,
                Score = i * 0.1,
                IsActive = i % 2 == 0,
                CreateTime = DateTime.UtcNow.AddDays(-i),
                NullableAge = i % 3 == 0 ? i : null,
                Status = (TestStatus)(i % 3)
            });
        }

        return list;
    }

    #region InsertBatch_10000

    [Benchmark]
    [BenchmarkCategory("InsertBatch_10000")]
    public async Task TORM_InsertBatch_10000()
    {
        await _ormClient.Deletable<TestUser>().Where(x => true).ExecuteAsync().ConfigureAwait(false);
        await _ormClient.InsertableRange(_users10000).ExecuteAsync().ConfigureAwait(false);
    }

    [Benchmark]
    [BenchmarkCategory("InsertBatch_10000")]
    public async Task SqlSugar_InsertBatch_10000()
    {
        await _sqlSugarClient.Deleteable<TestUser>().Where(x => true).ExecuteCommandAsync().ConfigureAwait(false);
        await _sqlSugarClient.Insertable(_users10000).ExecuteCommandAsync().ConfigureAwait(false);
    }

    [Benchmark]
    [BenchmarkCategory("InsertBatch_10000")]
    public async Task FreeSql_InsertBatch_10000()
    {
        await _freeSqlClient.Delete<TestUser>().Where(u => true).ExecuteAffrowsAsync().ConfigureAwait(false);
        await _freeSqlClient.Insert<TestUser>().AppendData(_users10000).ExecuteAffrowsAsync().ConfigureAwait(false);
    }

    #endregion

    #region InsertBatch_50000

    [Benchmark]
    [BenchmarkCategory("InsertBatch_50000")]
    public async Task TORM_InsertBatch_50000()
    {
        await _ormClient.Deletable<TestUser>().Where(x => true).ExecuteAsync().ConfigureAwait(false);
        await _ormClient.InsertableRange(_users50000).ExecuteAsync().ConfigureAwait(false);
    }

    [Benchmark]
    [BenchmarkCategory("InsertBatch_50000")]
    public async Task SqlSugar_InsertBatch_50000()
    {
        await _sqlSugarClient.Deleteable<TestUser>().Where(x => true).ExecuteCommandAsync().ConfigureAwait(false);
        await _sqlSugarClient.Insertable(_users50000).ExecuteCommandAsync().ConfigureAwait(false);
    }

    [Benchmark]
    [BenchmarkCategory("InsertBatch_50000")]
    public async Task FreeSql_InsertBatch_50000()
    {
        await _freeSqlClient.Delete<TestUser>().Where(u => true).ExecuteAffrowsAsync().ConfigureAwait(false);
        await _freeSqlClient.Insert<TestUser>().AppendData(_users50000).ExecuteAffrowsAsync().ConfigureAwait(false);
    }

    #endregion

    #region BulkInsert_10000

    [Benchmark]
    [BenchmarkCategory("BulkInsert_10000")]
    public async Task TORM_BulkInsert_10000()
    {
        await _ormClient.Deletable<TestUser>().Where(x => true).ExecuteAsync().ConfigureAwait(false);
        await _ormClient.BulkCopy<TestUser>().BulkInsertAsync(_users10000).ConfigureAwait(false);
    }

    [Benchmark]
    [BenchmarkCategory("BulkInsert_10000")]
    public async Task SqlSugar_BulkInsert_10000()
    {
        await _sqlSugarClient.Deleteable<TestUser>().Where(x => true).ExecuteCommandAsync().ConfigureAwait(false);
        await _sqlSugarClient.Fastest<TestUser>().BulkCopyAsync(_users10000).ConfigureAwait(false);
    }

    [Benchmark]
    [BenchmarkCategory("BulkInsert_10000")]
    public async Task FreeSql_BulkInsert_10000()
    {
        await _freeSqlClient.Delete<TestUser>().Where(u => true).ExecuteAffrowsAsync().ConfigureAwait(false);
        await _freeSqlClient.Insert<TestUser>().AppendData(_users10000).ExecuteAffrowsAsync().ConfigureAwait(false);
    }

    #endregion

    #region BulkInsert_50000

    [Benchmark]
    [BenchmarkCategory("BulkInsert_50000")]
    public async Task TORM_BulkInsert_50000()
    {
        await _ormClient.Deletable<TestUser>().Where(x => true).ExecuteAsync().ConfigureAwait(false);
        await _ormClient.BulkCopy<TestUser>().BulkInsertAsync(_users50000).ConfigureAwait(false);
    }

    [Benchmark]
    [BenchmarkCategory("BulkInsert_50000")]
    public async Task SqlSugar_BulkInsert_50000()
    {
        await _sqlSugarClient.Deleteable<TestUser>().Where(x => true).ExecuteCommandAsync().ConfigureAwait(false);
        await _sqlSugarClient.Fastest<TestUser>().BulkCopyAsync(_users50000).ConfigureAwait(false);
    }

    [Benchmark]
    [BenchmarkCategory("BulkInsert_50000")]
    public async Task FreeSql_BulkInsert_50000()
    {
        await _freeSqlClient.Delete<TestUser>().Where(u => true).ExecuteAffrowsAsync().ConfigureAwait(false);
        await _freeSqlClient.Insert<TestUser>().AppendData(_users50000).ExecuteAffrowsAsync().ConfigureAwait(false);
    }

    #endregion

    #region GetList

    [Benchmark]
    [BenchmarkCategory("GetList")]
    public Task<List<TestUser>> TORM_GetList()
    {
        return _ormClient.Queryable<TestUser>()
            .Where(x => x.IsActive)
            .ToListAsync();
    }

    [Benchmark]
    [BenchmarkCategory("GetList")]
    public Task<List<TestUser>> SqlSugar_GetList()
    {
        return _sqlSugarClient.Queryable<TestUser>()
            .Where(x => x.IsActive)
            .ToListAsync();
    }

    [Benchmark]
    [BenchmarkCategory("GetList")]
    public Task<List<TestUser>> FreeSql_GetList()
    {
        return _freeSqlClient.Select<TestUser>()
            .Where(x => x.IsActive)
            .ToListAsync();
    }

    #endregion

    #region UpdateBatch_1000

    [Benchmark]
    [BenchmarkCategory("UpdateBatch_1000")]
    public async Task TORM_UpdateBatch_1000()
    {
        await _ormClient.UpdatableRange(_users1000).ExecuteAsync().ConfigureAwait(false);
    }

    /// <summary>
    /// 测量批量 SetColumns 表达式参数改写的累计分配和 Gen0/1/2 回收。
    /// </summary>
    [Benchmark]
    [BenchmarkCategory("UpdateSqlRewrite_1000")]
    public int TORM_UpdateExpressionSql_1000()
    {
        return _ormClient.UpdatableRange(_users1000)
            .SetColumns(x => new TestUser { Score = x.Score + 1.25 })
            .BatchSize(100)
            .ToSqlList()
            .Sum(item => item.Sql.Length);
    }

    [Benchmark]
    [BenchmarkCategory("UpdateBatch_1000")]
    public async Task SqlSugar_UpdateBatch_1000()
    {
        await _sqlSugarClient.Updateable(_users1000).ExecuteCommandAsync().ConfigureAwait(false);
    }

    [Benchmark]
    [BenchmarkCategory("UpdateBatch_1000")]
    public async Task FreeSql_UpdateBatch_1000()
    {
        await _freeSqlClient.Update<TestUser>()
            .SetSource(_users1000)
            .ExecuteAffrowsAsync()
            .ConfigureAwait(false);
    }

    #endregion

    #region BulkUpdate_50000

    [Benchmark]
    [BenchmarkCategory("BulkUpdate_50000")]
    public Task TORM_BulkUpdate_50000()
    {
        return _ormClient.BulkCopy<TestUser>().BulkUpdateAsync(_users50000);
    }

    [Benchmark]
    [BenchmarkCategory("BulkUpdate_50000")]
    public Task SqlSugar_BulkUpdate_50000()
    {
        return _sqlSugarClient.Fastest<TestUser>().BulkUpdateAsync(_users50000);
    }

    [Benchmark]
    [BenchmarkCategory("BulkUpdate_50000")]
    public async Task FreeSql_BulkUpdate_50000()
    {
        await _freeSqlClient.Update<TestUser>()
            .SetSource(_users50000)
            .ExecuteAffrowsAsync()
            .ConfigureAwait(false);
    }

    #endregion

    #region SaveBatch_1000

    [Benchmark]
    [BenchmarkCategory("SaveBatch_1000")]
    public Task TORM_SaveBatchUpsert_1000()
    {
        return _ormClient.Savable<TestUser>(_users1000).ExecuteAsync();
    }

    [Benchmark]
    [BenchmarkCategory("SaveBatch_1000")]
    public Task TORM_SaveBatch_1000()
    {
        return _ormClient.Savable<TestUser>(_users1000).UseLegacyMode().ExecuteAsync();
    }

    [Benchmark]
    [BenchmarkCategory("SaveBatch_1000")]
    public Task SqlSugar_SaveBatch_1000()
    {
        return _sqlSugarClient.Storageable<TestUser>(_users1000).ExecuteCommandAsync();
    }

    [Benchmark]
    [BenchmarkCategory("SaveBatch_1000")]
    public async Task FreeSql_SaveBatch_1000()
    {
        await _freeSqlClient.InsertOrUpdate<TestUser>()
            .SetSource(_users1000)
            .ExecuteAffrowsAsync()
            .ConfigureAwait(false);
    }

    #endregion

    #region SaveBulk_50000

    [Benchmark]
    [BenchmarkCategory("SaveBulk_50000")]
    public Task TORM_SaveBulk_50000()
    {
        return _ormClient.BulkCopy<TestUser>().BulkMergeAsync(_users50000);
    }

    [Benchmark]
    [BenchmarkCategory("SaveBulk_50000")]
    public Task SqlSugar_SaveBulk_50000()
    {
        return _sqlSugarClient.Fastest<TestUser>().BulkMergeAsync(_users50000);
    }

    [Benchmark]
    [BenchmarkCategory("SaveBulk_50000")]
    public async Task FreeSql_SaveBulk_50000()
    {
        await _freeSqlClient.InsertOrUpdate<TestUser>()
            .SetSource(_users50000)
            .ExecuteAffrowsAsync()
            .ConfigureAwait(false);
    }

    #endregion

    #region DeleteBatch_10000

    [Benchmark]
    [BenchmarkCategory("DeleteBatch_10000")]
    public Task TORM_DeleteBatch_10000()
    {
        return _ormClient.Deletable<TestUser>()
            .Where(x => x.Id != 1)
            .ExecuteAsync();
    }

    [Benchmark]
    [BenchmarkCategory("DeleteBatch_10000")]
    public Task SqlSugar_DeleteBatch_10000()
    {
        return _sqlSugarClient.Deleteable<TestUser>()
            .Where(x => x.Id != 1)
            .ExecuteCommandAsync();
    }

    [Benchmark]
    [BenchmarkCategory("DeleteBatch_10000")]
    public async Task FreeSql_DeleteBatch_10000()
    {
        await _freeSqlClient.Delete<TestUser>()
            .Where(x => x.Id != 1)
            .ExecuteAffrowsAsync()
            .ConfigureAwait(false);
    }

    #endregion
}

public enum TestStatus
{
    Active = 0,
    Inactive = 1,
    Deleted = 2
}

[OrmTable(TableName = "test_user")]
[SugarTable("test_user")]
[FreeSql.DataAnnotations.Table(Name = "test_user")]
public class TestUser
{
    [OrmColumn(IsPrimaryKey = true)]
    [SugarColumn(IsPrimaryKey = true)]
    [FreeSql.DataAnnotations.Column(IsPrimary = true)]
    public long Id { get; set; }

    [OrmColumn(ColumnName = "user_name")]
    [SugarColumn(ColumnName = "user_name")]
    [FreeSql.DataAnnotations.Column(Name = "user_name")]
    public string? Name { get; set; }

    [OrmColumn]
    [SugarColumn]
    [FreeSql.DataAnnotations.Column]
    public int Age { get; set; }

    [OrmColumn]
    [SugarColumn]
    [FreeSql.DataAnnotations.Column]
    public double Score { get; set; }

    [OrmColumn]
    [SugarColumn]
    [FreeSql.DataAnnotations.Column]
    public bool IsActive { get; set; }

    [OrmColumn]
    [SugarColumn]
    [FreeSql.DataAnnotations.Column]
    public DateTime CreateTime { get; set; }

    [OrmColumn(IsNullable = NullableState.Nullable)]
    [SugarColumn(IsNullable = true)]
    [FreeSql.DataAnnotations.Column(IsNullable = true)]
    public int? NullableAge { get; set; }

    [OrmColumn]
    [SugarColumn]
    [FreeSql.DataAnnotations.Column]
    public TestStatus Status { get; set; }
}
