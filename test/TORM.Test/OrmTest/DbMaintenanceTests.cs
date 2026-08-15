using Xunit;

using DatabaseType = TORM.DatabaseType;

namespace ThingsGatewayRuntime.Test.OrmTest;

public class DbMaintenanceTests : OrmTestBase
{
    #region TableExistsAsync Tests

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task DbMaintenance_TableExistsAsync_NonExistent_ReturnsFalse(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var exists = await db.DbMaintenance!.TableExistsAsync("non_existent_table_" + Guid.NewGuid().ToString("N"));
            Assert.False(exists);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task DbMaintenance_TableExistsAsync_AfterCreate_ReturnsTrue(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();
            var exists = await db.DbMaintenance!.TableExistsAsync("test_user");
            Assert.True(exists);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    #endregion

    #region GetTableNamesAsync Tests

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task DbMaintenance_GetTableNamesAsync_ReturnsCreatedTables(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();
            await db.CodeFirst!.InitTableAsync<TestOrder>();

            var tables = await db.DbMaintenance!.GetTableNamesAsync();

            Assert.Contains(tables, t => string.Equals(t, "test_user", StringComparison.OrdinalIgnoreCase));
            Assert.Contains(tables, t => string.Equals(t, "test_order", StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    #endregion

    #region GetColumnInfosAsync Tests

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task DbMaintenance_GetColumnInfosAsync_ReturnsColumns(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var columns = await db.DbMaintenance!.GetColumnInfosAsync("test_user");

            Assert.NotEmpty(columns);
            Assert.Contains(columns, c => string.Equals(c.ColumnName, "Id", StringComparison.OrdinalIgnoreCase));
            Assert.Contains(columns, c => string.Equals(c.ColumnName, "user_name", StringComparison.OrdinalIgnoreCase));
            Assert.Contains(columns, c => string.Equals(c.ColumnName, "Age", StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    #endregion

    #region DropTableAsync Tests

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task DbMaintenance_DropTableAsync_RemovesTable(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();
            Assert.True(await db.DbMaintenance!.TableExistsAsync("test_user"));

            await db.DbMaintenance!.DropTableAsync("test_user");
            Assert.False(await db.DbMaintenance!.TableExistsAsync("test_user"));
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task DbMaintenance_DropTableAsync_Generic_RemovesTable(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();
            Assert.True(await db.DbMaintenance!.TableExistsAsync("test_user"));

            await db.DbMaintenance!.DropTableAsync<TestUser>();
            Assert.False(await db.DbMaintenance!.TableExistsAsync("test_user"));
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    #endregion

    #region CreateDatabaseAsync Tests

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task DbMaintenance_CreateDatabaseAsync_DoesNotThrow(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.DbMaintenance!.CreateDatabaseAsync();
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Fact]
    public async Task DbMaintenance_SqliteConnectionStringOptions_AppliesJournalModeAndSynchronous()
    {
        var filePath = Path.Combine(Path.GetTempPath(), $"test_{Guid.NewGuid():N}.db");
        var connectionString = $"Data Source={filePath};Journal Mode=WAL;Synchronous=NORMAL";

        try
        {
            using (var db = new OrmClient(new ConnectionConfig
            {
                DatabaseType = DatabaseType.Sqlite,
                ConnectionString = connectionString
            }))
            {
                var maintenance = Assert.IsType<SqliteDbMaintenance>(db.DbMaintenance);

                Assert.Equal("WAL", maintenance.JournalMode);
                Assert.Equal("NORMAL", maintenance.Synchronous);
                Assert.DoesNotContain("Journal", db.ConnectionConfig.ConnectionString, StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain("Synchronous", db.ConnectionConfig.ConnectionString, StringComparison.OrdinalIgnoreCase);

                await maintenance.CreateDatabaseAsync();

                var journalMode = (await db.Ado.ExecuteScalarAsync("PRAGMA journal_mode;"))?.ToString();
                var synchronous = Convert.ToInt32(await db.Ado.ExecuteScalarAsync("PRAGMA synchronous;"));

                Assert.Equal("wal", journalMode, ignoreCase: true);
                Assert.Equal(1, synchronous);
            }
        }
        finally
        {
            TryDelete(filePath);
            TryDelete($"{filePath}-wal");
            TryDelete($"{filePath}-shm");
        }

        static void TryDelete(string path)
        {
            if (File.Exists(path))
            {
                try
                {
                    File.Delete(path);
                }
                catch
                {
                }
            }
        }
    }

    #endregion

    #region AddColumnAsync Tests

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task DbMaintenance_AddColumnAsync_AddsNewColumn(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var columnsBefore = await db.DbMaintenance!.GetColumnInfosAsync("test_user");
            Assert.DoesNotContain(columnsBefore, c => string.Equals(c.ColumnName, "NewColumn", StringComparison.OrdinalIgnoreCase));

            var dbTypeName = db.DbProvider.DbBind.GetDbTypeName(typeof(string));
            var newColumn = new DbColumnInfo
            {
                ColumnName = "NewColumn",
                DbTypeName = dbTypeName,
                IsNullable = true
            };
            await db.DbMaintenance!.AddColumnAsync("test_user", newColumn);

            var columnsAfter = await db.DbMaintenance!.GetColumnInfosAsync("test_user");
            Assert.Contains(columnsAfter, c => string.Equals(c.ColumnName, "NewColumn", StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    #endregion

    #region TruncateTableAsync Tests

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task DbMaintenance_TruncateTableAsync_ClearsTableData(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            await db.InsertableRange(CreateTestUsers()).ExecuteAsync();
            var countBefore = await db.Queryable<TestUser>().CountAsync();
            Assert.Equal(3, countBefore);

            await db.DbMaintenance!.TruncateTableAsync("test_user");

            var countAfter = await db.Queryable<TestUser>().CountAsync();
            Assert.Equal(0, countAfter);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task DbMaintenance_TruncateTableAsync_Generic_ClearsTableData(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            await db.InsertableRange(CreateTestUsers()).ExecuteAsync();
            var countBefore = await db.Queryable<TestUser>().CountAsync();
            Assert.Equal(3, countBefore);

            await db.DbMaintenance!.TruncateTableAsync<TestUser>();

            var countAfter = await db.Queryable<TestUser>().CountAsync();
            Assert.Equal(0, countAfter);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task DbMaintenance_TruncateTableAsync_WithAsName_ClearsTableData(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            await db.InsertableRange(CreateTestUsers()).ExecuteAsync();
            var countBefore = await db.Queryable<TestUser>().CountAsync();
            Assert.Equal(3, countBefore);

            await db.DbMaintenance!.TruncateTableAsync<TestUser>("test_user");

            var countAfter = await db.Queryable<TestUser>().CountAsync();
            Assert.Equal(0, countAfter);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task DbMaintenance_TruncateTableAsync_ResetsIdentity(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            await db.InsertableRange(CreateTestUsers()).ExecuteAsync();
            var maxIdBefore = await db.Queryable<TestUser>().Select<int>(u => u.Id).Max<int>().FirstAsync();
            Assert.True(maxIdBefore >= 3);

            await db.DbMaintenance!.TruncateTableAsync<TestUser>();

            await db.Insertable(CreateTestUser(0)).ExecuteAsync();
            var firstIdAfter = await db.Queryable<TestUser>().Select<int>(u => u.Id).Min<int>().FirstAsync();

            if (dbType == DatabaseType.Sqlite)
            {
                Assert.Equal(1, firstIdAfter);
            }
            else
            {
                Assert.Equal(1, firstIdAfter);
            }
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task DbMaintenance_TruncateTableAsync_WithType_ClearsTableData(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            await db.InsertableRange(CreateTestUsers()).ExecuteAsync();
            var countBefore = await db.Queryable<TestUser>().CountAsync();
            Assert.Equal(3, countBefore);

            await db.DbMaintenance!.TruncateTableAsync("test_user", typeof(TestUser));

            var countAfter = await db.Queryable<TestUser>().CountAsync();
            Assert.Equal(0, countAfter);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    #endregion
}
