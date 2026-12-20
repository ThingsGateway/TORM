using System.Data.Common;

using Xunit;

namespace TGateway.Test.OrmTest;

/// <summary>通过真实 SQLite 执行迁移自业务层的动态类型、目录、集合和快照能力。</summary>
public sealed class SqliteQueryServicesTests
{
    /// <summary>原始列查询复用方言转义，百分号、下划线及反斜杠组合只匹配真实文本。</summary>
    [Fact]
    public async Task LikeFilteringPreservesLiteralWildcards()
    {
        using var db = CreateClient();
        await db.Ado.ExecuteNonQueryAsync(@"CREATE TABLE samples(value TEXT NOT NULL); INSERT INTO samples VALUES('%_\[!'), ('expanded'), ('%X\[!'), ('prefix%_\[!suffix');");
        var sql = db.DbProvider.SqlBuilder;
        var result = await db.Ado.QueryRowsAsync("SELECT value FROM samples WHERE value LIKE @pattern" + sql.LikeEscapeClause + " ORDER BY value", 4,
            [db.Ado.CreateParameter("@pattern", $"%{sql.EscapeLikePattern(@"%_\[!")}%")]);
        Assert.Equal(new object?[] { @"%_\[!", @"prefix%_\[!suffix" }, result.Rows.Select(row => row[0]));
    }

    /// <summary>值集合保留来源与变量的配对关系，空列表不会匹配任何记录。</summary>
    [Fact]
    public async Task JsonValueSetsPreserveTupleIdentityAndEmptySet()
    {
        using var db = CreateClient();
        var sql = db.DbProvider.SqlBuilder;
        var source = "WITH items(source, variable) AS (VALUES(1, 'a'), (1, 'b'), (2, 'a'), (2, 'b')) ";
        var pairs = await db.Ado.QueryRowsAsync(source + $"SELECT source, variable FROM items WHERE (source, variable) IN ({sql.BuildJsonValueSetSql("@keys", 2)}) ORDER BY source", 5,
            [db.Ado.CreateParameter("@keys", "[[1,\"a\"],[2,\"b\"]]")]);
        Assert.Collection(pairs.Rows, row => Assert.Equal(new object?[] { 1L, "a" }, row), row => Assert.Equal(new object?[] { 2L, "b" }, row));
        var empty = await db.Ado.QueryRowsAsync(source + $"SELECT source FROM items WHERE variable IN ({sql.BuildJsonValueSetSql("@keys")})", 5,
            [db.Ado.CreateParameter("@keys", "[]")]);
        Assert.Empty(empty.Rows);
        var nullMatch = await db.Ado.ExecuteScalarAsync("SELECT " + sql.GetNullSafeEqualityExpression("NULL", "@version"), [db.Ado.CreateParameter("@version", null)]);
        Assert.Equal(1L, nullMatch);
        Assert.Throws<ArgumentOutOfRangeException>(() => sql.BuildJsonValueSetSql("@keys", 0));
    }

    /// <summary>目录转义特殊名称，分别控制每表及总列数，同时保留表和视图分类。</summary>
    [Fact]
    public async Task MetadataHonorsObjectAndPerTableBudgets()
    {
        using var db = CreateClient();
        await db.Ado.ExecuteNonQueryAsync("CREATE TABLE \"pump'one\"(id INTEGER NOT NULL, reading REAL, note TEXT); CREATE TABLE pump_two(id INTEGER, reading REAL); CREATE VIEW pump_view AS SELECT id FROM pump_two; CREATE TABLE typed(active BOOLEAN, total DECIMAL(20, 4), day DATE, time TIMESTAMP, payload BLOB);");
        var maintenance = db.DbMaintenance!;
        var objects = await maintenance.GetObjectMetadataAsync("pump", 2);
        Assert.Equal(2, objects.Rows.Count);
        Assert.Equal("pump'one", objects.Rows[0][1]);
        var view = await maintenance.GetObjectMetadataAsync("view", 2);
        Assert.Equal("view", Assert.Single(view.Rows)[2]);
        var columns = await maintenance.GetColumnMetadataAsync([(null, "pump'one"), (null, "pump_two")], 3, maxRowsPerTable: 2);
        Assert.Equal(new object?[] { "id", "reading", "id" }, columns.Rows.Select(row => row[2]));
        Assert.Equal(new object?[] { "pump'one", "pump'one", "pump_two" }, columns.Rows.Select(row => row[1]));
        Assert.Equal("NO", columns.Rows[0][4]);
        Assert.Equal("YES", columns.Rows[1][4]);
        Assert.Empty((await maintenance.GetColumnMetadataAsync([], 3)).Rows);
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => maintenance.GetObjectMetadataAsync(null, 0));
        var typed = await maintenance.GetColumnMetadataAsync([(null, "typed")], 6);
        Assert.Equal(new[] { typeof(bool), typeof(decimal), typeof(DateTime), typeof(DateTime), typeof(byte[]) },
            typed.Rows.Select(row => db.DbProvider.DbBind.GetClrType((string)row[3]!)));
    }

    /// <summary>空查询区分无声明列与真正 BLOB，声明时间列和无类型数值比较保持原有语义。</summary>
    [Fact]
    public async Task DynamicColumnsAndComparisonKeepSqliteSemantics()
    {
        using var db = CreateClient();
        await db.Ado.ExecuteNonQueryAsync("CREATE TABLE readings(untyped, payload BLOB, moment TIMESTAMP); INSERT INTO readings VALUES(8.25, X'0102', '2026-12-03T00:00:00Z');");
        await using var command = (await db.Ado.GetOpenedConnectionAsync()).CreateCommand();
        command.CommandText = "SELECT untyped, payload, moment FROM readings WHERE 1=0";
        var reader = await command.ExecuteReaderAsync();
        await using (reader)
        {
            var schema = reader.GetColumnSchema();
            var untyped = await db.DbProvider.DbBind.GetUntypedResultColumnsAsync(reader, schema, db.Ado.DbConnection!, 30, CancellationToken.None);
            Assert.Equal([0], untyped);
            Assert.Equal(typeof(DateTime), db.DbProvider.DbBind.GetResultFieldType(reader, 2, schema[2]));
        }
        var comparison = db.DbProvider.DbBind.ConvertComparisonValue(8.2m);
        Assert.IsType<double>(comparison);
        Assert.Equal(1L, await db.Ado.ExecuteScalarAsync("SELECT COUNT(*) FROM readings WHERE untyped > @value", [db.Ado.CreateParameter("@value", comparison)]));
        var result = await db.Ado.QueryRowsAsync("SELECT untyped FROM readings UNION ALL SELECT NULL", 1);
        Assert.Equal(8.25, Assert.Single(result.Rows)[0]);
        Assert.Equal(1L, await db.Ado.ExecuteScalarAsync("SELECT 1"));
    }

    /// <summary>同一提供程序交替识别分表与打开数据库时，路径、日志模式和同步设置均取自各自的原串。</summary>
    [Fact]
    public async Task ConnectionOptionsStayWithTheirOriginalDatabase()
    {
        var root = Directory.CreateTempSubdirectory("torm-options-");
        var path = Path.Combine(root.FullName, "nested", "logs;one.db");
        var connection = $"Filename=\"{path}\";Pooling=False;JoUrNaL MoDe=WAL;Synchro nous=NORMAL";
        const string memory = "Data Source=:memory:;Pooling=False;Journal Mode=MEMORY;Synchronous=FULL";
        try
        {
            using var db = CreateClient(connection);
            var maintenance = Assert.IsType<SqliteDbMaintenance>(db.DbMaintenance);
            var identity = db.DbProvider.GetSplitTableStorageIdentity(connection);
            Assert.NotNull(identity);
            Assert.Null(db.DbProvider.GetSplitTableStorageIdentity(memory));
            Assert.Equal("WAL", maintenance.JournalMode);
            Assert.Equal("NORMAL", maintenance.Synchronous);
            using (var other = db.DbProvider.CreateConnection(memory))
                Assert.Equal(":memory:", other.DataSource);

            await maintenance.CreateDatabaseAsync();
            Assert.True(File.Exists(path));
            Assert.Equal("wal", await db.Ado.ExecuteScalarAsync("PRAGMA journal_mode"));
            Assert.Equal(1L, await db.Ado.ExecuteScalarAsync("PRAGMA synchronous"));
            Assert.Equal(identity, db.DbProvider.GetSplitTableStorageIdentity(connection));
        }
        finally
        {
            root.Delete(true);
        }
    }

    /// <summary>校验不占用池；改写别名连接串保留 WAL，快照包含实际写入且不覆盖已存在文件。</summary>
    [Fact]
    public async Task ConnectionRewriteAndBackupPreserveWalAndReleasePool()
    {
        var root = Directory.CreateTempSubdirectory("torm-query-services-");
        var source = Path.Combine(root.FullName, "source.db");
        var snapshot = Path.Combine(root.FullName, "snapshot'one.db");
        var connection = SqliteDbMaintenance.WithDataSource("Filename=old.db;Data Source=older.db;Journal Mode=WAL;Synchronous=NORMAL;Pooling=True", source);
        try
        {
            Assert.Equal(source, SqliteDbMaintenance.GetDataSource(connection));
            using (IDbProvider provider = new SqliteProvider()) provider.ValidateConnectionString(connection);
            await SqliteProvider.WaitForPoolReleaseAsync(connection).WaitAsync(TimeSpan.FromSeconds(5));
            Assert.False(File.Exists(source));
            using (var db = CreateClient(connection))
            {
                await db.DbMaintenance!.CreateDatabaseAsync();
                await db.Ado.ExecuteNonQueryAsync("CREATE TABLE evidence(id INTEGER); INSERT INTO evidence VALUES(7);");
                Assert.Equal("wal", await db.Ado.ExecuteScalarAsync("PRAGMA journal_mode"));
                await db.DbMaintenance.BackupDatabaseAsync(snapshot);
                Assert.Equal(7L, await db.Ado.ExecuteScalarAsync("SELECT id FROM evidence"));
                await Assert.ThrowsAnyAsync<Exception>(() => db.DbMaintenance.BackupDatabaseAsync(snapshot));
            }
            await SqliteProvider.WaitForPoolReleaseAsync(connection).WaitAsync(TimeSpan.FromSeconds(5));
            using (var backup = CreateClient(SqliteDbMaintenance.WithDataSource("Data Source=unused;Pooling=False", snapshot)))
                Assert.Equal(7L, await backup.Ado.ExecuteScalarAsync("SELECT id FROM evidence"));
        }
        finally
        {
            root.Delete(true);
        }
    }

    /// <summary>每个测试独占数据库，磁盘场景由调用方显式提供文件路径。</summary>
    private static OrmClient CreateClient(string connection = "Data Source=:memory:")
        => new(new ConnectionConfig { DatabaseType = DatabaseType.Sqlite, ConnectionString = connection });
}
