using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Jobs;

using EFCore.BulkExtensions;

using FreeSql;

using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

using SqlSugar;

using System.Data;
using System.Runtime.CompilerServices;

using TORM;

using OrmConnectionConfig = TORM.ConnectionConfig;
using OrmDbType = TORM.DatabaseType;

namespace TGateway.Benchmark;

/// <summary>比较各 ORM 的原生批处理与批量接口，数据准备和结果校验均不参与计时。</summary>
[GroupBenchmarksBy(BenchmarkLogicalGroupRule.ByCategory)]
[CategoriesColumn]
[MemoryDiagnoser]
[SimpleJob(RuntimeMoniker.Net10_0, baseline: true)]
public class OrmBenchmark
{
    /// <summary>仅初始化当前被测方法所属的 TORM 客户端，并在整个用例中复用连接。</summary>
    private OrmClient _ormClient;
    /// <summary>单用例串行复用 SqlSugar 客户端，避免自动关连接影响稳态吞吐。</summary>
    private SqlSugarClient _sqlSugarClient;
    /// <summary>复用 FreeSql 自有连接池，结构同步在计时前完成。</summary>
    private IFreeSql _freeSqlClient;
    /// <summary>串行复用无跟踪上下文，原生写入结束后清空变更跟踪器。</summary>
    private BenchmarkDbContext _efCoreContext;

    /// <summary>独立连接只负责夹具数据和校验，不参与 ORM 的被测操作。</summary>
    private SqliteConnection _fixtureConnection;
    /// <summary>每个基准实例独占目录，清理时只删除本实例创建的数据库。</summary>
    private string _databaseDirectory;
    /// <summary>所有提供程序使用同一数据库路径与禁用驱动连接池的基础连接串。</summary>
    private string _connectionString;

    /// <summary>普通批量插入和删除场景的记录数。</summary>
    private const int DataSize10000 = 10000;
    /// <summary>大批量写入及查询场景的记录数。</summary>
    private const int DataSize50000 = 50000;

    /// <summary>一万条原始输入，与五万条输入共用实体以排除数据生成成本。</summary>
    private List<TestUser> _users10000;
    /// <summary>一千条修改后的实体，主键与夹具数据重合。</summary>
    private List<TestUser> _users1000;
    /// <summary>五万条确定性原始实体，供插入、查询及状态重置使用。</summary>
    private List<TestUser> _users50000;
    /// <summary>修改所有非主键字段的大批量输入，同时覆盖空值写入和枚举更新。</summary>
    private List<TestUser> _updatedUsers50000;
    /// <summary>当前迭代预期的完整表内容，按主键递增排列。</summary>
    private IReadOnlyList<TestUser> _expectedUsers;

    /// <summary>预编译只读查询，避免表达式缓存查找与实体跟踪开销。</summary>
    private static readonly Func<BenchmarkDbContext, IAsyncEnumerable<TestUser>> ActiveUsersQuery =
        EF.CompileAsyncQuery((BenchmarkDbContext context) => context.Set<TestUser>().AsNoTracking().Where(x => x.IsActive));

    /// <summary>应用自行提供主键，批量写入不回读标识、不建立实体跟踪。</summary>
    private readonly BulkConfig _efCoreBulkConfig = new() { SetOutputIdentity = false, TrackingEntities = false };

    /// <summary>只为 TORM 方法创建客户端，避免其它 ORM 的初始化影响同一进程。</summary>
    [GlobalSetup(Targets = new[] { nameof(TORM_InsertBatch_10000), nameof(TORM_InsertBatch_50000), nameof(TORM_BulkInsert_10000), nameof(TORM_BulkInsert_50000),
        nameof(TORM_GetList), nameof(TORM_UpdateBatch_1000), nameof(TORM_UpdateExpressionSql_1000), nameof(TORM_BulkUpdate_50000),
        nameof(TORM_SaveBatchUpsert_1000), nameof(TORM_SaveBulk_50000), nameof(TORM_DeleteBatch_10000) })]
    public async Task SetupTorm()
    {
        SetupDatabase();
        _ormClient = new OrmClient(new OrmConnectionConfig
        {
            DatabaseType = OrmDbType.Sqlite,
            ConnectionString = $"{_connectionString};Journal Mode=WAL;Synchronous=Full;"
        });
        ConfigureConnection(await _ormClient.Ado.GetOpenedConnectionAsync().ConfigureAwait(false));
    }

    /// <summary>SqlSugar 使用属性映射和常开连接，所有写入均落到夹具预建表。</summary>
    [GlobalSetup(Targets = new[] { nameof(SqlSugar_InsertBatch_10000), nameof(SqlSugar_InsertBatch_50000), nameof(SqlSugar_BulkInsert_10000), nameof(SqlSugar_BulkInsert_50000),
        nameof(SqlSugar_GetList), nameof(SqlSugar_UpdateBatch_1000), nameof(SqlSugar_BulkUpdate_50000), nameof(SqlSugar_SaveBatch_1000),
        nameof(SqlSugar_SaveBulk_50000), nameof(SqlSugar_DeleteBatch_10000) })]
    public async Task SetupSqlSugar()
    {
        SetupDatabase();
        _sqlSugarClient = new SqlSugarClient(new SqlSugar.ConnectionConfig
        {
            DbType = SqlSugar.DbType.Sqlite,
            ConnectionString = _connectionString,
            InitKeyType = InitKeyType.Attribute,
            IsAutoCloseConnection = false
        });
        await _sqlSugarClient.Ado.OpenAsync().ConfigureAwait(false);
        ConfigureConnection(_sqlSugarClient.Ado.Connection);
    }

    /// <summary>FreeSql 关闭运行期结构同步，并对连接池中每个 SQLite 连接统一持久化设置。</summary>
    [GlobalSetup(Targets = new[] { nameof(FreeSql_InsertBatch_10000), nameof(FreeSql_InsertBatch_50000), nameof(FreeSql_BulkInsert_10000), nameof(FreeSql_BulkInsert_50000),
        nameof(FreeSql_GetList), nameof(FreeSql_UpdateBatch_1000), nameof(FreeSql_BulkUpdate_50000), nameof(FreeSql_SaveBatch_1000),
        nameof(FreeSql_SaveBulk_50000), nameof(FreeSql_DeleteBatch_10000) })]
    public Task SetupFreeSql()
    {
        SetupDatabase();
        _freeSqlClient = new FreeSqlBuilder()
            .UseConnectionString(DataType.Sqlite, $"{_connectionString};Journal Mode=WAL;Synchronous=Full;")
            .UseAutoSyncStructure(false)
            .Build();
        return Task.CompletedTask;
    }

    /// <summary>EF Core 复用上下文和常开连接，禁用自动变更检测与串行基准无需的线程安全检查。</summary>
    [GlobalSetup(Targets = new[] { nameof(EFCore_InsertBatch_10000), nameof(EFCore_InsertBatch_50000), nameof(EFCore_BulkInsert_10000), nameof(EFCore_BulkInsert_50000),
        nameof(EFCore_GetList), nameof(EFCore_UpdateBatch_1000), nameof(EFCore_BulkUpdate_50000), nameof(EFCore_SaveBatch_1000),
        nameof(EFCore_SaveBulk_50000), nameof(EFCore_DeleteBatch_10000) })]
    public async Task SetupEfCore()
    {
        SetupDatabase();
        var options = new DbContextOptionsBuilder<BenchmarkDbContext>()
            .UseSqlite(_connectionString)
            .UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking)
            .EnableThreadSafetyChecks(false)
            .Options;
        _efCoreContext = new BenchmarkDbContext(options);
        await _efCoreContext.Database.OpenConnectionAsync().ConfigureAwait(false);
        ConfigureConnection(_efCoreContext.Database.GetDbConnection());
        _ = _efCoreContext.Model;
    }

    /// <summary>所有 ORM 共用固定表结构、输入与初始查询数据；数据库只写入工作区临时目录。</summary>
    private void SetupDatabase([CallerFilePath] string sourceFile = "")
    {
        var workspaceRoot = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(sourceFile)!, "..", "..", ".."));
        _databaseDirectory = Path.Combine(workspaceRoot, ".codex-temp", "orm-benchmark", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_databaseDirectory);
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = Path.Combine(_databaseDirectory, "benchmark.db"),
            Pooling = false
        }.ConnectionString;
        _fixtureConnection = new SqliteConnection(_connectionString);
        _fixtureConnection.Open();
        ConfigureConnection(_fixtureConnection);
        using var command = _fixtureConnection.CreateCommand();
        command.CommandText = """
            CREATE TABLE test_user (
                Id INTEGER NOT NULL PRIMARY KEY,
                user_name TEXT NULL,
                Age INTEGER NOT NULL,
                Score REAL NOT NULL,
                IsActive INTEGER NOT NULL,
                CreateTime TEXT NOT NULL,
                NullableAge INTEGER NULL,
                Status INTEGER NOT NULL
            );
            """;
        command.ExecuteNonQuery();

        _users50000 = GenerateTestUsers(DataSize50000);
        _users10000 = _users50000.GetRange(0, DataSize10000);
        _updatedUsers50000 = GenerateTestUsers(DataSize50000, modified: true);
        _users1000 = _updatedUsers50000.GetRange(0, 1000);
        ResetRows(DataSize50000, _users50000);
    }

    /// <summary>统一使用 WAL 和完全同步提交，避免通过削弱某一 ORM 的持久性取得性能优势。</summary>
    private static void ConfigureConnection(IDbConnection connection)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA journal_mode=WAL; PRAGMA synchronous=FULL;";
        command.ExecuteNonQuery();
    }

    /// <summary>预先产生确定性数据；修改集与原始集共享主键，但每个非主键字段均可观察地变化。</summary>
    private static List<TestUser> GenerateTestUsers(int count, bool modified = false)
    {
        var list = new List<TestUser>(count);
        var timestamp = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        for (int i = 1; i <= count; i++)
        {
            list.Add(new TestUser
            {
                Id = i,
                Name = i % (modified ? 11 : 7) == 0 ? null : $"{(modified ? "Updated" : "User")}_'{i}",
                Age = (i + (modified ? 1 : 0)) % 100,
                Score = i * 0.1 + (modified ? 1.25 : 0),
                IsActive = modified ? i % 2 != 0 : i % 2 == 0,
                CreateTime = timestamp.AddSeconds(-i + (modified ? 1 : 0)),
                NullableAge = i % 3 == (modified ? 1 : 0) ? i : null,
                Status = (TestStatus)((i + (modified ? 1 : 0)) % 3)
            });
        }

        return list;
    }

    /// <summary>每次插入前清空表，避免删除成本和重复主键进入一万条插入计时。</summary>
    [IterationSetup(Targets = new[] { nameof(TORM_InsertBatch_10000), nameof(SqlSugar_InsertBatch_10000), nameof(FreeSql_InsertBatch_10000), nameof(EFCore_InsertBatch_10000),
        nameof(TORM_BulkInsert_10000), nameof(SqlSugar_BulkInsert_10000), nameof(FreeSql_BulkInsert_10000), nameof(EFCore_BulkInsert_10000) })]
    public void PrepareInsert10000() => ResetRows(0, _users10000);

    /// <summary>每次插入前清空表，五万条输入在计时前准备完毕。</summary>
    [IterationSetup(Targets = new[] { nameof(TORM_InsertBatch_50000), nameof(SqlSugar_InsertBatch_50000), nameof(FreeSql_InsertBatch_50000), nameof(EFCore_InsertBatch_50000),
        nameof(TORM_BulkInsert_50000), nameof(SqlSugar_BulkInsert_50000), nameof(FreeSql_BulkInsert_50000), nameof(EFCore_BulkInsert_50000) })]
    public void PrepareInsert50000() => ResetRows(0, _users50000);

    /// <summary>一千条更新始终命中真实存在且内容不同的记录。</summary>
    [IterationSetup(Targets = new[] { nameof(TORM_UpdateBatch_1000), nameof(SqlSugar_UpdateBatch_1000), nameof(FreeSql_UpdateBatch_1000), nameof(EFCore_UpdateBatch_1000) })]
    public void PrepareUpdate1000() => ResetRows(1000, _users1000);

    /// <summary>五万条更新每轮恢复原始值，避免空表或重复相同值造成虚假的更新吞吐。</summary>
    [IterationSetup(Targets = new[] { nameof(TORM_BulkUpdate_50000), nameof(SqlSugar_BulkUpdate_50000), nameof(FreeSql_BulkUpdate_50000), nameof(EFCore_BulkUpdate_50000) })]
    public void PrepareUpdate50000() => ResetRows(DataSize50000, _updatedUsers50000);

    /// <summary>保存场景预置一半记录，使每次执行同时包含五百条更新和五百条插入。</summary>
    [IterationSetup(Targets = new[] { nameof(TORM_SaveBatchUpsert_1000), nameof(SqlSugar_SaveBatch_1000), nameof(FreeSql_SaveBatch_1000), nameof(EFCore_SaveBatch_1000) })]
    public void PrepareSave1000() => ResetRows(500, _users1000);

    /// <summary>大批量保存同时覆盖两万五千条更新和两万五千条插入。</summary>
    [IterationSetup(Targets = new[] { nameof(TORM_SaveBulk_50000), nameof(SqlSugar_SaveBulk_50000), nameof(FreeSql_SaveBulk_50000), nameof(EFCore_SaveBulk_50000) })]
    public void PrepareSave50000() => ResetRows(DataSize50000 / 2, _updatedUsers50000);

    /// <summary>删除每轮都处理一万条实际存在的记录，完成后预期为空表。</summary>
    [IterationSetup(Targets = new[] { nameof(TORM_DeleteBatch_10000), nameof(SqlSugar_DeleteBatch_10000), nameof(FreeSql_DeleteBatch_10000), nameof(EFCore_DeleteBatch_10000) })]
    public void PrepareDelete10000() => ResetRows(DataSize10000, Array.Empty<TestUser>());

    /// <summary>用同一预备语句和单个事务重建夹具，不通过被测 ORM 制造有利的数据状态。</summary>
    private void ResetRows(int seedCount, IReadOnlyList<TestUser> expectedUsers)
    {
        using var transaction = _fixtureConnection.BeginTransaction();
        using var command = _fixtureConnection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "DELETE FROM test_user;";
        command.ExecuteNonQuery();
        command.CommandText = "INSERT INTO test_user (Id, user_name, Age, Score, IsActive, CreateTime, NullableAge, Status) VALUES ($id, $name, $age, $score, $active, $time, $nullableAge, $status);";
        command.Parameters.Add("$id", SqliteType.Integer);
        command.Parameters.Add("$name", SqliteType.Text);
        command.Parameters.Add("$age", SqliteType.Integer);
        command.Parameters.Add("$score", SqliteType.Real);
        command.Parameters.Add("$active", SqliteType.Integer);
        command.Parameters.Add("$time", SqliteType.Text);
        command.Parameters.Add("$nullableAge", SqliteType.Integer);
        command.Parameters.Add("$status", SqliteType.Integer);
        command.Prepare();
        for (int i = 0; i < seedCount; i++)
        {
            var user = _users50000[i];
            command.Parameters[0].Value = user.Id;
            command.Parameters[1].Value = (object?)user.Name ?? DBNull.Value;
            command.Parameters[2].Value = user.Age;
            command.Parameters[3].Value = user.Score;
            command.Parameters[4].Value = user.IsActive;
            command.Parameters[5].Value = user.CreateTime;
            command.Parameters[6].Value = user.NullableAge.HasValue ? (object)user.NullableAge.Value : DBNull.Value;
            command.Parameters[7].Value = (int)user.Status;
            command.ExecuteNonQuery();
        }
        transaction.Commit();
        _expectedUsers = expectedUsers;
    }

    /// <summary>在计时之外逐行核对主键和全部字段，拒绝空操作、漏写、空值丢失及错误类型映射。</summary>
    [IterationCleanup]
    public void ValidateRows()
    {
        using var command = _fixtureConnection.CreateCommand();
        command.CommandText = "SELECT Id, user_name, Age, Score, IsActive, CreateTime, NullableAge, Status FROM test_user ORDER BY Id;";
        using var reader = command.ExecuteReader();
        int count = 0;
        while (reader.Read())
        {
            if (count >= _expectedUsers.Count)
                throw new InvalidOperationException("The benchmark wrote more rows than expected.");
            var expected = _expectedUsers[count++];
            if (reader.GetInt64(0) != expected.Id || (reader.IsDBNull(1) ? null : reader.GetString(1)) != expected.Name ||
                reader.GetInt32(2) != expected.Age || Math.Abs(reader.GetDouble(3) - expected.Score) > 0.000001 ||
                reader.GetBoolean(4) != expected.IsActive || reader.GetDateTime(5) != expected.CreateTime ||
                (reader.IsDBNull(6) ? (int?)null : reader.GetInt32(6)) != expected.NullableAge || reader.GetInt32(7) != (int)expected.Status)
                throw new InvalidOperationException($"The benchmark produced incorrect values for row {expected.Id}.");
        }
        if (count != _expectedUsers.Count)
            throw new InvalidOperationException($"Expected {_expectedUsers.Count} rows, but found {count}.");
    }

    /// <summary>通过性验证额外核对查询物化结果，确认过滤、空值和字段映射与写入基准一致。</summary>
    public void ValidateQuery(List<TestUser> users)
    {
        users.Sort((left, right) => left.Id.CompareTo(right.Id));
        if (users.Count != DataSize50000 / 2)
            throw new InvalidOperationException($"Expected {DataSize50000 / 2} active users, but found {users.Count}.");
        for (int i = 0; i < users.Count; i++)
        {
            var actual = users[i];
            var expected = _users50000[i * 2 + 1];
            if (actual.Id != expected.Id || actual.Name != expected.Name || actual.Age != expected.Age ||
                Math.Abs(actual.Score - expected.Score) > 0.000001 || actual.IsActive != expected.IsActive ||
                actual.CreateTime != expected.CreateTime || actual.NullableAge != expected.NullableAge || actual.Status != expected.Status)
                throw new InvalidOperationException($"The query materialized incorrect values for row {expected.Id}.");
        }
    }

    /// <summary>先释放全部自有连接，再删除本实例数据库及 WAL 文件；清理失败不会被静默吞掉。</summary>
    [GlobalCleanup]
    public void Cleanup()
    {
        try
        {
            _efCoreContext?.Dispose();
            _ormClient?.Dispose();
            _sqlSugarClient?.Dispose();
            _freeSqlClient?.Dispose();
        }
        finally
        {
            _fixtureConnection?.Dispose();
            if (_databaseDirectory != null && Directory.Exists(_databaseDirectory))
                Directory.Delete(_databaseDirectory, recursive: true);
        }
    }

    #region InsertBatch_10000

    /// <summary>TORM 原生批处理复用 SQLite 预备语句和事务。</summary>
    [Benchmark(Baseline = true)]
    [BenchmarkCategory("InsertBatch_10000")]
    public Task TORM_InsertBatch_10000()
    {
        return _ormClient.InsertableRange(_users10000).ExecuteAsync();
    }

    /// <summary>SqlSugar 原生插入整批提交，清表由迭代准备完成。</summary>
    [Benchmark]
    [BenchmarkCategory("InsertBatch_10000")]
    public Task SqlSugar_InsertBatch_10000()
    {
        return _sqlSugarClient.Insertable(_users10000).ExecuteCommandAsync();
    }

    /// <summary>FreeSql 使用无参数批量 SQL，避免为每个单元格创建驱动参数。</summary>
    [Benchmark]
    [BenchmarkCategory("InsertBatch_10000")]
    public Task FreeSql_InsertBatch_10000()
    {
        return _freeSqlClient.Insert(_users10000).NoneParameter().ExecuteAffrowsAsync();
    }

    /// <summary>EF Core 原生范围插入，不进行自动变更检测或保存后的状态接受。</summary>
    [Benchmark]
    [BenchmarkCategory("InsertBatch_10000")]
    public Task EFCore_InsertBatch_10000()
    {
        return InsertEfCoreAsync(_users10000);
    }

    #endregion

    #region InsertBatch_50000

    /// <summary>TORM 将五万条输入一次交给 SQLite 批处理提供程序。</summary>
    [Benchmark(Baseline = true)]
    [BenchmarkCategory("InsertBatch_50000")]
    public Task TORM_InsertBatch_50000()
    {
        return _ormClient.InsertableRange(_users50000).ExecuteAsync();
    }

    /// <summary>SqlSugar 原生范围插入，不在计时内清理上轮数据。</summary>
    [Benchmark]
    [BenchmarkCategory("InsertBatch_50000")]
    public Task SqlSugar_InsertBatch_50000()
    {
        return _sqlSugarClient.Insertable(_users50000).ExecuteCommandAsync();
    }

    /// <summary>FreeSql 让提供程序按 SQLite 语句限制拆批，避免手工循环重复提交。</summary>
    [Benchmark]
    [BenchmarkCategory("InsertBatch_50000")]
    public Task FreeSql_InsertBatch_50000()
    {
        return _freeSqlClient.Insert(_users50000).NoneParameter().ExecuteAffrowsAsync();
    }

    /// <summary>EF Core 原生范围插入，跟踪器在每轮结束时整体清空。</summary>
    [Benchmark]
    [BenchmarkCategory("InsertBatch_50000")]
    public Task EFCore_InsertBatch_50000()
    {
        return InsertEfCoreAsync(_users50000);
    }

    #endregion

    #region BulkInsert_10000

    /// <summary>TORM 批量接口直接使用 SQLite 提供程序的预备语句路径。</summary>
    [Benchmark(Baseline = true)]
    [BenchmarkCategory("BulkInsert_10000")]
    public Task TORM_BulkInsert_10000()
    {
        return _ormClient.BulkCopy<TestUser>().BulkInsertAsync(_users10000);
    }

    /// <summary>SqlSugar 使用 Fastest 批量写入入口。</summary>
    [Benchmark]
    [BenchmarkCategory("BulkInsert_10000")]
    public Task SqlSugar_BulkInsert_10000()
    {
        return _sqlSugarClient.Fastest<TestUser>().BulkCopyAsync(_users10000);
    }

    /// <summary>FreeSql 的 SQLite 提供程序使用无参数范围插入作为批量路径。</summary>
    [Benchmark]
    [BenchmarkCategory("BulkInsert_10000")]
    public Task FreeSql_BulkInsert_10000()
    {
        return _freeSqlClient.Insert(_users10000).NoneParameter().ExecuteAffrowsAsync();
    }

    /// <summary>SQLite 批量插入使用 EF Core 扩展，报告中明确标注扩展名称。</summary>
    [Benchmark(Description = "EFCore+BulkExtensions_BulkInsert_10000")]
    [BenchmarkCategory("BulkInsert_10000")]
    public Task EFCore_BulkInsert_10000()
    {
        return _efCoreContext.BulkInsertAsync(_users10000, _efCoreBulkConfig);
    }

    #endregion

    #region BulkInsert_50000

    /// <summary>TORM 五万条批量插入由提供程序维护一个事务。</summary>
    [Benchmark(Baseline = true)]
    [BenchmarkCategory("BulkInsert_50000")]
    public Task TORM_BulkInsert_50000()
    {
        return _ormClient.BulkCopy<TestUser>().BulkInsertAsync(_users50000);
    }

    /// <summary>SqlSugar 将完整集合交给 Fastest，避免应用层拆成多次批量调用。</summary>
    [Benchmark]
    [BenchmarkCategory("BulkInsert_50000")]
    public Task SqlSugar_BulkInsert_50000()
    {
        return _sqlSugarClient.Fastest<TestUser>().BulkCopyAsync(_users50000);
    }

    /// <summary>FreeSql 无参数批量插入由提供程序统一拆批和提交。</summary>
    [Benchmark]
    [BenchmarkCategory("BulkInsert_50000")]
    public Task FreeSql_BulkInsert_50000()
    {
        return _freeSqlClient.Insert(_users50000).NoneParameter().ExecuteAffrowsAsync();
    }

    /// <summary>扩展直接执行 SQLite 批量插入，不创建 EF Core 实体状态。</summary>
    [Benchmark(Description = "EFCore+BulkExtensions_BulkInsert_50000")]
    [BenchmarkCategory("BulkInsert_50000")]
    public Task EFCore_BulkInsert_50000()
    {
        return _efCoreContext.BulkInsertAsync(_users50000, _efCoreBulkConfig);
    }

    #endregion

    #region GetList

    [Benchmark(Baseline = true)]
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

    /// <summary>预编译无跟踪查询，直接物化到预分配集合，不经过实体状态管理器。</summary>
    [Benchmark]
    [BenchmarkCategory("GetList")]
    public async Task<List<TestUser>> EFCore_GetList()
    {
        var users = new List<TestUser>(DataSize50000 / 2);
        await foreach (var user in ActiveUsersQuery(_efCoreContext).ConfigureAwait(false))
            users.Add(user);
        return users;
    }

    #endregion

    #region UpdateBatch_1000

    /// <summary>TORM 按实体主键逐行绑定预备语句，所有记录在一个事务内更新。</summary>
    [Benchmark(Baseline = true)]
    [BenchmarkCategory("UpdateBatch_1000")]
    public Task TORM_UpdateBatch_1000()
    {
        return _ormClient.UpdatableRange(_users1000).ExecuteAsync();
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

    /// <summary>SqlSugar 更新整批实体，包含将原有非空字段写为空值的情况。</summary>
    [Benchmark]
    [BenchmarkCategory("UpdateBatch_1000")]
    public Task SqlSugar_UpdateBatch_1000()
    {
        return _sqlSugarClient.Updateable(_users1000).ExecuteCommandAsync();
    }

    /// <summary>FreeSql 使用无参数实体批量更新，不先读回或逐个查询记录。</summary>
    [Benchmark]
    [BenchmarkCategory("UpdateBatch_1000")]
    public Task FreeSql_UpdateBatch_1000()
    {
        return _freeSqlClient.Update<TestUser>()
            .SetSource(_users1000)
            .NoneParameter()
            .ExecuteAffrowsAsync();
    }

    /// <summary>原生 EF Core 直接标记范围更新，关闭检测且省略保存后的状态接受遍历。</summary>
    [Benchmark]
    [BenchmarkCategory("UpdateBatch_1000")]
    public async Task EFCore_UpdateBatch_1000()
    {
        try
        {
            _efCoreContext.UpdateRange(_users1000);
            await _efCoreContext.SaveChangesAsync(acceptAllChangesOnSuccess: false).ConfigureAwait(false);
        }
        finally
        {
            _efCoreContext.ChangeTracker.Clear();
        }
    }

    #endregion

    #region BulkUpdate_50000

    /// <summary>TORM 批量更新传入修改集，确保每个输入字段均真正写入。</summary>
    [Benchmark(Baseline = true)]
    [BenchmarkCategory("BulkUpdate_50000")]
    public Task TORM_BulkUpdate_50000()
    {
        return _ormClient.BulkCopy<TestUser>().BulkUpdateAsync(_updatedUsers50000);
    }

    [Benchmark]
    [BenchmarkCategory("BulkUpdate_50000")]
    public Task SqlSugar_BulkUpdate_50000()
    {
        return _sqlSugarClient.Fastest<TestUser>().BulkUpdateAsync(_updatedUsers50000);
    }

    [Benchmark]
    [BenchmarkCategory("BulkUpdate_50000")]
    public Task FreeSql_BulkUpdate_50000()
    {
        return _freeSqlClient.Update<TestUser>()
            .SetSource(_updatedUsers50000).NoneParameter()
            .ExecuteAffrowsAsync();
    }

    /// <summary>使用扩展的 SQLite 批量实体更新，保留每行不同的新值。</summary>
    [Benchmark(Description = "EFCore+BulkExtensions_BulkUpdate_50000")]
    [BenchmarkCategory("BulkUpdate_50000")]
    public Task EFCore_BulkUpdate_50000()
    {
        return _efCoreContext.BulkUpdateAsync(_updatedUsers50000, _efCoreBulkConfig);
    }

    #endregion

    #region SaveBatch_1000

    [Benchmark(Baseline = true)]
    [BenchmarkCategory("SaveBatch_1000")]
    public Task TORM_SaveBatchUpsert_1000()
    {
        return _ormClient.Savable<TestUser>(_users1000).ExecuteAsync();
    }

    [Benchmark]
    [BenchmarkCategory("SaveBatch_1000")]
    public Task SqlSugar_SaveBatch_1000()
    {
        return _sqlSugarClient.Storageable<TestUser>(_users1000).ExecuteCommandAsync();
    }

    [Benchmark]
    [BenchmarkCategory("SaveBatch_1000")]
    public Task FreeSql_SaveBatch_1000()
    {
        return _freeSqlClient.InsertOrUpdate<TestUser>()
            .SetSource(_users1000)
            .ExecuteAffrowsAsync();
    }

    /// <summary>EF Core 没有原生实体集合 upsert，使用扩展直接执行 SQLite 冲突更新。</summary>
    [Benchmark(Description = "EFCore+BulkExtensions_SaveBatch_1000")]
    [BenchmarkCategory("SaveBatch_1000")]
    public Task EFCore_SaveBatch_1000()
    {
        return _efCoreContext.BulkInsertOrUpdateAsync(_users1000, _efCoreBulkConfig);
    }

    #endregion

    #region SaveBulk_50000

    [Benchmark(Baseline = true)]
    [BenchmarkCategory("SaveBulk_50000")]
    public Task TORM_SaveBulk_50000()
    {
        return _ormClient.BulkCopy<TestUser>().BulkMergeAsync(_updatedUsers50000);
    }

    [Benchmark]
    [BenchmarkCategory("SaveBulk_50000")]
    public Task SqlSugar_SaveBulk_50000()
    {
        return _sqlSugarClient.Fastest<TestUser>().BulkMergeAsync(_updatedUsers50000);
    }

    [Benchmark]
    [BenchmarkCategory("SaveBulk_50000")]
    public Task FreeSql_SaveBulk_50000()
    {
        return _freeSqlClient.InsertOrUpdate<TestUser>()
            .SetSource(_updatedUsers50000)
            .ExecuteAffrowsAsync();
    }

    /// <summary>扩展在一个 SQLite 批量操作内完成新增与更新，不做逐实体存在性查询。</summary>
    [Benchmark(Description = "EFCore+BulkExtensions_SaveBulk_50000")]
    [BenchmarkCategory("SaveBulk_50000")]
    public Task EFCore_SaveBulk_50000()
    {
        return _efCoreContext.BulkInsertOrUpdateAsync(_updatedUsers50000, _efCoreBulkConfig);
    }

    #endregion

    #region DeleteBatch_10000

    [Benchmark(Baseline = true)]
    [BenchmarkCategory("DeleteBatch_10000")]
    public Task TORM_DeleteBatch_10000()
    {
        return _ormClient.Deletable<TestUser>()
            .Where(x => x.Id > 0)
            .ExecuteAsync();
    }

    [Benchmark]
    [BenchmarkCategory("DeleteBatch_10000")]
    public Task SqlSugar_DeleteBatch_10000()
    {
        return _sqlSugarClient.Deleteable<TestUser>()
            .Where(x => x.Id > 0)
            .ExecuteCommandAsync();
    }

    [Benchmark]
    [BenchmarkCategory("DeleteBatch_10000")]
    public Task FreeSql_DeleteBatch_10000()
    {
        return _freeSqlClient.Delete<TestUser>()
            .Where(x => x.Id > 0)
            .ExecuteAffrowsAsync();
    }

    /// <summary>原生集合删除直接生成单条 SQL，省去查询、实体物化和跟踪成本。</summary>
    [Benchmark]
    [BenchmarkCategory("DeleteBatch_10000")]
    public Task EFCore_DeleteBatch_10000()
    {
        return _efCoreContext.Set<TestUser>().Where(x => x.Id > 0).ExecuteDeleteAsync();
    }

    #endregion

    /// <summary>原生范围插入只维护必要的新增状态，保存成功或失败后均释放全部实体跟踪。</summary>
    private async Task InsertEfCoreAsync(List<TestUser> users)
    {
        try
        {
            _efCoreContext.AddRange(users);
            await _efCoreContext.SaveChangesAsync(acceptAllChangesOnSuccess: false).ConfigureAwait(false);
        }
        finally
        {
            _efCoreContext.ChangeTracker.Clear();
        }
    }
}
