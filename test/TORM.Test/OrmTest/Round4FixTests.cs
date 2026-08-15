using System.Collections;
using System.Data;
using System.Data.Common;
using System.Diagnostics.CodeAnalysis;

using Xunit;

using DatabaseType = TORM.DatabaseType;

namespace ThingsGatewayRuntime.Test.OrmTest;

public class Round4FixTests : OrmTestBase
{
    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Savable_SplitAsync_CompositePrimaryKey_RequiresFullTupleMatch(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestOrder>();
            await db.Insertable(new TestOrder { OrderId = 1, ProductId = 2, OrderName = "existing", Amount = 10 }).ExecuteAsync();

            var entities = new List<TestOrder>
            {
                new() { OrderId = 1, ProductId = 3, OrderName = "new", Amount = 20 }
            };

            var (toInsert, toUpdate) = await db.Savable(entities).SplitAsync();

            Assert.Single(toInsert);
            Assert.Empty(toUpdate);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "test_order");
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Savable_WhereColumns_SubsetOfCompositeUniqueIndex_FallsBackToLegacy(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<CompositeUniqueSavableEntity>();

            var affected = await db.Savable(new CompositeUniqueSavableEntity
            {
                Id = 1,
                TenantId = 10,
                Code = "A",
                Name = "inserted"
            }).WhereColumns(nameof(CompositeUniqueSavableEntity.Code)).ExecuteAsync();
            var count = await db.Queryable<CompositeUniqueSavableEntity>().CountAsync();

            Assert.Equal(1, affected);
            Assert.Equal(1, count);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "test_composite_unique_savable");
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Crud_DefaultExecution_UsesParameterizedSql(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();
            var logs = new List<(string Sql, DbParameter[]? Parameters)>();
            db.Aop.OnLogExecuting = (sql, parameters) => logs.Add((sql, parameters));

            await db.Insertable(new TestUser { Id = 1, Name = "ParamName", Age = 20, CreateTime = DateTime.UtcNow }).ExecuteAsync();
            _ = await db.Queryable<TestUser>().Where(x => x.Name == "ParamName").ToListAsync();
            await db.Updatable<TestUser>()
                .SetColumns(x => new TestUser { Name = "UpdatedName" })
                .Where(x => x.Id == 1)
                .ExecuteAsync();
            await db.Deletable<TestUser>().Where(x => x.Name == "UpdatedName").ExecuteAsync();

            Assert.Contains(logs, x => x.Sql.Contains("INSERT", StringComparison.OrdinalIgnoreCase) && x.Parameters?.Length > 0 && !x.Sql.Contains("'ParamName'"));
            Assert.Contains(logs, x => x.Sql.Contains("SELECT", StringComparison.OrdinalIgnoreCase) && x.Parameters?.Length > 0 && !x.Sql.Contains("'ParamName'"));
            Assert.Contains(logs, x => x.Sql.Contains("UPDATE", StringComparison.OrdinalIgnoreCase) && x.Parameters?.Length > 0 && !x.Sql.Contains("'UpdatedName'"));
            Assert.Contains(logs, x => x.Sql.Contains("DELETE", StringComparison.OrdinalIgnoreCase) && x.Parameters?.Length > 0 && !x.Sql.Contains("'UpdatedName'"));
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "test_user");
        }
    }

    [Fact]
    public async Task ExecuteReaderAsync_DisposingReader_DisposesCommand()
    {
        var provider = new FakeReaderDbProvider();
        var ado = new AdoProvider(new ConnectionConfig
        {
            DatabaseType = DatabaseType.Sqlite,
            ConnectionString = "fake"
        }, provider);

        var reader = await ado.ExecuteReaderAsync("SELECT 1");
        Assert.False(provider.LastCommand!.IsDisposed);

        await reader.DisposeAsync();

        Assert.True(provider.LastCommand.IsDisposed);
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task RowCountSplit_Insert_DoesNotExceedMaxRowCount(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 15)
                .Select(i => new RowCountLogEntity { Id = i, Message = $"Message_{i}", CreateTime = DateTime.UtcNow })
                .ToList();

            var affected = await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            Assert.Equal(15, affected);
            Assert.Equal(10, await CountTableAsync(db, "row_count_log_1"));
            Assert.Equal(5, await CountTableAsync(db, "row_count_log_2"));
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "row_count_log_1", "row_count_log_2");
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task RowCountSplit_BulkInsert_DoesNotExceedMaxRowCount(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 25)
                .Select(i => new RowCountLogEntity { Id = i, Message = $"Bulk_{i}", CreateTime = DateTime.UtcNow })
                .ToList();

            var affected = await db.BulkCopy<RowCountLogEntity>().SplitTable().BulkInsertAsync(entities);

            Assert.Equal(25, affected);
            Assert.Equal(10, await CountTableAsync(db, "row_count_log_1"));
            Assert.Equal(10, await CountTableAsync(db, "row_count_log_2"));
            Assert.Equal(5, await CountTableAsync(db, "row_count_log_3"));
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "row_count_log_1", "row_count_log_2", "row_count_log_3");
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task HybridSplit_QueryWithoutTimeRange_ReturnsExistingTables(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = new List<HybridSplitLogEntity>
            {
                new() { Id = 1, Message = "Jan", CreateTime = new DateTime(2024, 1, 15) },
                new() { Id = 2, Message = "Feb", CreateTime = new DateTime(2024, 2, 15) },
                new() { Id = 3, Message = "Mar", CreateTime = new DateTime(2024, 3, 15) }
            };

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var count = await db.Queryable<HybridSplitLogEntity>().Split().CountAsync();

            Assert.Equal(3, count);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "hybrid_log_202401_1", "hybrid_log_202402_1", "hybrid_log_202403_1");
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task SplitTable_QueryWithoutTimeRange_IgnoresTablesWithOverlappingPrefix(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.Insertable(new SplitLogEntity
            {
                Id = 1,
                Message = "month",
                CreateTime = new DateTime(2024, 1, 15)
            }).SplitTable().ExecuteAsync();
            await db.Insertable(new SplitLogWeekEntity
            {
                Id = 1,
                Data = "week",
                EventTime = new DateTime(2024, 1, 1)
            }).SplitTable().ExecuteAsync();

            var count = await db.Queryable<SplitLogEntity>().Split().CountAsync();

            Assert.Equal(1, count);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "split_log_202401", "split_log_week_20240101");
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Queryable_AnyAsync_UsesExistsStyleLimitQuery(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();
            await db.Insertable(new TestUser { Id = 1, Name = "AnyName", Age = 20, CreateTime = DateTime.UtcNow }).ExecuteAsync();

            string? anySql = null;
            db.Aop.OnLogExecuting = (sql, _) =>
            {
                if (sql.Contains("SELECT 1", StringComparison.OrdinalIgnoreCase) ||
                    sql.Contains("SELECT TOP 1 1", StringComparison.OrdinalIgnoreCase))
                {
                    anySql = sql;
                }
            };

            var exists = await db.Queryable<TestUser>().Where(x => x.Name == "AnyName").AnyAsync();

            Assert.True(exists);
            Assert.NotNull(anySql);
            Assert.DoesNotContain("COUNT", anySql, StringComparison.OrdinalIgnoreCase);
            if (dbType == DatabaseType.SqlServer)
                Assert.Contains("TOP 1", anySql, StringComparison.OrdinalIgnoreCase);
            else
                Assert.Contains("LIMIT 1", anySql, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "test_user");
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Queryable_FirstAsync_DoesNotMutateTakeState(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();
            await db.InsertableRange(CreateTestUsers()).ExecuteAsync();

            var query = db.Queryable<TestUser>().OrderBy(x => x.Id);
            var first = await query.FirstAsync();
            var all = await query.ToListAsync();

            Assert.NotNull(first);
            Assert.Equal(3, all.Count);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "test_user");
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task ProjectedQueryable_FirstAsync_DoesNotMutateTakeState(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();
            await db.InsertableRange(CreateTestUsers()).ExecuteAsync();

            var query = db.Queryable<TestUser>().OrderBy(x => x.Id).Select<int>(nameof(TestUser.Id));
            var first = await query.FirstAsync();
            var all = await query.ToListAsync();

            Assert.Equal(1, first);
            Assert.Equal(3, all.Count);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "test_user");
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task ProjectedQueryable_TakeZero_ReturnsEmptyWithoutExecutingSql(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();
            await db.InsertableRange(CreateTestUsers()).ExecuteAsync();

            var executed = false;
            db.Aop.OnLogExecuting = (_, _) => executed = true;

            var result = await db.Queryable<TestUser>()
                .Select<int>(nameof(TestUser.Id))
                .Take(0)
                .ToListAsync();

            Assert.Empty(result);
            Assert.False(executed);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "test_user");
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Updatable_EmptyUpdateColumns_ReturnsNoSqlAndExecutesZeroRows(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();
            await db.Insertable(new TestUser { Id = 1, Name = "Alice", Age = 20, CreateTime = DateTime.UtcNow }).ExecuteAsync();

            var updatable = db.Updatable(new TestUser { Id = 1, Name = "Changed", Age = 30 }).UpdateColumns();

            Assert.Empty(updatable.ToSqlList());
            var affected = await updatable.ExecuteAsync();
            var user = await db.Queryable<TestUser>().Where(x => x.Id == 1).FirstAsync();

            Assert.Equal(0, affected);
            Assert.Equal("Alice", user!.Name);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "test_user");
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task SplitTable_QueryUpdateDelete_PropagateMissingTableErrors(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            db.RowCountSplitTableService = new MissingTableRowCountSplitTableService("missing_row_count_log_1");

            await Assert.ThrowsAnyAsync<Exception>(() => db.Queryable<RowCountLogEntity>().Split().ToListAsync());
            await Assert.ThrowsAnyAsync<Exception>(() => db.Updatable<RowCountLogEntity>()
                .SetColumns(x => new RowCountLogEntity { Message = "x" })
                .Where("1=1")
                .Split()
                .ExecuteAsync());
            await Assert.ThrowsAnyAsync<Exception>(() => db.Deletable<RowCountLogEntity>()
                .Where("1=1")
                .Split()
                .ExecuteAsync());
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(SqliteOnly))]
    public async Task Sqlite_CreateConnection_StripsWalAndSynchronousKeywords(DatabaseType dbType, string connectionString)
    {
        var path = connectionString.Replace("Data Source=", "", StringComparison.OrdinalIgnoreCase).Trim();
        var walConnectionString = $"Data Source={path};journal mode=WAL;synchronous=NORMAL";
        using var db = await CreateClient(dbType, walConnectionString);
        try
        {
            var connection = await db.Ado.GetOpenedConnectionAsync();
            Assert.Equal(ConnectionState.Open, connection.State);

            await db.DbMaintenance!.CreateDatabaseAsync();
            var journalMode = await db.Ado.ExecuteScalarAsync("PRAGMA journal_mode;");
            Assert.Equal("wal", journalMode?.ToString(), ignoreCase: true);
        }
        finally
        {
            CleanupDbFile(walConnectionString);
        }
    }

    [Fact]
    public void SqlServerBulkCopy_ChunksEntitiesByBatchSize()
    {
        using var db = CreateNoConnectionStringClient(DatabaseType.SqlServer);
        var provider = new TestableSqlServerBulkCopyProvider<TestUser>(db.Ado, db.DbProvider)
        {
            BatchSize = 2
        };

        var chunks = provider.GetChunks(CreateTestUsers()).Select(x => x.Length).ToArray();

        Assert.Equal([2, 1], chunks);
    }

    [Fact]
    public void TDengine_BaseConnection_SyncWrappers_DoNotUseTaskRunWaitResult()
    {
        var repoRoot = FindRepoRoot();
        var source = File.ReadAllText(Path.Combine(repoRoot, "src", "TORM.TaosData", "TaosData", "Driver", "Impl", "WebSocketMethods", "BaseConnection.cs"));

        Assert.DoesNotContain("Task.Run(async () => await AsyncSend", source);
        Assert.DoesNotContain(".Wait(cts.Token)", source);
        Assert.DoesNotContain("task.Result", source);
    }

    private static async Task<int> CountTableAsync(OrmClient db, string tableName)
    {
        var quoted = db.DbProvider.QuoteName(tableName);
        var result = await db.Ado.ExecuteScalarAsync($"SELECT COUNT(*) FROM {quoted}");
        return Convert.ToInt32(result);
    }

    private static string FindRepoRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "TORM.slnx")))
                return directory.FullName;
            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException("Unable to locate TORM repository root");
    }

    [OrmTable(TableName = "test_composite_unique_savable")]
    [OrmIndex("IX_test_composite_unique_savable_tenant_code", nameof(TenantId), OrderByType.Asc, nameof(Code), OrderByType.Asc, true)]
    private class CompositeUniqueSavableEntity
    {
        [OrmColumn(IsPrimaryKey = true)]
        public int Id { get; set; }

        public int TenantId { get; set; }

        [OrmColumn(ColumnDataType = "varchar(100)")]
        public string? Code { get; set; }

        public string? Name { get; set; }
    }

    private sealed class TestableSqlServerBulkCopyProvider<T>(IAdo ado, IDbProvider dbProvider) : SqlServerBulkCopyProvider<T>(ado, dbProvider) where T : class
    {
        public IEnumerable<T[]> GetChunks(IEnumerable<T> entities) => ChunkEntities(entities);
    }

    private sealed class FakeReaderDbProvider : IDbProvider
    {
        public FakeDbCommand? LastCommand { get; private set; }
        public DatabaseType DatabaseType => DatabaseType.Sqlite;
        public string ParameterPrefix => "@";
        public string QuoteLeft => "\"";
        public string QuoteRight => "\"";
        public ISqlBuilder SqlBuilder => throw new NotSupportedException();
        public IDbBind DbBind => throw new NotSupportedException();
        public DbConnection CreateConnection(string connectionString) => new FakeDbConnection(this);
        public DbParameter CreateParameter(string parameterName, object parameterValue) => throw new NotSupportedException();
        public IBulkCopy<T> CreateBulkCopy<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(IAdo ado) where T : class => throw new NotSupportedException();
        public void AdoClean(IAdo ado) { }
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        public void Dispose() { }
        public void SetLastCommand(FakeDbCommand command) => LastCommand = command;
    }

    private sealed class MissingTableRowCountSplitTableService(string tableName) : IRowCountSplitTableService
    {
        public int MaxRowCount => 10;

        public Task<string> GetTableNameAsync(string baseTableName, IAdo ado, CancellationToken cancellationToken = default)
            => Task.FromResult(tableName);

        public Task<IReadOnlyList<string>> GetTableNamesAsync(string baseTableName, IAdo ado, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<string>>([tableName]);

        public void NotifyInserted(string tableName, int count)
        {
        }
    }

    private sealed class FakeDbConnection(FakeReaderDbProvider provider) : DbConnection
    {
        private ConnectionState _state = ConnectionState.Closed;
        public override string ConnectionString { get; set; } = string.Empty;
        public override string Database => "fake";
        public override string DataSource => "fake";
        public override string ServerVersion => "1";
        public override ConnectionState State => _state;
        public override void ChangeDatabase(string databaseName) { }
        public override void Close() => _state = ConnectionState.Closed;
        public override void Open() => _state = ConnectionState.Open;
        public override Task OpenAsync(CancellationToken cancellationToken)
        {
            _state = ConnectionState.Open;
            return Task.CompletedTask;
        }
        protected override DbTransaction BeginDbTransaction(IsolationLevel isolationLevel) => throw new NotSupportedException();
        protected override DbCommand CreateDbCommand()
        {
            var command = new FakeDbCommand(this);
            provider.SetLastCommand(command);
            return command;
        }
    }

    private sealed class FakeDbCommand(DbConnection connection) : DbCommand
    {
        private readonly FakeDbParameterCollection _parameters = new();
        public bool IsDisposed { get; private set; }
        public override string CommandText { get; set; } = string.Empty;
        public override int CommandTimeout { get; set; }
        public override CommandType CommandType { get; set; }
        public override UpdateRowSource UpdatedRowSource { get; set; }
        protected override DbConnection DbConnection { get; set; } = connection;
        protected override DbParameterCollection DbParameterCollection => _parameters;
        protected override DbTransaction? DbTransaction { get; set; }
        public override bool DesignTimeVisible { get; set; }
        public override void Cancel() { }
        public override int ExecuteNonQuery() => 0;
        public override object? ExecuteScalar() => null;
        public override void Prepare() { }
        protected override DbParameter CreateDbParameter() => throw new NotSupportedException();
        protected override DbDataReader ExecuteDbDataReader(CommandBehavior behavior) => new FakeDbDataReader();
        protected override Task<DbDataReader> ExecuteDbDataReaderAsync(CommandBehavior behavior, CancellationToken cancellationToken)
            => Task.FromResult<DbDataReader>(new FakeDbDataReader());
        protected override void Dispose(bool disposing)
        {
            IsDisposed = true;
            base.Dispose(disposing);
        }
    }

    private sealed class FakeDbDataReader : DbDataReader
    {
        private bool _isClosed;
        public override object this[int ordinal] => throw new IndexOutOfRangeException();
        public override object this[string name] => throw new IndexOutOfRangeException();
        public override int Depth => 0;
        public override int FieldCount => 0;
        public override bool HasRows => false;
        public override bool IsClosed => _isClosed;
        public override int RecordsAffected => 0;
        public override bool GetBoolean(int ordinal) => throw new IndexOutOfRangeException();
        public override byte GetByte(int ordinal) => throw new IndexOutOfRangeException();
        public override long GetBytes(int ordinal, long dataOffset, byte[]? buffer, int bufferOffset, int length) => throw new IndexOutOfRangeException();
        public override char GetChar(int ordinal) => throw new IndexOutOfRangeException();
        public override long GetChars(int ordinal, long dataOffset, char[]? buffer, int bufferOffset, int length) => throw new IndexOutOfRangeException();
        public override string GetDataTypeName(int ordinal) => throw new IndexOutOfRangeException();
        public override DateTime GetDateTime(int ordinal) => throw new IndexOutOfRangeException();
        public override decimal GetDecimal(int ordinal) => throw new IndexOutOfRangeException();
        public override double GetDouble(int ordinal) => throw new IndexOutOfRangeException();
        [return: DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicFields | DynamicallyAccessedMemberTypes.PublicProperties)]
        public override Type GetFieldType(int ordinal) => throw new IndexOutOfRangeException();
        public override float GetFloat(int ordinal) => throw new IndexOutOfRangeException();
        public override Guid GetGuid(int ordinal) => throw new IndexOutOfRangeException();
        public override short GetInt16(int ordinal) => throw new IndexOutOfRangeException();
        public override int GetInt32(int ordinal) => throw new IndexOutOfRangeException();
        public override long GetInt64(int ordinal) => throw new IndexOutOfRangeException();
        public override string GetName(int ordinal) => throw new IndexOutOfRangeException();
        public override int GetOrdinal(string name) => throw new IndexOutOfRangeException();
        public override string GetString(int ordinal) => throw new IndexOutOfRangeException();
        public override object GetValue(int ordinal) => throw new IndexOutOfRangeException();
        public override int GetValues(object[] values) => 0;
        public override bool IsDBNull(int ordinal) => throw new IndexOutOfRangeException();
        public override bool NextResult() => false;
        public override bool Read() => false;
        public override IEnumerator GetEnumerator() => Array.Empty<object>().GetEnumerator();
        protected override void Dispose(bool disposing)
        {
            _isClosed = true;
            base.Dispose(disposing);
        }
    }

    private sealed class FakeDbParameterCollection : DbParameterCollection
    {
        private readonly List<DbParameter> _items = [];
        public override int Count => _items.Count;
        public override object SyncRoot => ((ICollection)_items).SyncRoot;
        public override int Add(object value)
        {
            _items.Add((DbParameter)value);
            return _items.Count - 1;
        }
        public override void AddRange(Array values)
        {
            foreach (var value in values)
                Add(value!);
        }
        public override void Clear() => _items.Clear();
        public override bool Contains(object value) => _items.Contains((DbParameter)value);
        public override bool Contains(string value) => _items.Any(x => x.ParameterName == value);
        public override void CopyTo(Array array, int index) => ((ICollection)_items).CopyTo(array, index);
        public override IEnumerator GetEnumerator() => _items.GetEnumerator();
        public override int IndexOf(object value) => _items.IndexOf((DbParameter)value);
        public override int IndexOf(string parameterName) => _items.FindIndex(x => x.ParameterName == parameterName);
        public override void Insert(int index, object value) => _items.Insert(index, (DbParameter)value);
        public override void Remove(object value) => _items.Remove((DbParameter)value);
        public override void RemoveAt(int index) => _items.RemoveAt(index);
        public override void RemoveAt(string parameterName)
        {
            var index = IndexOf(parameterName);
            if (index >= 0)
                RemoveAt(index);
        }
        protected override DbParameter GetParameter(int index) => _items[index];
        protected override DbParameter GetParameter(string parameterName) => _items[IndexOf(parameterName)];
        protected override void SetParameter(int index, DbParameter value) => _items[index] = value;
        protected override void SetParameter(string parameterName, DbParameter value)
        {
            var index = IndexOf(parameterName);
            if (index >= 0)
                _items[index] = value;
            else
                _items.Add(value);
        }
    }
}
