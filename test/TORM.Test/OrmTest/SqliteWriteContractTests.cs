using Microsoft.Data.Sqlite;

using System.Data.Common;

using Xunit;

namespace TGateway.Test.OrmTest;

/// <summary>验证实体写入仍经过 ADO 执行入口，并严格遵守自有及调用方事务的回滚责任。</summary>
public sealed class SqliteWriteContractTests
{
    /// <summary>插入、更新和合并必须经过注入的 ADO 执行器，不能在提供程序内绕过执行拦截。</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public async Task WritesHonorAdoExecutionOverride(int operation)
    {
        var provider = new SqliteProvider();
        using var ado = CreateAdo(provider);
        await CreateTable(ado);
        await ado.ExecuteNonQueryAsync("INSERT INTO write_contract_rows VALUES (1, 'original', 5), (2, 'second', 5)");

        var affected = await ExecuteWrite(ado, provider, operation, useBaseProvider: false);

        Assert.Equal(2, affected);
        Assert.Equal(2, ado.CommandExecutions);
    }

    /// <summary>延迟外键在提交时失败，事务释放后不能再次回滚并覆盖原始数据库异常。</summary>
    [Theory]
    [InlineData(0, false)]
    [InlineData(1, false)]
    [InlineData(2, false)]
    [InlineData(0, true)]
    [InlineData(1, true)]
    [InlineData(2, true)]
    public async Task CommitFailurePreservesConstraintError(int operation, bool useBaseProvider)
    {
        var provider = new SqliteProvider();
        using var ado = CreateAdo(provider);
        await ado.ExecuteNonQueryAsync("""
            PRAGMA foreign_keys=ON;
            CREATE TABLE parent_scores (Id INTEGER PRIMARY KEY);
            INSERT INTO parent_scores VALUES (5);
            CREATE TABLE write_contract_rows (
                Id INTEGER PRIMARY KEY, Name TEXT NOT NULL,
                Score INTEGER NOT NULL REFERENCES parent_scores(Id) DEFERRABLE INITIALLY DEFERRED);
            INSERT INTO write_contract_rows VALUES (1, 'original', 5), (2, 'second', 5);
            """);

        var exception = await Assert.ThrowsAsync<SqliteException>(() =>
            ExecuteWrite(ado, provider, operation, useBaseProvider));

        Assert.Equal(SQLitePCL.raw.SQLITE_CONSTRAINT_FOREIGNKEY, exception.SqliteExtendedErrorCode);
        Assert.Null(ado.Transaction);
        Assert.Equal(0, ado.RollbackCalls);
        Assert.Equal(2L, await ado.ExecuteScalarAsync("SELECT COUNT(*) FROM write_contract_rows"));
        Assert.Equal(2L, await ado.ExecuteScalarAsync("SELECT COUNT(*) FROM write_contract_rows WHERE Score=5"));
        await ado.ExecuteNonQueryAsync("INSERT INTO parent_scores VALUES (10)");
        Assert.Equal(2, await ExecuteWrite(ado, provider, operation, useBaseProvider));
    }

    /// <summary>第二条写入被取消后，自有事务必须使用未取消的令牌回滚；外部事务必须仍交给调用方。</summary>
    [Theory]
    [InlineData(0, false, false)]
    [InlineData(1, false, false)]
    [InlineData(2, false, false)]
    [InlineData(0, true, false)]
    [InlineData(1, true, false)]
    [InlineData(2, true, false)]
    [InlineData(0, false, true)]
    [InlineData(1, false, true)]
    [InlineData(2, false, true)]
    [InlineData(0, true, true)]
    [InlineData(1, true, true)]
    [InlineData(2, true, true)]
    public async Task CancellationRespectsTransactionOwnership(int operation, bool useBaseProvider, bool callerOwnsTransaction)
    {
        var provider = new SqliteProvider();
        using var ado = CreateAdo(provider);
        await CreateTable(ado);
        await ado.ExecuteNonQueryAsync("INSERT INTO write_contract_rows VALUES (1, 'original', 5), (2, 'second', 5)");
        if (callerOwnsTransaction)
            await ado.BeginTransactionAsync();
        var callerTransaction = ado.Transaction;
        using var cancellation = new CancellationTokenSource();
        var writeCount = 0;
        ado.Aop.OnLogExecuting = (sql, _) =>
        {
            if ((sql.StartsWith("INSERT", StringComparison.OrdinalIgnoreCase)
                || sql.StartsWith("UPDATE", StringComparison.OrdinalIgnoreCase)) && ++writeCount == 2)
                cancellation.Cancel();
        };

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            ExecuteWrite(ado, provider, operation, useBaseProvider, cancellation.Token));
        ado.Aop.OnLogExecuting = null;
        Assert.Equal(2, writeCount);
        if (callerOwnsTransaction)
        {
            Assert.Same(callerTransaction, ado.Transaction);
            Assert.Equal(0, ado.RollbackCalls);
            await ado.RollbackTransactionAsync();
        }
        Assert.Equal(1, ado.RollbackCalls);
        Assert.False(ado.RollbackWasCancelled);
        Assert.Null(ado.Transaction);
        Assert.Equal(2L, await ado.ExecuteScalarAsync("SELECT COUNT(*) FROM write_contract_rows"));
        Assert.Equal(2L, await ado.ExecuteScalarAsync("SELECT COUNT(*) FROM write_contract_rows WHERE Score=5"));
        await ado.ExecuteNonQueryAsync("INSERT INTO write_contract_rows VALUES (9, 'after cancellation', 5)");
    }

    /// <summary>批量成功日志逐条保留本行参数；约束失败的日志必须指向失败行，自有事务不能残留部分写入。</summary>
    [Fact]
    public async Task BatchLoggingPreservesRowParametersAndErrors()
    {
        var provider = new SqliteProvider();
        using var ado = CreateAdo(provider);
        await CreateTable(ado);
        var executed = new List<string>();
        var errors = new List<string>();
        ado.Aop.OnLogExecuted = (_, parameters, _) =>
            executed.Add((string)parameters!.Single(parameter => parameter.ParameterName == "@Name").Value!);
        ado.Aop.OnError = (_, parameters, _) =>
            errors.Add((string)parameters!.Single(parameter => parameter.ParameterName == "@Name").Value!);
        await provider.CreateInsertable<WriteRow>(ado,
            [new() { Id = 1, Name = "first" }, new() { Id = 2, Name = "second" }]).ExecuteAsync();
        Assert.Equal(["first", "second"], executed);

        await Assert.ThrowsAsync<SqliteException>(() => provider.CreateInsertable<WriteRow>(ado,
            [new() { Id = 3, Name = "rolled back" }, new() { Id = 1, Name = "conflict" }]).ExecuteAsync());
        Assert.Equal(["conflict"], errors);
        ado.Aop.OnLogExecuted = null;
        ado.Aop.OnError = null;
        Assert.Null(ado.Transaction);
        Assert.Equal(2L, await ado.ExecuteScalarAsync("SELECT COUNT(*) FROM write_contract_rows"));
    }

    /// <summary>固定两条写入并限制通用提供程序批次大小，使取消发生在首条成功之后。</summary>
    private static Task<int> ExecuteWrite(AdoProvider ado, IDbProvider provider, int operation, bool useBaseProvider, CancellationToken cancellationToken = default)
    {
        WriteRow[] rows = operation switch
        {
            0 => [new() { Id = 3, Name = "third", Score = 10 }, new() { Id = 4, Name = "fourth", Score = 10 }],
            1 => [new() { Id = 1, Name = "changed", Score = 10 }, new() { Id = 2, Name = "changed second", Score = 10 }],
            2 => [new() { Id = 1, Name = "changed", Score = 10 }, new() { Id = 3, Name = "third", Score = 10 }],
            _ => throw new ArgumentOutOfRangeException(nameof(operation))
        };
        return operation switch
        {
            0 => (useBaseProvider ? new InsertableProvider<WriteRow>(ado, provider, rows) : provider.CreateInsertable(ado, rows))
                .BatchSize(1).ExecuteAsync(cancellationToken),
            1 => (useBaseProvider ? new UpdatableProvider<WriteRow>(ado, provider, rows) : provider.CreateUpdatable(ado, rows))
                .BatchSize(1).ExecuteAsync(cancellationToken),
            2 => (useBaseProvider ? new SavableProvider<WriteRow>(ado, provider, rows) : provider.CreateSavable(ado, rows))
                .BatchSize(1).ExecuteAsync(cancellationToken),
            _ => throw new ArgumentOutOfRangeException(nameof(operation))
        };
    }

    /// <summary>每个用例独占内存连接和 AOP，避免全局状态或外部数据库依赖。</summary>
    private static TrackingAdo CreateAdo(IDbProvider provider) =>
        new(new ConnectionConfig { DatabaseType = DatabaseType.Sqlite, ConnectionString = "Data Source=:memory:" }, provider);

    /// <summary>真实主键约束用于触发失败并检查事务回滚。</summary>
    private static Task<int> CreateTable(AdoProvider ado) =>
        ado.ExecuteNonQueryAsync("CREATE TABLE write_contract_rows (Id INTEGER PRIMARY KEY, Name TEXT NOT NULL, Score INTEGER NOT NULL)");

    /// <summary>通过现有虚方法记录执行入口和回滚令牌，实际 SQL 仍由标准驱动执行。</summary>
    private sealed class TrackingAdo(ConnectionConfig config, IDbProvider provider) : AdoProvider(config, provider)
    {
        /// <summary>已通过 ADO 命令执行入口的行数。</summary>
        internal int CommandExecutions { get; private set; }
        /// <summary>记录回滚次数以区分写入器和调用方的事务责任。</summary>
        internal int RollbackCalls { get; private set; }
        /// <summary>回滚入口是否收到了已取消的业务令牌。</summary>
        internal bool RollbackWasCancelled { get; private set; }

        /// <summary>记录现有扩展入口被调用后继续执行真实命令。</summary>
        public override Task<int> ExecuteNonQueryAsync(DbCommand? command, DbParameter[]? parameters, CancellationToken cancellationToken = default)
        {
            CommandExecutions++;
            return base.ExecuteNonQueryAsync(command, parameters, cancellationToken);
        }

        /// <summary>在标准回滚前捕获令牌状态，不能靠连接释放隐式回滚掩盖错误令牌。</summary>
        public override Task RollbackTransactionAsync(CancellationToken cancellationToken = default)
        {
            RollbackCalls++;
            RollbackWasCancelled = cancellationToken.IsCancellationRequested;
            return base.RollbackTransactionAsync(cancellationToken);
        }
    }

    /// <summary>用固定主键与可核对的分数区分原数据、部分成功和完整回滚。</summary>
    [OrmTable("write_contract_rows")]
    public sealed class WriteRow
    {
        /// <summary>用于更新匹配和主键冲突。</summary>
        [OrmColumn(IsPrimaryKey = true)]
        public int Id { get; set; }
        /// <summary>用于核对每行日志中的参数值。</summary>
        public string Name { get; set; } = string.Empty;
        /// <summary>原值为五、变更值为十，以检测部分写入。</summary>
        public int Score { get; set; } = 5;
    }
}
