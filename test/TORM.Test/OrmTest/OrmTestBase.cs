using Xunit;

using DatabaseType = TORM.DatabaseType;

namespace ThingsGatewayRuntime.Test.OrmTest;

#region Test Models

public enum TestStatus
{
    Active = 0,
    Inactive = 1,
    Deleted = 2
}

[OrmTable(TableName = "test_user")]
public class TestUser
{
    [OrmColumn(IsPrimaryKey = true, IsIdentity = true)]
    public int Id { get; set; }

    [OrmColumn(ColumnName = "user_name")]
    public string? Name { get; set; }

    public int Age { get; set; }

    public double Score { get; set; }

    public bool IsActive { get; set; }

    public DateTime CreateTime { get; set; }

    public int? NullableAge { get; set; }

    public TestStatus Status { get; set; }

    [OrmIgnore]
    public string? IgnoredField { get; set; }
}

[OrmTable(TableName = "test_order")]
public class TestOrder
{
    [OrmColumn(IsPrimaryKey = true)]
    public int OrderId { get; set; }

    [OrmColumn(IsPrimaryKey = true)]
    public int ProductId { get; set; }

    public string? OrderName { get; set; }

    public decimal Amount { get; set; }
}

[OrmTable(TableName = "cf_user")]
public class CfUser
{
    [OrmColumn(IsPrimaryKey = true, IsIdentity = true)]
    public long Id { get; set; }

    [OrmColumn(ColumnName = "user_name")]
    public string? Name { get; set; }

    public int Age { get; set; }

    public double Score { get; set; }

    public bool IsActive { get; set; }

    public DateTime CreateTime { get; set; }

    public int? NullableAge { get; set; }

    [OrmIgnore]
    public string? IgnoredField { get; set; }
}

[OrmTable(TableName = "cf_order")]
public class CfOrder
{
    [OrmColumn(IsPrimaryKey = true)]
    public int OrderId { get; set; }

    [OrmColumn(IsPrimaryKey = true)]
    public int ProductId { get; set; }

    public string? OrderName { get; set; }

    public decimal Amount { get; set; }
}

[OrmTable(TableName = "cf_custom_type")]
public class CfCustomType
{
    [OrmColumn(IsPrimaryKey = true)]
    public int Id { get; set; }

    [OrmColumn(ColumnDataType = "TEXT")]
    public string? Remark { get; set; }
}

[OrmTable(TableName = "TestSavableEntity")]
public class TestSavableEntityPascalCase
{
    [OrmColumn(IsPrimaryKey = true)]
    public int Id { get; set; }

    public string? Name { get; set; }

    public int Score { get; set; }
}

#endregion

/// <summary>
/// ORM测试基类，提供共享的工厂方法和测试数据
/// </summary>
public abstract class OrmTestBase
{
    protected static OrmClient CreateSqliteClient()
    {
        return new OrmClient(new ConnectionConfig
        {
            DatabaseType = DatabaseType.Sqlite,
            ConnectionString = "Data Source=:memory:",
        });
    }

    public static IEnumerable<object[]> AllDbTypes()
    {
        yield return [DatabaseType.Sqlite];
        yield return [DatabaseType.MySql];
        yield return [DatabaseType.PostgreSql];
        yield return [DatabaseType.SqlServer];
    }

    protected static OrmClient CreateNoConnectionStringClient(DatabaseType dbType)
    {
        return new OrmClient(new ConnectionConfig
        {
            DatabaseType = dbType,
        });
    }
    /// <summary>
    /// 创建指定数据库类型的客户端（使用环境变量获取连接字符串）
    /// </summary>
    protected static async Task<OrmClient> CreateClient(DatabaseType dbType, string connectionString)
    {
        if (dbType == DatabaseType.Sqlite && !string.IsNullOrEmpty(connectionString) && connectionString.Contains("Data Source=", StringComparison.OrdinalIgnoreCase))
        {
            var filePath = connectionString.Replace("Data Source=", "", StringComparison.OrdinalIgnoreCase).Trim();
            if (File.Exists(filePath))
            {
                try
                {
                    File.Delete(filePath);
                }
                catch
                {

                }
            }
        }

        var db = new OrmClient(new ConnectionConfig
        {
            DatabaseType = dbType,
            ConnectionString = connectionString,
        });

        if (dbType != DatabaseType.Sqlite)
        {
            await db.DbMaintenance.CreateDatabaseAsync();
            await DropTablesByPatternAsync(db,
                "split_log_%",
                "split_log_week_%",
                "split_log_quarter_%",
                "split_log_year_%",
                "split_log_day_%",
                "row_count_log_%",
                "hybrid_log_%").ConfigureAwait(false);
            await db.DbMaintenance.DropTableAsync<TestUser>();
            await db.DbMaintenance.DropTableAsync<TestOrder>();
            await db.DbMaintenance.DropTableAsync<TestJsonEntity>();
            await db.DbMaintenance.DropTableAsync<TestSavableEntity>();
            await db.DbMaintenance.DropTableAsync<TestSavableIdentity>();
            await db.DbMaintenance.DropTableAsync<TestSavableUniqueEntity>();
            await db.DbMaintenance.DropTableAsync<TestSavableNullableEntity>();
            await db.DbMaintenance.DropTableAsync<TestSavableEntityPascalCase>();
            await db.DbMaintenance.DropTableAsync<SplitLogEntity>();
            await db.DbMaintenance.DropTableAsync<SplitLogWeekEntity>();
            await db.DbMaintenance.DropTableAsync<SplitLogQuarterEntity>();
            await db.DbMaintenance.DropTableAsync<SplitLogYearEntity>();
            await db.DbMaintenance.DropTableAsync<RowCountLogEntity>();
            await db.DbMaintenance.DropTableAsync<HybridSplitLogEntity>();
            await db.DbMaintenance.DropTableAsync<ConfigEntityA>();
            await db.DbMaintenance.DropTableAsync<ConfigEntityB>();
            await db.DbMaintenance.DropTableAsync<CfUser>();
            await db.DbMaintenance.DropTableAsync<CfOrder>();
            await db.DbMaintenance.DropTableAsync<CfCustomType>();
        }

        return db;
    }
    /// <summary>
    /// 获取所有可用的数据库类型及连接字符串（SQLite始终可用，其他通过环境变量）
    /// </summary>
    public static IEnumerable<object[]> AllAvailableDbTypes()
    {
        var filePath = $"{Path.Combine(Path.GetTempPath(), $"test_{Guid.NewGuid():N}.db")}";
        if (File.Exists(filePath))
        {
            try
            {
                File.Delete(filePath);
            }
            catch
            {

            }
        }

        yield return new object[] { DatabaseType.Sqlite, $"Data Source={filePath}" };

        var mysqlConn = Environment.GetEnvironmentVariable("ORM_TEST_MYSQL");
        if (!string.IsNullOrEmpty(mysqlConn))
            yield return [DatabaseType.MySql, mysqlConn];

        var pgConn = Environment.GetEnvironmentVariable("ORM_TEST_PGSQL");
        if (!string.IsNullOrEmpty(pgConn))
            yield return [DatabaseType.PostgreSql, pgConn];

        var sqlServerConn = Environment.GetEnvironmentVariable("ORM_TEST_SQLSERVER");
        if (!string.IsNullOrEmpty(sqlServerConn))
            yield return [DatabaseType.SqlServer, sqlServerConn];
    }

    /// <summary>
    /// 仅SQLite（用于始终可运行的测试）
    /// </summary>
    public static IEnumerable<object[]> SqliteOnly()
    {
        yield return [DatabaseType.Sqlite, $"Data Source={Path.Combine(Path.GetTempPath(), $"test_{Guid.NewGuid():N}.db")}"];
    }

    protected static TestUser CreateTestUser(int id = 1) => new()
    {
        Id = id,
        Name = "Alice",
        Age = 25,
        Score = 90.5,
        IsActive = true,
        CreateTime = new DateTime(2024, 1, 1),
        NullableAge = 30,
        Status = TestStatus.Active,
        IgnoredField = "should_be_ignored"
    };

    protected static List<TestUser> CreateTestUsers() =>
    [
        new() { Id = 1, Name = "Alice", Age = 25, Score = 90.5, IsActive = true, CreateTime = new DateTime(2024, 1, 1), NullableAge = 30, Status = TestStatus.Active },
        new() { Id = 2, Name = "Bob", Age = 30, Score = 80.0, IsActive = false, CreateTime = new DateTime(2024, 6, 15), NullableAge = null, Status = TestStatus.Inactive },
        new() { Id = 3, Name = "Charlie", Age = 35, Score = 70.0, IsActive = true, CreateTime = new DateTime(2024, 12, 31), NullableAge = 40, Status = TestStatus.Deleted },
    ];

    /// <summary>
    /// 清理SQLite临时文件
    /// </summary>
    protected static void CleanupDbFile(string connectionString)
    {
        if (connectionString.Contains("Data Source=") && !connectionString.Contains(":memory:"))
        {
            var path = connectionString.Replace("Data Source=", "", StringComparison.OrdinalIgnoreCase).Trim();
            var semicolonIndex = path.IndexOf(';');
            if (semicolonIndex >= 0)
            {
                path = path[..semicolonIndex].Trim();
            }
            if (File.Exists(path)) try { File.Delete(path); } catch { }
        }
    }

    /// <summary>
    /// 尝试删除表（用于非SQLite数据库测试后清理）
    /// </summary>
    protected static async Task TryDropTableAsync(OrmClient db, params string[] tableNames)
    {
        foreach (var tableName in tableNames)
        {
            await db.DbMaintenance.DropTableAsync(tableName);
        }
    }

    /// <summary>
    /// 按名称模式删除测试残留分表。
    /// </summary>
    protected static async Task DropTablesByPatternAsync(OrmClient db, params string[] patterns)
    {
        foreach (var pattern in patterns)
        {
            var tableNames = await db.DbMaintenance.GetTableNamesByPatternAsync(pattern).ConfigureAwait(false);
            foreach (var tableName in tableNames)
            {
                await db.DbMaintenance.DropTableAsync(tableName).ConfigureAwait(false);
            }
        }
    }

    /// <summary>
    /// 清空表数据（用于测试前清理）
    /// </summary>
    protected static async Task TruncateTableAsync(OrmClient db, params string[] tableNames)
    {
        foreach (var tableName in tableNames)
        {
            try
            {
                var quoted = db.DbProvider.QuoteName(tableName);
                if (db.DbProvider.DatabaseType == DatabaseType.Sqlite)
                {
                    await db.Ado.ExecuteNonQueryAsync($"DELETE FROM {quoted}").ConfigureAwait(false);
                }
                else if (db.DbProvider.DatabaseType == DatabaseType.PostgreSql)
                {
                    await db.Ado.ExecuteNonQueryAsync($"TRUNCATE TABLE {quoted} RESTART IDENTITY CASCADE").ConfigureAwait(false);
                }
                else if (db.DbProvider.DatabaseType == DatabaseType.MySql)
                {
                    await db.Ado.ExecuteNonQueryAsync($"TRUNCATE TABLE {quoted}").ConfigureAwait(false);
                }
                else if (db.DbProvider.DatabaseType == DatabaseType.SqlServer)
                {
                    await db.Ado.ExecuteNonQueryAsync($"TRUNCATE TABLE {quoted}").ConfigureAwait(false);
                }
            }
            catch { }
        }
    }

    /// <summary>
    /// 清理测试数据库（删除表并清理文件）
    /// </summary>
    protected static async Task CleanupTestAsync(OrmClient db, string connectionString, params string[] tableNames)
    {
        await TryDropTableAsync(db, tableNames).ConfigureAwait(false);
        CleanupDbFile(connectionString);
    }

    protected static void AssertPagingSql(DatabaseType dbType, string sql, int skip, int take)
    {
        if (dbType == DatabaseType.SqlServer)
        {
            Assert.Contains($"OFFSET {skip}", sql);
            if (take >= 0)
                Assert.Contains($"FETCH NEXT {take}", sql);
            return;
        }

        if (take >= 0)
            Assert.Contains($"LIMIT {take}", sql);

        if (skip > 0)
            Assert.Contains($"OFFSET {skip}", sql);
    }
}
