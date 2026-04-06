using Xunit;
using DatabaseType = TORM.DatabaseType;

namespace ThingsGatewayRuntime.Test.OrmTest;

#region Test Models

[OrmTable(TableName = "split_log", SplitType = SplitTableType.Month, SplitColumn = nameof(CreateTime))]
public class SplitLogEntity
{
    [OrmColumn(IsPrimaryKey = true)]
    public int Id { get; set; }

    public string? Message { get; set; }

    public DateTime CreateTime { get; set; }
}

[OrmTable(TableName = "split_log_week", SplitType = SplitTableType.Week, SplitColumn = nameof(EventTime))]
public class SplitLogWeekEntity
{
    [OrmColumn(IsPrimaryKey = true)]
    public int Id { get; set; }

    public string? Data { get; set; }

    public DateTime EventTime { get; set; }
}

[OrmTable(TableName = "split_log_quarter", SplitType = SplitTableType.Quarter, SplitColumn = nameof(RecordTime))]
public class SplitLogQuarterEntity
{
    [OrmColumn(IsPrimaryKey = true)]
    public int Id { get; set; }

    public string? Content { get; set; }

    public DateTime RecordTime { get; set; }
}

[OrmTable(TableName = "split_log_year", SplitType = SplitTableType.Year, SplitColumn = nameof(LogTime))]
public class SplitLogYearEntity
{
    [OrmColumn(IsPrimaryKey = true)]
    public int Id { get; set; }

    public string? Info { get; set; }

    public DateTime LogTime { get; set; }
}

[OrmTable(TableName = "split_log_day", SplitType = SplitTableType.Day, SplitColumn = nameof(DayTime))]
public class SplitLogDayEntity
{
    [OrmColumn(IsPrimaryKey = true)]
    public int Id { get; set; }

    public string? Info { get; set; }

    public DateTime DayTime { get; set; }
}

[OrmTable(TableName = "row_count_log", MaxRowCount = 10)]
public class RowCountLogEntity
{
    [OrmColumn(IsPrimaryKey = true)]
    public int Id { get; set; }

    public string? Message { get; set; }

    public DateTime CreateTime { get; set; }
}

[OrmTable(TableName = "hybrid_log", SplitType = SplitTableType.Month, SplitColumn = nameof(CreateTime), MaxRowCount = 5)]
public class HybridSplitLogEntity
{
    [OrmColumn(IsPrimaryKey = true)]
    public int Id { get; set; }

    public string? Message { get; set; }

    public DateTime CreateTime { get; set; }
}

[OrmTable(TableName = "config_entity_a", ConfigId = "db_a")]
public class ConfigEntityA
{
    [OrmColumn(IsPrimaryKey = true)]
    public int Id { get; set; }

    public string? Name { get; set; }
}

[OrmTable(TableName = "config_entity_b", ConfigId = "db_b")]
public class ConfigEntityB
{
    [OrmColumn(IsPrimaryKey = true)]
    public int Id { get; set; }

    public string? Value { get; set; }
}

#endregion

/// <summary>
/// 分表功能测试
/// </summary>
public class SplitTableTests : OrmTestBase
{
    [Fact]
    public void EntityInfo_ShouldCarrySplitMetadata()
    {
        var info = EntityInfo.GetEntityInfo<SplitLogEntity>();
        Assert.Equal(SplitTableType.Month, info.SplitType);
        Assert.Equal("CreateTime", info.SplitColumn);
        Assert.Equal("split_log", info.TableName);
    }

    [Fact]
    public void EntityInfo_ShouldCarryConfigId()
    {
        var infoA = EntityInfo.GetEntityInfo<ConfigEntityA>();
        Assert.Equal("db_a", infoA.ConfigId);

        var infoB = EntityInfo.GetEntityInfo<ConfigEntityB>();
        Assert.Equal("db_b", infoB.ConfigId);
    }

    [Fact]
    public void EntityInfo_WithTableName_ShouldCreateCopy()
    {
        var info = EntityInfo.GetEntityInfo<SplitLogEntity>();
        var copy = info.WithTableName("split_log_202401");

        Assert.Equal("split_log_202401", copy.TableName);
        Assert.Equal(info.Columns, copy.Columns);
        Assert.Equal(info.PrimaryKeys, copy.PrimaryKeys);
        Assert.Equal(info.SplitType, copy.SplitType);
        Assert.Equal(info.SplitColumn, copy.SplitColumn);
    }

    [Fact]
    public void EntityInfo_WithTableName_SameTableName_ShouldReturnSameInstance()
    {
        var info = EntityInfo.GetEntityInfo<SplitLogEntity>();
        var same = info.WithTableName("split_log");
        Assert.Same(info, same);
    }

    [Fact]
    public void DefaultSplitTableService_Month_ShouldGenerateCorrectSuffix()
    {
        var service = new DefaultSplitTableService(SplitTableType.Month);

        var tableName = service.GetTableName("log", new DateTime(2024, 3, 15));
        Assert.Equal("log_202403", tableName);

        tableName = service.GetTableName("log", new DateTime(2024, 12, 1));
        Assert.Equal("log_202412", tableName);
    }

    [Fact]
    public void DefaultSplitTableService_Week_ShouldGenerateCorrectSuffix()
    {
        var service = new DefaultSplitTableService(SplitTableType.Week);

        // 2024-03-11 is a Monday
        var tableName = service.GetTableName("log", new DateTime(2024, 3, 13)); // Wednesday
        Assert.Equal("log_20240311", tableName);

        // 2024-03-18 is next Monday
        tableName = service.GetTableName("log", new DateTime(2024, 3, 18));
        Assert.Equal("log_20240318", tableName);
    }

    [Fact]
    public void DefaultSplitTableService_Quarter_ShouldGenerateCorrectSuffix()
    {
        var service = new DefaultSplitTableService(SplitTableType.Quarter);

        Assert.Equal("log_2024Q1", service.GetTableName("log", new DateTime(2024, 1, 1)));
        Assert.Equal("log_2024Q1", service.GetTableName("log", new DateTime(2024, 3, 31)));
        Assert.Equal("log_2024Q2", service.GetTableName("log", new DateTime(2024, 4, 1)));
        Assert.Equal("log_2024Q3", service.GetTableName("log", new DateTime(2024, 7, 15)));
        Assert.Equal("log_2024Q4", service.GetTableName("log", new DateTime(2024, 12, 31)));
    }

    [Fact]
    public void DefaultSplitTableService_Year_ShouldGenerateCorrectSuffix()
    {
        var service = new DefaultSplitTableService(SplitTableType.Year);

        Assert.Equal("log_2023", service.GetTableName("log", new DateTime(2023, 6, 1)));
        Assert.Equal("log_2024", service.GetTableName("log", new DateTime(2024, 1, 1)));
    }

    [Fact]
    public void DefaultSplitTableService_GetTableNames_Month_ShouldReturnRange()
    {
        var service = new DefaultSplitTableService(SplitTableType.Month);

        var names = service.GetTableNames("log", new DateTime(2024, 1, 15), new DateTime(2024, 3, 10));
        Assert.Equal(3, names.Count);
        Assert.Equal("log_202401", names[0]);
        Assert.Equal("log_202402", names[1]);
        Assert.Equal("log_202403", names[2]);
    }

    [Fact]
    public void DefaultSplitTableService_GetTableNames_Quarter_ShouldReturnRange()
    {
        var service = new DefaultSplitTableService(SplitTableType.Quarter);

        var names = service.GetTableNames("log", new DateTime(2024, 1, 1), new DateTime(2024, 12, 31));
        Assert.Equal(4, names.Count);
        Assert.Equal("log_2024Q1", names[0]);
        Assert.Equal("log_2024Q2", names[1]);
        Assert.Equal("log_2024Q3", names[2]);
        Assert.Equal("log_2024Q4", names[3]);
    }

    [Fact]
    public void SplitTableHelper_GroupByTable_ShouldGroupCorrectly()
    {
        var entityInfo = EntityInfo.GetEntityInfo<SplitLogEntity>();
        var service = new DefaultSplitTableService(SplitTableType.Month);

        var entities = new List<SplitLogEntity>
        {
            new() { Id = 1, Message = "Jan", CreateTime = new DateTime(2024, 1, 15) },
            new() { Id = 2, Message = "Jan2", CreateTime = new DateTime(2024, 1, 20) },
            new() { Id = 3, Message = "Feb", CreateTime = new DateTime(2024, 2, 10) },
        };

        var groups = SplitTableHelper.GroupByTable(entityInfo, entities, service);

        Assert.Equal(2, groups.Count);
        Assert.True(groups.ContainsKey("split_log_202401"));
        Assert.True(groups.ContainsKey("split_log_202402"));
        Assert.Equal(2, groups["split_log_202401"].Count);
        Assert.Single(groups["split_log_202402"]);
    }

    [Fact]
    public void SplitTableHelper_GetSplitColumnValue_ShouldExtractValue()
    {
        var entityInfo = EntityInfo.GetEntityInfo<SplitLogEntity>();
        var entity = new SplitLogEntity { Id = 1, CreateTime = new DateTime(2024, 6, 15) };

        var dt = SplitTableHelper.GetSplitColumnValue(entityInfo, entity);
        Assert.Equal(new DateTime(2024, 6, 15), dt);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void OrmClient_GetSplitTableName_ShouldWork(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        db.SplitTableService = new DefaultSplitTableService(SplitTableType.Month);

        var name = db.GetSplitTableName<SplitLogEntity>(new DateTime(2024, 5, 1));
        Assert.Equal("split_log_202405", name);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void OrmClient_GetSplitTableNames_ShouldReturnRange(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        db.SplitTableService = new DefaultSplitTableService(SplitTableType.Month);

        var names = db.GetSplitTableNames<SplitLogEntity>(new DateTime(2024, 1, 1), new DateTime(2024, 3, 31));
        Assert.Equal(3, names.Count);
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Insertable_As_ShouldOverrideTableName(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            // 创建分表
            await db.CodeFirst!.InitTableAsync("split_log_202401",
                EntityInfo.GetEntityInfo<SplitLogEntity>());

            var entity = new SplitLogEntity { Id = 1, Message = "test", CreateTime = new DateTime(2024, 1, 1) };
            var result = await db.Insertable(entity).As("split_log_202401").ExecuteAsync();
            Assert.Equal(1, result);

            // 验证数据在分表中
            var count = await db.Ado.ExecuteScalarAsync($"SELECT COUNT(*) FROM {db.DbProvider.QuoteName("split_log_202401")}");
            Assert.Equal(1L, Convert.ToInt64(count));
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "split_log_202401");
        }
    }
}

/// <summary>
/// 多库ConfigId路由测试
/// </summary>
public class MultiDbConfigTests : OrmTestBase
{
    [Fact]
    public void OrmClient_MultiConfig_ShouldRouteByConfigId()
    {
        var dbFileA = Path.Combine(Path.GetTempPath(), $"test_dba_{Guid.NewGuid():N}.db");
        var dbFileB = Path.Combine(Path.GetTempPath(), $"test_dbb_{Guid.NewGuid():N}.db");

        try
        {
            var configs = new List<ConnectionConfig>
            {
                new() { ConfigId = "db_a", DatabaseType = DatabaseType.Sqlite, ConnectionString = $"Data Source={dbFileA}" },
                new() { ConfigId = "db_b", DatabaseType = DatabaseType.Sqlite, ConnectionString = $"Data Source={dbFileB}" },
            };

            using var db = new OrmClient(configs);

            // Route to db_a
            var clientA = db.GetConnection("db_a");
            Assert.Equal("db_a", clientA.ConnectionConfig.ConfigId);
            Assert.Contains(dbFileA, clientA.ConnectionConfig.ConnectionString);

            // Route to db_b
            var clientB = db.GetConnection("db_b");
            Assert.Equal("db_b", clientB.ConnectionConfig.ConfigId);
            Assert.Contains(dbFileB, clientB.ConnectionConfig.ConnectionString);
        }
        finally
        {
            CleanupDbFile($"Data Source={dbFileA}");
            CleanupDbFile($"Data Source={dbFileB}");
        }
    }

    [Fact]
    public void OrmClient_GetConnection_InvalidConfigId_ShouldThrow()
    {
        var dbFile = Path.Combine(Path.GetTempPath(), $"test_db_{Guid.NewGuid():N}.db");
        try
        {
            using var db = new OrmClient(new ConnectionConfig
            {
                ConfigId = "main",
                DatabaseType = DatabaseType.Sqlite,
                ConnectionString = $"Data Source={dbFile}",
            });

            Assert.Throws<InvalidOperationException>(() => db.GetConnection("nonexistent"));
        }
        finally
        {
            CleanupDbFile($"Data Source={dbFile}");
        }
    }

    [Fact]
    public void OrmClient_GetClientForEntity_ShouldRouteByAttribute()
    {
        var dbFileA = Path.Combine(Path.GetTempPath(), $"test_dba_{Guid.NewGuid():N}.db");
        var dbFileB = Path.Combine(Path.GetTempPath(), $"test_dbb_{Guid.NewGuid():N}.db");

        try
        {
            var configs = new List<ConnectionConfig>
            {
                new() { ConfigId = "db_a", DatabaseType = DatabaseType.Sqlite, ConnectionString = $"Data Source={dbFileA}" },
                new() { ConfigId = "db_b", DatabaseType = DatabaseType.Sqlite, ConnectionString = $"Data Source={dbFileB}" },
            };

            using var db = new OrmClient(configs);

            // ConfigEntityA has ConfigId="db_a"
            var clientA = db.GetClientForEntity<ConfigEntityA>();
            Assert.Equal("db_a", clientA.ConnectionConfig.ConfigId);

            // ConfigEntityB has ConfigId="db_b"
            var clientB = db.GetClientForEntity<ConfigEntityB>();
            Assert.Equal("db_b", clientB.ConnectionConfig.ConfigId);
        }
        finally
        {
            CleanupDbFile($"Data Source={dbFileA}");
            CleanupDbFile($"Data Source={dbFileB}");
        }
    }

    [Fact]
    public async Task MultiDb_Insertable_ShouldRouteToCorrectDb()
    {
        var dbFileA = Path.Combine(Path.GetTempPath(), $"test_dba_{Guid.NewGuid():N}.db");
        var dbFileB = Path.Combine(Path.GetTempPath(), $"test_dbb_{Guid.NewGuid():N}.db");

        try
        {
            var configs = new List<ConnectionConfig>
            {
                new() { ConfigId = "db_a", DatabaseType = DatabaseType.Sqlite, ConnectionString = $"Data Source={dbFileA}" },
                new() { ConfigId = "db_b", DatabaseType = DatabaseType.Sqlite, ConnectionString = $"Data Source={dbFileB}" },
            };

            using var db = new OrmClient(configs);

            // Init tables in respective DBs
            await db.GetConnection("db_a").CodeFirst!.InitTableAsync<ConfigEntityA>();
            await db.GetConnection("db_b").CodeFirst!.InitTableAsync<ConfigEntityB>();

            // Insert via main client - should auto-route
            var entityA = new ConfigEntityA { Id = 1, Name = "TestA" };
            await db.Insertable(entityA).ExecuteAsync();

            var entityB = new ConfigEntityB { Id = 1, Value = "TestB" };
            await db.Insertable(entityB).ExecuteAsync();

            // Verify data in correct DBs
            var countA = await db.GetConnection("db_a").Ado.ExecuteScalarAsync(
                $"SELECT COUNT(*) FROM {db.DbProvider.QuoteName("config_entity_a")}");
            Assert.Equal(1L, Convert.ToInt64(countA));

            var countB = await db.GetConnection("db_b").Ado.ExecuteScalarAsync(
                $"SELECT COUNT(*) FROM {db.DbProvider.QuoteName("config_entity_b")}");
            Assert.Equal(1L, Convert.ToInt64(countB));
        }
        finally
        {
            CleanupDbFile($"Data Source={dbFileA}");
            CleanupDbFile($"Data Source={dbFileB}");
        }
    }

    [Fact]
    public void OrmClient_MultiConfig_EmptyList_ShouldThrow()
    {
        Assert.Throws<ArgumentException>(() => new OrmClient(new List<ConnectionConfig>()));
    }

    [Fact]
    public void ConnectionConfig_ConfigId_ShouldBeSettable()
    {
        var config = new ConnectionConfig
        {
            ConfigId = "my_db",
            DatabaseType = DatabaseType.Sqlite,
            ConnectionString = "Data Source=:memory:",
        };
        Assert.Equal("my_db", config.ConfigId);
    }
}

/// <summary>
/// CopyNew功能测试
/// </summary>
public class CopyNewTests : OrmTestBase
{
    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void CopyNew_ShouldCreateIndependentInstance(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        using var copy = db.CopyNew();

        Assert.NotSame(db, copy);
        Assert.NotSame(db.Ado, copy.Ado);
        Assert.NotSame(db.DbProvider, copy.DbProvider);
        Assert.Equal(db.ConnectionConfig.ConnectionString, copy.ConnectionConfig.ConnectionString);
        Assert.Equal(db.ConnectionConfig.DatabaseType, copy.ConnectionConfig.DatabaseType);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void CopyNew_ShouldCopySplitTableService(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var service = new DefaultSplitTableService(SplitTableType.Month);
        db.SplitTableService = service;

        using var copy = db.CopyNew();
        Assert.Same(service, copy.SplitTableService);
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task CopyNew_ShouldBeIndependentForTransactions(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestSaveableEntity>();

            // Insert initial data (committed)
            var entity = new TestSaveableEntity { Id = 1, Name = "Committed", Score = 100 };
            await db.Insertable(entity).ExecuteAsync();

            // Start transaction on original
            await db.Ado.BeginTransactionAsync();

            // CopyNew should have its own independent state
            using var copy = db.CopyNew();
            Assert.Null(copy.Ado.Transaction);

            // Read via copy should work independently (sees committed data)
            var count = await copy.Ado.ExecuteScalarAsync($"SELECT COUNT(*) FROM {db.DbProvider.QuoteName("test_saveable")}");
            Assert.Equal(1L, Convert.ToInt64(count));

            // Rollback original transaction
            await db.Ado.RollbackTransactionAsync();
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "test_saveable");
        }
    }

    [Fact]
    public void CopyNew_MultiConfig_ShouldCopyAllConfigs()
    {
        var dbFileA = Path.Combine(Path.GetTempPath(), $"test_copya_{Guid.NewGuid():N}.db");
        var dbFileB = Path.Combine(Path.GetTempPath(), $"test_copyb_{Guid.NewGuid():N}.db");

        try
        {
            var configs = new List<ConnectionConfig>
            {
                new() { ConfigId = "db_a", DatabaseType = DatabaseType.Sqlite, ConnectionString = $"Data Source={dbFileA}" },
                new() { ConfigId = "db_b", DatabaseType = DatabaseType.Sqlite, ConnectionString = $"Data Source={dbFileB}" },
            };

            using var db = new OrmClient(configs);
            using var copy = db.CopyNew();

            Assert.NotSame(db, copy);
            Assert.NotSame(db.Ado, copy.Ado);

            // Should be able to access both configs
            var clientA = copy.GetConnection("db_a");
            Assert.Equal("db_a", clientA.ConnectionConfig.ConfigId);

            var clientB = copy.GetConnection("db_b");
            Assert.Equal("db_b", clientB.ConnectionConfig.ConfigId);
        }
        finally
        {
            CleanupDbFile($"Data Source={dbFileA}");
            CleanupDbFile($"Data Source={dbFileB}");
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task CopyNew_ConcurrentAccess_ShouldBeSafe(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestSaveableEntity>();

            // Run concurrent inserts with separate CopyNew instances
            var tasks = new List<Task>();
            for (int i = 0; i < 5; i++)
            {
                var id = i + 1;
                tasks.Add(Task.Run(async () =>
                {
                    using var copy = db.CopyNew();
                    var entity = new TestSaveableEntity { Id = id, Name = $"Thread_{id}", Score = id * 10 };
                    await copy.Insertable(entity).ExecuteAsync();
                }));
            }

            await Task.WhenAll(tasks);

            // All 5 rows should exist
            var count = await db.Ado.ExecuteScalarAsync($"SELECT COUNT(*) FROM {db.DbProvider.QuoteName("test_saveable")}");
            Assert.Equal(5L, Convert.ToInt64(count));
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "test_saveable");
        }
    }
}

/// <summary>
/// 记录数分表测试
/// </summary>
public class RowCountSplitTableTests : OrmTestBase
{
    [Fact]
    public void EntityInfo_ShouldCarryMaxRowCount()
    {
        var info = EntityInfo.GetEntityInfo<RowCountLogEntity>();
        Assert.Equal(10, info.MaxRowCount);
    }

    [Fact]
    public void EntityInfo_HybridSplit_ShouldCarryBothConfigs()
    {
        var info = EntityInfo.GetEntityInfo<HybridSplitLogEntity>();
        Assert.Equal(SplitTableType.Month, info.SplitType);
        Assert.Equal("CreateTime", info.SplitColumn);
        Assert.Equal(5, info.MaxRowCount);
    }

    [Fact]
    public void RowCountSplitTableService_Constructor_ShouldValidateMaxRowCount()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new RowCountSplitTableService(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new RowCountSplitTableService(-1));
    }

    [Fact]
    public void RowCountSplitTableService_MaxRowCount_ShouldBeSet()
    {
        var service = new RowCountSplitTableService(100);
        Assert.Equal(100, service.MaxRowCount);
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task RowCountSplit_GetTableNamesAsync_ShouldReturnTables(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var service = new RowCountSplitTableService(10);
            var tables = await service.GetTableNamesAsync("test_table", db.Ado);

            Assert.NotEmpty(tables);
            Assert.Contains("test_table_1", tables);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task SplitInsertableAsync_RowCountOnly_ShouldWork(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 15)
                .Select(i => new RowCountLogEntity
                {
                    Id = i,
                    Message = $"Message_{i}",
                    CreateTime = DateTime.UtcNow
                })
                .ToList();

            var result = await db.SplitInsertableAsync(entities);
            Assert.Equal(15, result);

            var count = await db.SplitCountAsync<RowCountLogEntity>();
            Assert.Equal(15, count);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "row_count_log_1", "row_count_log_2");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task SplitQueryableAsync_RowCountOnly_ShouldQueryAllTables(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 25)
                .Select(i => new RowCountLogEntity
                {
                    Id = i,
                    Message = $"Message_{i}",
                    CreateTime = DateTime.UtcNow
                })
                .ToList();

            await db.SplitInsertableAsync(entities);

            var result = await db.SplitQueryableAsync<RowCountLogEntity>();
            Assert.Equal(25, result.Count);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "row_count_log_1", "row_count_log_2", "row_count_log_3");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task SplitBulkInsertAsync_RowCountOnly_ShouldWork(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 20)
                .Select(i => new RowCountLogEntity
                {
                    Id = i,
                    Message = $"Bulk_{i}",
                    CreateTime = DateTime.UtcNow
                })
                .ToList();

            var result = await db.SplitBulkInsertAsync(entities);
            Assert.Equal(20, result);

            var count = await db.SplitCountAsync<RowCountLogEntity>();
            Assert.Equal(20, count);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "row_count_log_1", "row_count_log_2");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task SplitUpdateableAsync_RowCountOnly_ShouldWork(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 5)
                .Select(i => new RowCountLogEntity
                {
                    Id = i,
                    Message = $"Original_{i}",
                    CreateTime = DateTime.UtcNow
                })
                .ToList();

            await db.SplitInsertableAsync(entities);

            foreach (var entity in entities)
            {
                entity.Message = $"Updated_{entity.Id}";
            }

            var result = await db.SplitUpdateableAsync(entities);
            Assert.Equal(5, result);

            var all = await db.SplitQueryableAsync<RowCountLogEntity>();
            Assert.All(all, x => Assert.StartsWith("Updated_", x.Message));
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "row_count_log_1");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task SplitDeleteableAsync_RowCountOnly_ShouldWork(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 5)
                .Select(i => new RowCountLogEntity
                {
                    Id = i,
                    Message = $"ToDelete_{i}",
                    CreateTime = DateTime.UtcNow
                })
                .ToList();

            await db.SplitInsertableAsync(entities);

            var countBefore = await db.SplitCountAsync<RowCountLogEntity>();
            Assert.Equal(5, countBefore);

            var result = await db.SplitDeleteableAsync(entities);
            Assert.Equal(5, result);

            var countAfter = await db.SplitCountAsync<RowCountLogEntity>();
            Assert.Equal(0, countAfter);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "row_count_log_1");
            CleanupDbFile(connectionString);
        }
    }
}

/// <summary>
/// 混合分表策略测试（时间 + 记录数）
/// </summary>
public class HybridSplitTableTests : OrmTestBase
{
    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task SplitInsertableAsync_Hybrid_ShouldWork(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = new List<HybridSplitLogEntity>
            {
                new() { Id = 1, Message = "Jan_1", CreateTime = new DateTime(2024, 1, 1) },
                new() { Id = 2, Message = "Jan_2", CreateTime = new DateTime(2024, 1, 2) },
                new() { Id = 3, Message = "Jan_3", CreateTime = new DateTime(2024, 1, 3) },
                new() { Id = 4, Message = "Jan_4", CreateTime = new DateTime(2024, 1, 4) },
                new() { Id = 5, Message = "Jan_5", CreateTime = new DateTime(2024, 1, 5) },
                new() { Id = 6, Message = "Jan_6", CreateTime = new DateTime(2024, 1, 6) },
                new() { Id = 7, Message = "Feb_1", CreateTime = new DateTime(2024, 2, 1) },
            };

            var result = await db.SplitInsertableAsync(entities);
            Assert.Equal(7, result);

            var janCount = await db.SplitCountAsync<HybridSplitLogEntity>(
                startTime: new DateTime(2024, 1, 1),
                endTime: new DateTime(2024, 1, 31));
            Assert.Equal(6, janCount);

            var febCount = await db.SplitCountAsync<HybridSplitLogEntity>(
                startTime: new DateTime(2024, 2, 1),
                endTime: new DateTime(2024, 2, 28));
            Assert.Equal(1, febCount);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString,
                "hybrid_log_202401_1", "hybrid_log_202401_2",
                "hybrid_log_202402_1");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task SplitQueryableAsync_Hybrid_WithTimeRange_ShouldQueryCorrectTables(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = new List<HybridSplitLogEntity>
            {
                new() { Id = 1, Message = "Jan", CreateTime = new DateTime(2024, 1, 15) },
                new() { Id = 2, Message = "Feb", CreateTime = new DateTime(2024, 2, 15) },
                new() { Id = 3, Message = "Mar", CreateTime = new DateTime(2024, 3, 15) },
            };

            await db.SplitInsertableAsync(entities);

            var result = await db.SplitQueryableAsync<HybridSplitLogEntity>(
                startTime: new DateTime(2024, 1, 1),
                endTime: new DateTime(2024, 2, 28));

            Assert.Equal(2, result.Count);
            Assert.Contains(result, x => x.Message == "Jan");
            Assert.Contains(result, x => x.Message == "Feb");
            Assert.DoesNotContain(result, x => x.Message == "Mar");
        }
        finally
        {
            await CleanupTestAsync(db, connectionString,
                "hybrid_log_202401_1", "hybrid_log_202402_1", "hybrid_log_202403_1");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task SplitBulkInsertAsync_Hybrid_ShouldWork(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 8)
                .Select(i => new HybridSplitLogEntity
                {
                    Id = i,
                    Message = $"Bulk_{i}",
                    CreateTime = new DateTime(2024, 1, i)
                })
                .ToList();

            var result = await db.SplitBulkInsertAsync(entities);
            Assert.Equal(8, result);

            var count = await db.SplitCountAsync<HybridSplitLogEntity>(
                startTime: new DateTime(2024, 1, 1),
                endTime: new DateTime(2024, 1, 31));
            Assert.Equal(8, count);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString,
                "hybrid_log_202401_1", "hybrid_log_202401_2");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task SplitDeleteableAsync_Hybrid_ShouldWork(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = new List<HybridSplitLogEntity>
            {
                new() { Id = 1, Message = "ToDelete", CreateTime = new DateTime(2024, 1, 1) },
            };

            await db.SplitInsertableAsync(entities);

            var countBefore = await db.SplitCountAsync<HybridSplitLogEntity>(
                startTime: new DateTime(2024, 1, 1),
                endTime: new DateTime(2024, 1, 31));
            Assert.Equal(1, countBefore);

            await db.SplitDeleteableAsync(entities);

            var countAfter = await db.SplitCountAsync<HybridSplitLogEntity>(
                startTime: new DateTime(2024, 1, 1),
                endTime: new DateTime(2024, 1, 31));
            Assert.Equal(0, countAfter);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "hybrid_log_202401_1");
            CleanupDbFile(connectionString);
        }
    }
}
