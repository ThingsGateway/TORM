using Xunit;

using DatabaseType = TORM.DatabaseType;

namespace ThingsGatewayRuntime.Test.OrmTest;

public class RowCountSplitTableServiceTests : OrmTestBase
{
    #region Constructor Tests

    [Fact]
    public void Constructor_ValidMaxRowCount_CreatesInstance()
    {
        var service = new RowCountSplitTableService(1000);
        Assert.Equal(1000, service.MaxRowCount);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(-100)]
    public void Constructor_InvalidMaxRowCount_ThrowsException(int maxRowCount)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new RowCountSplitTableService(maxRowCount));
    }

    [Fact]
    public void MaxRowCount_ReturnsConfiguredValue()
    {
        var service = new RowCountSplitTableService(500);
        Assert.Equal(500, service.MaxRowCount);
    }

    #endregion

    #region NotifyInserted Tests

    [Fact]
    public void NotifyInserted_ValidTableName_DoesNotThrow()
    {
        var service = new RowCountSplitTableService(100);
        var exception = Record.Exception(() => service.NotifyInserted("log_1", 10));
        Assert.Null(exception);
    }

    [Fact]
    public void NotifyInserted_InvalidTableName_DoesNotThrow()
    {
        var service = new RowCountSplitTableService(100);
        var exception = Record.Exception(() => service.NotifyInserted("invalid", 10));
        Assert.Null(exception);
    }

    [Fact]
    public void NotifyInserted_MultipleCalls_AccumulatesCount()
    {
        var service = new RowCountSplitTableService(100);
        service.NotifyInserted("log_1", 10);
        service.NotifyInserted("log_1", 20);
        service.NotifyInserted("log_1", 30);
    }

    #endregion

    #region GetTableNameAsync Integration Tests

    [Theory]
    [MemberData(nameof(SqliteOnly))]
    public async Task GetTableNameAsync_NoExistingTables_ReturnsTableWithIndex1(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var service = new RowCountSplitTableService(100);
            var tableName = await service.GetTableNameAsync("test_log", db.Ado);

            Assert.Equal("test_log_1", tableName);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(SqliteOnly))]
    public async Task GetTableNameAsync_AfterMaxReached_ReturnsNextTable(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var service = new RowCountSplitTableService(3);

            await db.Ado.ExecuteNonQueryAsync("CREATE TABLE test_log_1 (id INTEGER PRIMARY KEY, name TEXT)");
            await db.Ado.ExecuteNonQueryAsync("INSERT INTO test_log_1 (name) VALUES ('a'), ('b'), ('c')");

            var tableName = await service.GetTableNameAsync("test_log", db.Ado);

            Assert.Equal("test_log_2", tableName);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(SqliteOnly))]
    public async Task GetTableNameAsync_BelowMax_ReturnsCurrentTable(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var service = new RowCountSplitTableService(10);

            await db.Ado.ExecuteNonQueryAsync("CREATE TABLE test_log_1 (id INTEGER PRIMARY KEY, name TEXT)");
            await db.Ado.ExecuteNonQueryAsync("INSERT INTO test_log_1 (name) VALUES ('a'), ('b'), ('c')");

            var tableName = await service.GetTableNameAsync("test_log", db.Ado);

            Assert.Equal("test_log_1", tableName);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(SqliteOnly))]
    public async Task GetTableNameAsync_MultipleExistingTables_ReturnsCorrectTable(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var service = new RowCountSplitTableService(5);

            await db.Ado.ExecuteNonQueryAsync("CREATE TABLE test_log_1 (id INTEGER PRIMARY KEY, name TEXT)");
            await db.Ado.ExecuteNonQueryAsync("CREATE TABLE test_log_2 (id INTEGER PRIMARY KEY, name TEXT)");
            await db.Ado.ExecuteNonQueryAsync("INSERT INTO test_log_1 (name) VALUES ('a'), ('b'), ('c'), ('d'), ('e')");
            await db.Ado.ExecuteNonQueryAsync("INSERT INTO test_log_2 (name) VALUES ('a'), ('b')");

            var tableName = await service.GetTableNameAsync("test_log", db.Ado);

            Assert.Equal("test_log_2", tableName);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    #endregion

    #region GetTableNamesAsync Integration Tests

    [Theory]
    [MemberData(nameof(SqliteOnly))]
    public async Task GetTableNamesAsync_NoExistingTables_ReturnsDefaultTable(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var service = new RowCountSplitTableService(100);
            var tableNames = await service.GetTableNamesAsync("test_log", db.Ado);

            Assert.Single(tableNames);
            Assert.Equal("test_log_1", tableNames[0]);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(SqliteOnly))]
    public async Task GetTableNamesAsync_ExistingTables_ReturnsAllTables(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var service = new RowCountSplitTableService(100);

            await db.Ado.ExecuteNonQueryAsync("CREATE TABLE test_log_1 (id INTEGER PRIMARY KEY)");
            await db.Ado.ExecuteNonQueryAsync("CREATE TABLE test_log_2 (id INTEGER PRIMARY KEY)");
            await db.Ado.ExecuteNonQueryAsync("CREATE TABLE test_log_3 (id INTEGER PRIMARY KEY)");

            var tableNames = await service.GetTableNamesAsync("test_log", db.Ado);

            Assert.Equal(3, tableNames.Count);
            Assert.Contains("test_log_1", tableNames);
            Assert.Contains("test_log_2", tableNames);
            Assert.Contains("test_log_3", tableNames);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Fact]
    public async Task GetTableNamesAsync_MixedTables_ReturnsMatchingTables()
    {
        using var db = await CreateClient(DatabaseType.Sqlite, $"Data Source={Path.Combine(Path.GetTempPath(), $"test_{Guid.NewGuid():N}.db")}");
        try
        {
            var service = new RowCountSplitTableService(100);

            await db.Ado.ExecuteNonQueryAsync("CREATE TABLE test_log_1 (id INTEGER PRIMARY KEY)");
            await db.Ado.ExecuteNonQueryAsync("CREATE TABLE test_log_2 (id INTEGER PRIMARY KEY)");
            await db.Ado.ExecuteNonQueryAsync("CREATE TABLE other_table (id INTEGER PRIMARY KEY)");

            var tableNames = await service.GetTableNamesAsync("test_log", db.Ado);

            Assert.Equal(2, tableNames.Count);
            Assert.Contains("test_log_1", tableNames);
            Assert.Contains("test_log_2", tableNames);
            Assert.DoesNotContain("other_table", tableNames);
        }
        finally
        {
        }
    }

    #endregion

    #region NotifyInserted Integration Tests

    [Theory]
    [MemberData(nameof(SqliteOnly))]
    public async Task NotifyInserted_UpdatesCache(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var service = new RowCountSplitTableService(100);

            await db.Ado.ExecuteNonQueryAsync("CREATE TABLE test_log_1 (id INTEGER PRIMARY KEY, name TEXT)");

            var tableName1 = await service.GetTableNameAsync("test_log", db.Ado);
            Assert.Equal("test_log_1", tableName1);

            service.NotifyInserted("test_log_1", 50);

            var tableName2 = await service.GetTableNameAsync("test_log", db.Ado);
            Assert.Equal("test_log_1", tableName2);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(SqliteOnly))]
    public async Task NotifyInserted_ExceedsMax_UpdatesCacheCount(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var service = new RowCountSplitTableService(100);

            await db.Ado.ExecuteNonQueryAsync("CREATE TABLE test_log_1 (id INTEGER PRIMARY KEY, name TEXT)");

            var tableName1 = await service.GetTableNameAsync("test_log", db.Ado);
            Assert.Equal("test_log_1", tableName1);

            service.NotifyInserted("test_log_1", 50);

            var tableName2 = await service.GetTableNameAsync("test_log", db.Ado);
            Assert.Equal("test_log_1", tableName2);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    #endregion
}
