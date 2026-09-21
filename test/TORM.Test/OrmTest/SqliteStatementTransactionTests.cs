using Microsoft.Data.Sqlite;
using Xunit;

namespace ThingsGatewayRuntime.Test.OrmTest;

/// <summary>缩短单行 SQLite 写锁范围后，单语句、批量失败和调用者事务仍保持各自的原子性。</summary>
public sealed class SqliteStatementTransactionTests
{
    /// <summary>单行正常提交，外部事务能够整体撤销；批量中后续行失败时不能留下前面已执行的行。</summary>
    [Fact]
    public async Task SingleRowsCommitAndBatchFailuresRollback()
    {
        using var db = new OrmClient(new ConnectionConfig { DatabaseType = DatabaseType.Sqlite, ConnectionString = "Data Source=:memory:" });
        await db.Ado.ExecuteNonQueryAsync("CREATE TABLE statement_rows (Id INTEGER PRIMARY KEY, Name TEXT NOT NULL UNIQUE, Score INTEGER NOT NULL CHECK(Score >= 0))");
        await db.Insertable(new StatementRow { Id = 1, Name = "one", Score = 1 }).ExecuteAsync();
        await db.Updatable(new StatementRow { Id = 1, Name = "one", Score = 2 }).ExecuteAsync();
        Assert.Equal(2, (await db.Queryable<StatementRow>().FirstAsync())!.Score);

        await db.Ado.BeginTransactionAsync();
        await db.Insertable(new StatementRow { Id = 2, Name = "two", Score = 2 }).ExecuteAsync();
        await db.Updatable(new StatementRow { Id = 1, Name = "one", Score = 10 }).ExecuteAsync();
        await db.Ado.RollbackTransactionAsync();
        Assert.Equal(1, await db.Queryable<StatementRow>().CountAsync());
        Assert.Equal(2, (await db.Queryable<StatementRow>().FirstAsync())!.Score);

        await Assert.ThrowsAsync<SqliteException>(() => db.InsertableRange(new[]
        {
            new StatementRow { Id = 2, Name = "two", Score = 2 },
            new StatementRow { Id = 3, Name = "one", Score = 3 }
        }).ExecuteAsync());
        Assert.Equal(1, await db.Queryable<StatementRow>().CountAsync());
        await db.Insertable(new StatementRow { Id = 2, Name = "two", Score = 2 }).ExecuteAsync();
        await Assert.ThrowsAsync<SqliteException>(() => db.UpdatableRange(new[]
        {
            new StatementRow { Id = 1, Name = "one", Score = 20 },
            new StatementRow { Id = 2, Name = "two", Score = -1 }
        }).ExecuteAsync());
        Assert.All(await db.Queryable<StatementRow>().ToListAsync(), row => Assert.Equal(2, row.Score));
    }

    /// <summary>在执行前已取消的单行写入不能留下记录，也不能改变原值或泄漏事务。</summary>
    [Fact]
    public async Task CancelledSingleRowsLeaveDatabaseUnchanged()
    {
        using var db = new OrmClient(new ConnectionConfig { DatabaseType = DatabaseType.Sqlite, ConnectionString = "Data Source=:memory:" });
        await db.CodeFirst!.InitTableAsync<StatementRow>();
        await db.Insertable(new StatementRow { Id = 1, Name = "original", Score = 5 }).ExecuteAsync();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => db.Insertable(new StatementRow { Id = 2, Name = "cancelled" }).ExecuteAsync(cancellation.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => db.Updatable(new StatementRow { Id = 1, Name = "cancelled", Score = 9 }).ExecuteAsync(cancellation.Token));
        var rows = await db.Queryable<StatementRow>().ToListAsync();
        Assert.Single(rows);
        Assert.Equal("original", rows[0].Name);
        Assert.Equal(5, rows[0].Score);
        Assert.Null(db.Ado.Transaction);
    }

    /// <summary>使用真实主键、唯一约束和检查约束触发数据库级失败。</summary>
    [OrmTable("statement_rows")]
    public sealed class StatementRow
    {
        /// <summary>固定标识使写入结果可以精确核对。</summary>
        [OrmColumn(IsPrimaryKey = true)]
        public int Id { get; set; }
        /// <summary>批量插入中以重名触发唯一约束。</summary>
        public string Name { get; set; } = string.Empty;
        /// <summary>批量更新中以负值触发检查约束。</summary>
        public int Score { get; set; }
    }
}
