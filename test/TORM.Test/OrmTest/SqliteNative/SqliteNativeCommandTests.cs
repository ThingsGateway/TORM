using Microsoft.Data.Sqlite;

using SQLitePCL;

using System.Diagnostics;

using Xunit;

namespace TGateway.Test.OrmTest.SqliteNative;

/// <summary>对照标准驱动的持久化字节、事务错误和资源生命周期，验证原生批量绑定的写入合同。</summary>
public sealed class SqliteNativeCommandTests
{
    /// <summary>固定十六行并核对实际命令类型，防止样本过小而只验证驱动分支。</summary>
    private const int BatchSize = 16;

    /// <summary>覆盖驱动支持的 CLR 类型、显式存储形式及截断边界，避免仅验证一类数字热负载。</summary>
    public static IEnumerable<object?[]> ParameterCases()
    {
        object?[] values =
        [
            null, DBNull.Value, false, true, byte.MaxValue, sbyte.MinValue, short.MinValue, ushort.MaxValue,
            int.MinValue, uint.MaxValue, long.MinValue, ulong.MaxValue, 0m, decimal.MaxValue, decimal.MinValue, 1.230000m,
            0d, -0d, 1.2345678901234567d, double.Epsilon, double.MaxValue, double.PositiveInfinity, double.NegativeInfinity,
            1.2345678f, float.Epsilon, (Half)1.25, '\0', '中', '\uD800', "", "中文😀\0尾部", "bad\uD800tail", new string('中', 10000),
            Array.Empty<byte>(), new byte[] { 0, 1, 255 }, new Memory<byte>([0, 255]), new ReadOnlyMemory<byte>([1, 2, 3]),
            DateTime.MinValue, DateTime.MaxValue, new DateTime(2026, 11, 19, 1, 2, 3, DateTimeKind.Utc).AddTicks(1234567),
            new DateTime(2026, 11, 19, 1, 2, 3, DateTimeKind.Local), DateTimeOffset.MinValue, DateTimeOffset.MaxValue,
            new DateTimeOffset(2026, 11, 19, 1, 2, 3, TimeSpan.FromHours(-7)).AddTicks(1234000),
            new DateOnly(2024, 2, 29), DateOnly.MaxValue, TimeOnly.MinValue, TimeOnly.MaxValue,
            new TimeOnly(1, 2, 3), new TimeOnly(1, 2, 3).Add(TimeSpan.FromTicks(1234567)),
            TimeSpan.MinValue, TimeSpan.MaxValue, TimeSpan.FromTicks(123456789), Guid.Empty, Guid.Parse("abcdefff-1234-5678-90ab-cdef01234567"),
            UInt128.MaxValue, SqliteNativeProbeEnum.Maximum
        ];
        for (var index = 0; index < values.Length; index++) yield return [$"default-{index}", values[index], null, null];
        foreach (var value in new object[] { DateTime.MinValue, DateTime.MaxValue, new DateTime(2024, 2, 29, 23, 59, 59, 999), new DateTimeOffset(2026, 11, 19, 0, 0, 0, TimeSpan.FromHours(14)), new DateOnly(2024, 2, 29), TimeOnly.MaxValue, TimeSpan.MinValue })
            yield return [$"real-{value.GetType().Name}-{value}", value, SqliteType.Real, null];
        yield return ["guid-blob", Guid.Parse("abcdefff-1234-5678-90ab-cdef01234567"), SqliteType.Blob, null];
        yield return ["char-integer", '中', SqliteType.Integer, null];
        foreach (var size in new[] { -1, 0, 1, 2, 3, 100 })
        {
            yield return [$"text-size-{size}", "中😀tail", null, size];
            yield return [$"blob-size-{size}", new byte[] { 0, 1, 2, 255 }, null, size];
            yield return [$"decimal-size-{size}", 1.234567890123456789m, null, size];
            yield return [$"date-size-{size}", DateTime.MaxValue, null, size];
        }
        yield return ["short-utf8-170-ascii", new string('a', 170), null, null];
        yield return ["short-utf8-170-cjk", new string('中', 170), null, null];
        yield return ["long-utf8-171-cjk", new string('中', 171), null, null];
        yield return ["short-utf8-170-invalid-surrogates", new string('\uD800', 170), null, null];
        yield return ["short-utf8-170-surrogate-pairs", string.Concat(Enumerable.Repeat("😀", 85)), null, null];
    }

    /// <summary>同一值在三种普通写入及三种 Bulk 入口中都必须保留驱动的 SQLite 类型、字节和受影响行数。</summary>
    [Theory]
    [MemberData(nameof(ParameterCases))]
    public async Task ValuesMatchDriver(string label, object? value, SqliteType? sqliteType, int? size)
    {
        Assert.NotEmpty(label);
        for (var operation = 0; operation < 6; operation++)
        {
            var expected = await StoreAndRead(true, operation, value, sqliteType, size);
            var actual = await StoreAndRead(false, operation, value, sqliteType, size);
            Assert.Equal(expected, actual);
        }
    }

    /// <summary>非法值在首行或后续行出现时都不能留下部分提交，错误之后连接仍可使用。</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task InvalidValuesRollbackAndReleaseStatements(bool driver)
    {
        var provider = new SqliteProvider();
        await using var ado = new SqliteComparisonAdo(provider, driver);
        await CreateTable(ado);
        foreach (var bad in new object[] { double.NaN, float.NaN, (Half)double.NaN, new Version(1, 2), Int128.MaxValue })
        {
            var rows = Enumerable.Range(1, BatchSize).Select(index => new SqliteNativeProbeRow { Id = index, Value = index == 2 ? bad : "rolled back" }).ToArray();
            await Assert.ThrowsAsync<InvalidOperationException>(() => provider.CreateInsertable(ado, rows).ExecuteAsync());
            Assert.Null(ado.Transaction);
            Assert.Equal(0L, await ado.ExecuteScalarAsync("SELECT COUNT(*) FROM native_values"));
        }
        await provider.CreateInsertable<SqliteNativeProbeRow>(ado, [new() { Id = 3, Value = "reused" }]).ExecuteAsync();
        Assert.Equal("reused", await ado.ExecuteScalarAsync("SELECT Value FROM native_values"));
    }

    /// <summary>日志阶段修改参数长度和值，或执行入口替换参数对象，都不能复用失效的绑定序号。</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task MutableParametersKeepBindingAndAopBehavior(bool driver)
    {
        var provider = new SqliteProvider();
        await using var ado = new SqliteComparisonAdo(provider, driver);
        await CreateTable(ado);
        var calls = 0;
        ado.BeforeCommand = command =>
        {
            if (++calls != 2) return;
            var value = command.Parameters.Cast<SqliteParameter>().Single(item => item.ParameterName == "@Value");
            command.Parameters.Remove(value);
            command.Parameters.Add(new SqliteParameter("@Value", "replacement") { Size = 3 });
        };
        var rows = Enumerable.Range(1, BatchSize).Select(index => new SqliteNativeProbeRow { Id = index, Value = index == 1 ? "first" : "second" }).ToArray();
        await provider.CreateInsertable(ado, rows).ExecuteAsync();
        Assert.Equal(BatchSize, calls);
        Assert.Equal("rep", await ado.ExecuteScalarAsync("SELECT Value FROM native_values WHERE Id=2"));
        Assert.Equal("rep", await ado.ExecuteScalarAsync("SELECT Value FROM native_values WHERE Id=16"));
        ado.BeforeCommand = null;
        ado.Aop.OnLogExecuting = (_, parameters) =>
        {
            var parameter = (SqliteParameter)parameters!.Single(item => item.ParameterName == "@Value");
            parameter.Value = DateTime.MaxValue;
            parameter.Size = 0;
        };
        var nextRows = Enumerable.Range(BatchSize + 1, BatchSize).Select(index => new SqliteNativeProbeRow { Id = index, Value = "ignored" }).ToArray();
        await provider.CreateInsertable(ado, nextRows).ExecuteAsync();
        ado.Aop.OnLogExecuting = null;
        Assert.Equal(string.Empty, await ado.ExecuteScalarAsync("SELECT Value FROM native_values WHERE Id=17"));
    }

    /// <summary>原生参数被同类型参数替换、改成无前缀名称并重排后，计划必须重建且后续行继续读取新的参数引用。</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ReplacedNativeParameterRebuildsBindingPlan(bool driver)
    {
        var provider = new SqliteProvider();
        await using var ado = new SqliteComparisonAdo(provider, driver);
        await CreateTable(ado);
        var calls = 0;
        ado.BeforeCommand = command =>
        {
            if (++calls != 2) return;
            var old = command.Parameters.Cast<SqliteParameter>().Single(item => item.ParameterName == "@Value");
            var replacement = command.CreateParameter();
            replacement.ParameterName = "Value";
            replacement.Value = "replacement";
            replacement.Size = 3;
            command.Parameters.Remove(old);
            command.Parameters.Insert(0, replacement);
        };
        var rows = Enumerable.Range(1, BatchSize).Select(index => new SqliteNativeProbeRow { Id = index, Value = "first" }).ToArray();
        Assert.Equal(BatchSize, await provider.CreateInsertable(ado, rows).ExecuteAsync());
        ado.BeforeCommand = null;
        Assert.Equal("first", await ado.ExecuteScalarAsync("SELECT Value FROM native_values WHERE Id=1"));
        Assert.Equal(BatchSize - 1L, await ado.ExecuteScalarAsync("SELECT COUNT(*) FROM native_values WHERE Value='rep'"));
    }

    /// <summary>触发器计数不扩大主语句影响数，语句结束后不得保留原生 statement 或阻止事务提交。</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TriggersAndNativeStatementsKeepOwnership(bool driver)
    {
        var provider = new SqliteProvider();
        await using var ado = new SqliteComparisonAdo(provider, driver);
        await CreateTable(ado);
        await ado.ExecuteNonQueryAsync("CREATE TABLE audit(Value); CREATE TRIGGER native_audit AFTER INSERT ON native_values BEGIN INSERT INTO audit VALUES(new.Value); INSERT INTO audit VALUES(new.Value); END;");
        var connection = (SqliteConnection)await ado.GetOpenedConnectionAsync();
        var baseline = StatementCount(connection);
        var rows = Enumerable.Range(1, BatchSize).Select(index => new SqliteNativeProbeRow { Id = index, Value = "audited" }).ToArray();
        Assert.Equal(BatchSize, await provider.CreateInsertable(ado, rows).ExecuteAsync());
        Assert.Equal(baseline, StatementCount(connection));
        Assert.Equal(BatchSize * 2L, await ado.ExecuteScalarAsync("SELECT COUNT(*) FROM audit"));
        Assert.Null(ado.Transaction);
    }

    /// <summary>写锁超时仍产生驱动错误码，命令释放后必须能解除锁并继续写入；数据库保持 WAL。</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task BusyTimeoutKeepsErrorAndWal(bool driver)
    {
        var file = Path.Combine(Path.GetTempPath(), $"native-lock-{Guid.NewGuid():N}.db");
        var connectionString = $"Data Source={file};Pooling=False;Default Timeout=1";
        try
        {
            var provider = new SqliteProvider();
            await using var ado = new SqliteComparisonAdo(provider, driver, connectionString);
            await ado.ExecuteNonQueryAsync("PRAGMA journal_mode=WAL; CREATE TABLE native_values(Id INTEGER PRIMARY KEY, Value)");
            using var blocker = new SqliteConnection(connectionString);
            blocker.Open();
            using var transaction = blocker.BeginTransaction();
            var watch = Stopwatch.StartNew();
            var exception = await Assert.ThrowsAsync<SqliteException>(() => provider.CreateInsertable<SqliteNativeProbeRow>(ado, [new() { Id = 1, Value = "blocked" }]).ExecuteAsync());
            Assert.Equal(raw.SQLITE_BUSY, exception.SqliteErrorCode);
            Assert.InRange(watch.Elapsed.TotalSeconds, 0.8, 5);
            transaction.Rollback();
            Assert.Equal(1, await provider.CreateInsertable<SqliteNativeProbeRow>(ado, [new() { Id = 1, Value = "after" }]).ExecuteAsync());
            Assert.Equal("wal", await ado.ExecuteScalarAsync("PRAGMA journal_mode"));
        }
        finally
        {
            foreach (var suffix in new[] { "", "-wal", "-shm" }) File.Delete(file + suffix);
        }
    }

    /// <summary>共享缓存读锁允许事务开始但阻止实际写入，覆盖原生 step 的锁等待、失败清理和后续复用。</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SharedReaderLockTimesOutAtWrite(bool driver)
    {
        var connectionString = $"Data Source=native-shared-{Guid.NewGuid():N};Mode=Memory;Cache=Shared;Pooling=False;Default Timeout=1";
        var provider = new SqliteProvider();
        await using var ado = new SqliteComparisonAdo(provider, driver, connectionString);
        await CreateTable(ado);
        await ado.ExecuteNonQueryAsync("INSERT INTO native_values VALUES(99,'reader')");
        using var blocker = new SqliteConnection(connectionString);
        blocker.Open();
        using var command = new SqliteCommand("SELECT * FROM native_values", blocker);
        using var reader = command.ExecuteReader();
        Assert.True(reader.Read());
        var watch = Stopwatch.StartNew();
        var rows = Enumerable.Range(1, BatchSize).Select(index => new SqliteNativeProbeRow { Id = index, Value = "blocked" }).ToArray();
        var exception = await Assert.ThrowsAsync<SqliteException>(() => provider.CreateInsertable(ado, rows).ExecuteAsync());
        Assert.Equal(raw.SQLITE_LOCKED, exception.SqliteErrorCode);
        Assert.InRange(watch.Elapsed.TotalSeconds, 0.8, 5);
        Assert.Null(ado.Transaction);
        reader.Dispose();
        Assert.Equal(BatchSize, await provider.CreateInsertable(ado, rows).ExecuteAsync());
    }

    /// <summary>三个 Bulk 入口在第二行失败或取消时保留完整事务责任，并能在回滚后继续使用连接。</summary>
    [Theory]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public async Task BulkFailureAndCancellationRespectTransactions(int operation)
    {
        foreach (var driver in new[] { false, true })
            foreach (var callerTransaction in new[] { false, true })
                foreach (var cancel in new[] { false, true })
                {
                    var provider = new SqliteProvider();
                    await using var ado = new SqliteComparisonAdo(provider, driver);
                    await CreateTable(ado);
                    await ado.ExecuteNonQueryAsync("INSERT INTO native_values VALUES(1, 'before'), (2, 'before')");
                    if (callerTransaction) await ado.BeginTransactionAsync();
                    using var cancellation = new CancellationTokenSource();
                    var seen = 0;
                    ado.Aop.OnLogExecuting = (_, _) => { if (cancel && ++seen == 2) cancellation.Cancel(); };
                    var rows = Enumerable.Range(0, BatchSize).Select(index => new SqliteNativeProbeRow
                    {
                        Id = index + (operation == 3 ? 3 : 1),
                        Value = index == 1 && !cancel ? double.NaN : "changed"
                    }).ToArray();
                    if (cancel) await Assert.ThrowsAnyAsync<OperationCanceledException>(() => ExecuteWrite(ado, provider, operation, rows, cancellation.Token));
                    else await Assert.ThrowsAsync<InvalidOperationException>(() => ExecuteWrite(ado, provider, operation, rows));
                    ado.Aop.OnLogExecuting = null;
                    if (callerTransaction)
                    {
                        Assert.NotNull(ado.Transaction);
                        await ado.RollbackTransactionAsync();
                    }
                    Assert.Null(ado.Transaction);
                    Assert.Equal(2L, await ado.ExecuteScalarAsync("SELECT COUNT(*) FROM native_values WHERE Value='before'"));
                    await ado.ExecuteNonQueryAsync("INSERT INTO native_values VALUES(9, 'after')");
                }
    }

    /// <summary>原生批次完成后延迟外键才在提交时失败，六个入口都必须保留约束错误且不留下部分数据。</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public async Task DeferredConstraintFailureKeepsBatchAtomicity(int operation)
    {
        foreach (var driver in new[] { false, true })
        {
            var provider = new SqliteProvider();
            await using var ado = new SqliteComparisonAdo(provider, driver);
            await ado.ExecuteNonQueryAsync("PRAGMA foreign_keys=ON; CREATE TABLE native_parent(Id INTEGER PRIMARY KEY); INSERT INTO native_parent VALUES(1); CREATE TABLE native_values(Id INTEGER PRIMARY KEY, Value INTEGER REFERENCES native_parent(Id) DEFERRABLE INITIALLY DEFERRED)");
            var rows = Enumerable.Range(1, BatchSize).Select(index => new SqliteNativeProbeRow { Id = index, Value = 1 }).ToArray();
            if (operation % 3 != 0) await provider.CreateInsertable(ado, rows).ExecuteAsync();
            foreach (var row in rows) row.Value = 2;
            var exception = await Assert.ThrowsAsync<SqliteException>(() => ExecuteWrite(ado, provider, operation, rows));
            Assert.Equal(raw.SQLITE_CONSTRAINT_FOREIGNKEY, exception.SqliteExtendedErrorCode);
            Assert.Null(ado.Transaction);
            Assert.Equal(operation % 3 == 0 ? 0L : BatchSize, await ado.ExecuteScalarAsync("SELECT COUNT(*) FROM native_values WHERE Value=1"));
            Assert.Equal(0L, await ado.ExecuteScalarAsync("SELECT COUNT(*) FROM native_values WHERE Value=2"));
            await ado.ExecuteNonQueryAsync("INSERT INTO native_parent VALUES(2)");
            Assert.Equal(BatchSize, await ExecuteWrite(ado, provider, operation, rows));
        }
    }

    /// <summary>拦截器改变语句形态或恢复原始 SQL 后，预备语句与驱动分支必须同步失效。</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ChangedSqlKeepsMultipleStatementsAndReturning(bool driver)
    {
        var provider = new SqliteProvider();
        await using var ado = new SqliteComparisonAdo(provider, driver);
        await CreateTable(ado);
        await ado.ExecuteNonQueryAsync("CREATE TABLE native_audit(Value)");
        string? originalSql = null;
        var count = 0;
        ado.BeforeCommand = command =>
        {
            originalSql ??= command.CommandText;
            command.CommandText = ++count switch
            {
                1 => originalSql,
                2 => originalSql + "; INSERT INTO native_audit VALUES(@Value)",
                3 => originalSql + " RETURNING Id",
                _ => originalSql
            };
        };
        var rows = Enumerable.Range(1, BatchSize).Select(index => new SqliteNativeProbeRow { Id = index, Value = index == 2 ? "b" : "other" }).ToArray();
        Assert.Equal(BatchSize + 1, await provider.CreateInsertable(ado, rows).ExecuteAsync());
        ado.BeforeCommand = null;
        Assert.Equal((long)BatchSize, await ado.ExecuteScalarAsync("SELECT COUNT(*) FROM native_values"));
        Assert.Equal("b", await ado.ExecuteScalarAsync("SELECT Value FROM native_audit"));
    }

    /// <summary>已有读取器时必须保持驱动拒绝重复执行的约束，不能绕过状态检查再次产生写入。</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task OpenReaderRejectsAnotherExecution(bool driver)
    {
        var provider = new SqliteProvider();
        await using var ado = new SqliteComparisonAdo(provider, driver);
        await CreateTable(ado);
        SqliteDataReader? reader = null;
        ado.BeforeCommand = command => reader = ((SqliteCommand)command).ExecuteReader();
        try
        {
            var rows = Enumerable.Range(1, BatchSize).Select(index => new SqliteNativeProbeRow { Id = index, Value = "single execution" }).ToArray();
            await Assert.ThrowsAsync<InvalidOperationException>(() => provider.CreateInsertable(ado, rows).ExecuteAsync());
        }
        finally
        {
            ado.BeforeCommand = null;
            reader?.Dispose();
        }
        Assert.Equal(0L, await ado.ExecuteScalarAsync("SELECT COUNT(*) FROM native_values"));
    }

    /// <summary>同一参数跨行切换运行时类型、空值及 BLOB，逐行读回全部记录以检出旧值或类型缓存污染。</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public async Task MixedRuntimeValuesKeepEveryRow(int operation)
    {
        List<string>? expected = null;
        foreach (var driver in new[] { true, false })
        {
            var provider = new SqliteProvider();
            await using var ado = new SqliteComparisonAdo(provider, driver);
            await CreateTable(ado);
            var values = new object?[]
            {
                "中文\0tail", 123, DateTime.MaxValue, 1.23456789m, null, Array.Empty<byte>(),
                new Memory<byte>([0, 255]), Guid.Parse("abcdefff-1234-5678-90ab-cdef01234567"), TimeOnly.MaxValue,
                DBNull.Value, SqliteNativeProbeEnum.Maximum, double.PositiveInfinity, "bad\uD800tail", long.MinValue,
                new ReadOnlyMemory<byte>([1, 2, 3]), false
            };
            var rows = Enumerable.Range(0, values.Length).Select(index => new SqliteNativeProbeRow { Id = index + 1, Value = "before" }).ToArray();
            if (operation % 3 != 0) await provider.CreateInsertable(ado, rows).ExecuteAsync();
            for (var index = 0; index < rows.Length; index++) rows[index].Value = values[index];
            Assert.Equal(BatchSize, await ExecuteWrite(ado, provider, operation, rows));
            var stored = new List<string>();
            await using var reader = await ado.ExecuteReaderAsync("SELECT Id,typeof(Value),hex(CAST(Value AS BLOB)) FROM native_values ORDER BY Id");
            while (await reader.ReadAsync()) stored.Add($"{reader.GetInt64(0)}|{reader.GetString(1)}|{reader.GetString(2)}");
            Assert.Equal(BatchSize, stored.Count);
            if (expected == null) expected = stored;
            else Assert.Equal(expected, stored);
        }
    }

    /// <summary>同一参数逐行改变存储类型、截断长度并重置类型时，六个入口必须读取当行元数据，不能沿用上一行的绑定形式。</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public async Task PerRowStorageMetadataMatchesDriver(int operation)
    {
        (object Value, SqliteType? Type, int Size)[] cases =
        [
            (DateTime.MaxValue, SqliteType.Real, -1), (DateTime.MaxValue, null, 10),
            (Guid.Parse("abcdefff-1234-5678-90ab-cdef01234567"), SqliteType.Blob, -1), (Guid.Empty, null, 0),
            ('中', SqliteType.Integer, -1), ('中', null, 0),
            (TimeSpan.FromTicks(123456789), SqliteType.Real, -1), (TimeSpan.MaxValue, null, 4)
        ];
        List<string>? expected = null;
        foreach (var driver in new[] { true, false })
        {
            var provider = new SqliteProvider();
            await using var ado = new SqliteComparisonAdo(provider, driver);
            await CreateTable(ado);
            var rows = Enumerable.Range(1, BatchSize).Select(index => new SqliteNativeProbeRow { Id = index, Value = "before" }).ToArray();
            if (operation % 3 != 0) await provider.CreateInsertable(ado, rows).ExecuteAsync();
            for (var index = 0; index < rows.Length; index++) rows[index].Value = cases[index % cases.Length].Value;
            var calls = 0;
            ado.BeforeCommand = command =>
            {
                Assert.Equal(driver, command.Parameters[0].GetType() == typeof(SqliteParameter));
                var parameter = command.Parameters.Cast<SqliteParameter>().Single(item => item.ParameterName.StartsWith("@Value", StringComparison.Ordinal));
                var current = cases[calls++ % cases.Length];
                if (current.Type is { } type) parameter.SqliteType = type;
                else parameter.ResetDbType();
                parameter.Size = current.Size;
            };
            Assert.Equal(BatchSize, await ExecuteWrite(ado, provider, operation, rows));
            ado.BeforeCommand = null;
            Assert.Equal(BatchSize, calls);
            var stored = new List<string>();
            await using var reader = await ado.ExecuteReaderAsync("SELECT Id,typeof(Value),hex(CAST(Value AS BLOB)) FROM native_values ORDER BY Id");
            while (await reader.ReadAsync()) stored.Add($"{reader.GetInt64(0)}|{reader.GetString(1)}|{reader.GetString(2)}");
            if (expected == null) expected = stored;
            else Assert.Equal(expected, stored);
        }
    }

    /// <summary>外部回滚后重新 BEGIN 仍不能清除驱动的事务失效标记，逐行校验必须拒绝旧事务。</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ExternalRollbackAndBeginCannotReviveTransaction(bool driver)
    {
        var provider = new SqliteProvider();
        await using var ado = new SqliteComparisonAdo(provider, driver);
        await CreateTable(ado);
        var calls = 0;
        ado.AfterCommand = command =>
        {
            if (++calls != 1) return;
            using var reset = new SqliteCommand("ROLLBACK; BEGIN IMMEDIATE;", (SqliteConnection)command.Connection!, (SqliteTransaction)command.Transaction!);
            reset.ExecuteNonQuery();
        };
        var rows = Enumerable.Range(1, BatchSize).Select(index => new SqliteNativeProbeRow { Id = index, Value = "rolled back" }).ToArray();
        try
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() => provider.CreateInsertable(ado, rows).ExecuteAsync());
            Assert.Equal(1, calls);
            Assert.Null(ado.Transaction);
        }
        finally
        {
            ado.AfterCommand = null;
            await ado.ExecuteNonQueryAsync("ROLLBACK");
        }
        Assert.Equal(0L, await ado.ExecuteScalarAsync("SELECT COUNT(*) FROM native_values"));
    }

    /// <summary>复用命令切换连接时必须释放前一连接的原生语句，并在切回后重新建立绑定计划。</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CommandConnectionSwitchReleasesNativeStatement(bool driver)
    {
        var provider = new SqliteProvider();
        await using var ado = new SqliteComparisonAdo(provider, driver);
        await CreateTable(ado);
        using var other = new SqliteConnection("Data Source=:memory:;Pooling=False");
        other.Open();
        using (var setup = new SqliteCommand("CREATE TABLE native_values(Id INTEGER PRIMARY KEY, Value)", other)) setup.ExecuteNonQuery();
        var calls = 0;
        ado.AfterCommand = command =>
        {
            if (++calls != 1) return;
            var originalConnection = command.Connection;
            var originalTransaction = command.Transaction;
            command.Connection = other;
            command.Transaction = null;
            Assert.Equal(1, command.ExecuteNonQuery());
            command.Connection = originalConnection;
            command.Transaction = originalTransaction;
            Assert.Equal(0, StatementCount(other));
        };
        var rows = Enumerable.Range(1, BatchSize).Select(index => new SqliteNativeProbeRow { Id = index, Value = index }).ToArray();
        Assert.Equal(BatchSize, await provider.CreateInsertable(ado, rows).ExecuteAsync());
        ado.AfterCommand = null;
        Assert.Equal((long)BatchSize, await ado.ExecuteScalarAsync("SELECT COUNT(*) FROM native_values"));
        using var count = new SqliteCommand("SELECT COUNT(*) FROM native_values", other);
        Assert.Equal(1L, count.ExecuteScalar());
    }

    /// <summary>连接关闭由驱动登记直接释放仍在作用域内的命令，自有原生语句不能继续占用数据库文件。</summary>
    [Theory]
    [InlineData(0, false)]
    [InlineData(1, false)]
    [InlineData(2, false)]
    [InlineData(3, false)]
    [InlineData(4, false)]
    [InlineData(5, false)]
    [InlineData(0, true)]
    [InlineData(1, true)]
    [InlineData(2, true)]
    [InlineData(3, true)]
    [InlineData(4, true)]
    [InlineData(5, true)]
    public async Task ConnectionCloseFinalizesCommandBeforeFileRelease(int operation, bool driver)
    {
        var file = Path.Combine(Path.GetTempPath(), $"native-close-{Guid.NewGuid():N}.db");
        var provider = new SqliteProvider();
        try
        {
            await using var ado = new SqliteComparisonAdo(provider, driver, $"Data Source={file};Pooling=False");
            await CreateTable(ado);
            var rows = Enumerable.Range(1, BatchSize).Select(index => new SqliteNativeProbeRow { Id = index, Value = index }).ToArray();
            if (operation % 3 != 0) await provider.CreateInsertable(ado, rows).ExecuteAsync();
            var cleanupFailures = new List<TransactionCompletionFailure>();
            ado.Aop.OnTransactionCompletionError = cleanupFailures.Add;
            var calls = 0;
            ado.AfterCommand = command =>
            {
                if (++calls != 1) return;
                command.Connection!.Close();
                File.Delete(file);
                Assert.False(File.Exists(file));
                throw new OperationCanceledException("The connection was closed by the caller.");
            };
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => ExecuteWrite(ado, provider, operation, rows));
            Assert.Equal(1, calls);
            Assert.Null(ado.Transaction);
            var cleanupFailure = Assert.Single(cleanupFailures);
            Assert.IsType<InvalidOperationException>(cleanupFailure.Exception);
            Assert.False(cleanupFailure.Outcome.OutcomeKnown);
        }
        finally
        {
            foreach (var suffix in new[] { "", "-wal", "-shm", "-journal" }) File.Delete(file + suffix);
        }
    }

    /// <summary>只使用公开 ORM 和驱动读回接口，返回可比较的类型与原始存储文本。</summary>
    private static async Task<string> StoreAndRead(bool driver, int operation, object? value, SqliteType? sqliteType, int? size)
    {
        var provider = new SqliteProvider();
        await using var ado = new SqliteComparisonAdo(provider, driver);
        await CreateTable(ado);
        var rows = Enumerable.Range(1, BatchSize).Select(index => new SqliteNativeProbeRow { Id = index, Value = value }).ToArray();
        if (operation % 3 != 0) await provider.CreateInsertable(ado, rows).ExecuteAsync();
        ado.BeforeCommand = command =>
        {
            Assert.Equal(driver, command.Parameters[0].GetType() == typeof(SqliteParameter));
            var parameter = command.Parameters.Cast<SqliteParameter>().Single(item => item.ParameterName.StartsWith("@Value", StringComparison.Ordinal));
            if (sqliteType.HasValue) parameter.SqliteType = sqliteType.Value;
            if (size.HasValue) parameter.Size = size.Value;
        };
        var affected = await ExecuteWrite(ado, provider, operation, rows);
        ado.BeforeCommand = null;
        Assert.Equal(BatchSize, affected);
        await using var reader = await ado.ExecuteReaderAsync("SELECT typeof(Value), hex(CAST(Value AS BLOB)), quote(Value) FROM native_values WHERE Id=1");
        Assert.True(await reader.ReadAsync());
        return $"{reader.GetString(0)}|{reader.GetString(1)}|{reader.GetString(2)}";
    }

    /// <summary>分别调用六个实际公开入口，不能用普通写入通过推定 Bulk 也已经覆盖。</summary>
    private static Task<int> ExecuteWrite(AdoProvider ado, IDbProvider provider, int operation, SqliteNativeProbeRow[] rows, CancellationToken cancellationToken = default) => operation switch
    {
        0 => provider.CreateInsertable(ado, rows).ExecuteAsync(cancellationToken),
        1 => provider.CreateUpdatable(ado, rows).ExecuteAsync(cancellationToken),
        2 => provider.CreateSavable(ado, rows).ExecuteAsync(cancellationToken),
        3 => provider.CreateBulkCopy<SqliteNativeProbeRow>(ado).BulkInsertAsync(rows, cancellationToken),
        4 => provider.CreateBulkCopy<SqliteNativeProbeRow>(ado).BulkUpdateAsync(rows, cancellationToken),
        5 => provider.CreateBulkCopy<SqliteNativeProbeRow>(ado).BulkMergeAsync(rows, cancellationToken),
        _ => throw new ArgumentOutOfRangeException(nameof(operation))
    };

    /// <summary>SQLite 值列不指定亲和性，使类型与字节差异保持可观察。</summary>
    private static Task<int> CreateTable(AdoProvider ado) => ado.ExecuteNonQueryAsync("CREATE TABLE native_values(Id INTEGER PRIMARY KEY, Value)");

    /// <summary>只读原生连接的活动语句链表，不持有、修改或释放其借用句柄。</summary>
    private static int StatementCount(SqliteConnection connection)
    {
        var count = 0;
        sqlite3_stmt? statement = null;
        while ((statement = raw.sqlite3_next_stmt(connection.Handle, statement)) != null && !statement.IsInvalid) count++;
        return count;
    }
}
