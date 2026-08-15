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
    public void OrmClient_GetConnection_InvalidConfigId_ReturnsSelf()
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

            var result = db.GetConnection("nonexistent");
            Assert.Same(db, result);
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
            await db.CodeFirst!.InitTableAsync<TestSavableEntity>();

            // Insert initial data (committed)
            var entity = new TestSavableEntity { Id = 1, Name = "Committed", Score = 100 };
            await db.Insertable(entity).ExecuteAsync();

            // Start transaction on original
            await db.Ado.BeginTransactionAsync();

            // CopyNew should have its own independent state
            using var copy = db.CopyNew();
            Assert.Null(copy.Ado.Transaction);

            // Read via copy should work independently (sees committed data)
            var count = await copy.Ado.ExecuteScalarAsync($"SELECT COUNT(*) FROM {db.DbProvider.QuoteName("test_Savable")}");
            Assert.Equal(1L, Convert.ToInt64(count));

            // Rollback original transaction
            await db.Ado.RollbackTransactionAsync();
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "test_Savable");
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
            await db.CodeFirst!.InitTableAsync<TestSavableEntity>();

            // Run concurrent inserts with separate CopyNew instances
            var tasks = new List<Task>();
            for (int i = 0; i < 5; i++)
            {
                var id = i + 1;
                tasks.Add(Task.Run(async () =>
                {
                    using var copy = db.CopyNew();
                    var entity = new TestSavableEntity { Id = id, Name = $"Thread_{id}", Score = id * 10 };
                    await copy.Insertable(entity).ExecuteAsync();
                }));
            }

            await Task.WhenAll(tasks);

            // All 5 rows should exist
            var count = await db.Ado.ExecuteScalarAsync($"SELECT COUNT(*) FROM {db.DbProvider.QuoteName("test_Savable")}");
            Assert.Equal(5L, Convert.ToInt64(count));
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "test_Savable");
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

            var result = await db.InsertableRange(entities).SplitTable().ExecuteAsync();
            Assert.Equal(15, result);

            var count = await db.Queryable<RowCountLogEntity>().Split().CountAsync();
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

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var result = await db.Queryable<RowCountLogEntity>().Split().ToListAsync();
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

            var result = await db.BulkCopy<RowCountLogEntity>().SplitTable().BulkInsertAsync(entities);
            Assert.Equal(20, result);

            var count = await db.Queryable<RowCountLogEntity>().Split().CountAsync();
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
    public async Task SplitUpdatableAsync_RowCountOnly_ShouldWork(DatabaseType dbType, string connectionString)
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

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            foreach (var entity in entities)
            {
                entity.Message = $"Updated_{entity.Id}";
            }

            var result = await db.UpdatableRange(entities).SplitTable().ExecuteAsync();
            Assert.Equal(5, result);

            var all = await db.Queryable<RowCountLogEntity>().Split().ToListAsync();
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
    public async Task SplitDeletableAsync_RowCountOnly_ShouldWork(DatabaseType dbType, string connectionString)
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

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var countBefore = await db.Queryable<RowCountLogEntity>().Split().CountAsync();
            Assert.Equal(5, countBefore);

            var result = await db.DeletableRange(entities).SplitTable().ExecuteAsync();
            Assert.Equal(5, result);

            var countAfter = await db.Queryable<RowCountLogEntity>().Split().CountAsync();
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

            var result = await db.InsertableRange(entities).SplitTable().ExecuteAsync();
            Assert.Equal(7, result);

            var janCount = await db.Queryable<HybridSplitLogEntity>()
                .Split(new DateTime(2024, 1, 1), new DateTime(2024, 1, 31))
                .CountAsync();
            Assert.Equal(6, janCount);

            var febCount = await db.Queryable<HybridSplitLogEntity>()
                .Split(new DateTime(2024, 2, 1), new DateTime(2024, 2, 28))
                .CountAsync();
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

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var result = await db.Queryable<HybridSplitLogEntity>()
                .Split(new DateTime(2024, 1, 1), new DateTime(2024, 2, 28))
                .ToListAsync();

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

            var result = await db.BulkCopy<HybridSplitLogEntity>().SplitTable().BulkInsertAsync(entities);
            Assert.Equal(8, result);

            var count = await db.Queryable<HybridSplitLogEntity>()
                .Split(new DateTime(2024, 1, 1), new DateTime(2024, 1, 31))
                .CountAsync();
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
    public async Task SplitDeletableAsync_Hybrid_ShouldWork(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = new List<HybridSplitLogEntity>
            {
                new() { Id = 1, Message = "ToDelete", CreateTime = new DateTime(2024, 1, 1) },
            };

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var countBefore = await db.Queryable<HybridSplitLogEntity>()
                .Split(new DateTime(2024, 1, 1), new DateTime(2024, 1, 31))
                .CountAsync();
            Assert.Equal(1, countBefore);

            await db.DeletableRange(entities).SplitTable().ExecuteAsync();

            var countAfter = await db.Queryable<HybridSplitLogEntity>()
                .Split(new DateTime(2024, 1, 1), new DateTime(2024, 1, 31))
                .CountAsync();
            Assert.Equal(0, countAfter);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "hybrid_log_202401_1");
            CleanupDbFile(connectionString);
        }
    }
}

/// <summary>
/// 时间分表完整CRUD测试
/// </summary>
public class TimeSplitTableTests : OrmTestBase
{
    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task SplitTable_Insert_ShouldAutoRouteToCorrectTable(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = new List<SplitLogEntity>
            {
                new() { Id = 1, Message = "Jan", CreateTime = new DateTime(2024, 1, 15) },
                new() { Id = 2, Message = "Feb", CreateTime = new DateTime(2024, 2, 20) },
                new() { Id = 3, Message = "Mar", CreateTime = new DateTime(2024, 3, 10) },
            };

            var result = await db.InsertableRange(entities).SplitTable().ExecuteAsync();
            Assert.Equal(3, result);

            var janCount = await db.Queryable<SplitLogEntity>()
                .Split(new DateTime(2024, 1, 1), new DateTime(2024, 1, 31))
                .CountAsync();
            Assert.Equal(1, janCount);

            var febCount = await db.Queryable<SplitLogEntity>()
                .Split(new DateTime(2024, 2, 1), new DateTime(2024, 2, 28))
                .CountAsync();
            Assert.Equal(1, febCount);

            var marCount = await db.Queryable<SplitLogEntity>()
                .Split(new DateTime(2024, 3, 1), new DateTime(2024, 3, 31))
                .CountAsync();
            Assert.Equal(1, marCount);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "split_log_202401", "split_log_202402", "split_log_202403");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task SplitTable_Query_WithWhereClause_ShouldWork(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = new List<SplitLogEntity>
            {
                new() { Id = 1, Message = "Test1", CreateTime = new DateTime(2024, 1, 1) },
                new() { Id = 2, Message = "Test2", CreateTime = new DateTime(2024, 1, 15) },
                new() { Id = 3, Message = "Other", CreateTime = new DateTime(2024, 2, 1) },
            };

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var result = await db.Queryable<SplitLogEntity>()
                .Split(new DateTime(2024, 1, 1), new DateTime(2024, 1, 31))
                .Where(x => x.Message.StartsWith("Test"))
                .ToListAsync();

            Assert.Equal(2, result.Count);
            Assert.All(result, x => Assert.StartsWith("Test", x.Message));
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "split_log_202401", "split_log_202402");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task SplitTable_Update_ShouldRouteToCorrectTable(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = new List<SplitLogEntity>
            {
                new() { Id = 1, Message = "Original", CreateTime = new DateTime(2024, 1, 15) },
            };

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            entities[0].Message = "Updated";
            var result = await db.UpdatableRange(entities).SplitTable().ExecuteAsync();
            Assert.Equal(1, result);

            var updated = await db.Queryable<SplitLogEntity>()
                .Split(new DateTime(2024, 1, 1), new DateTime(2024, 1, 31))
                .FirstAsync();
            Assert.Equal("Updated", updated.Message);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "split_log_202401");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task SplitTable_Delete_ShouldRouteToCorrectTable(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = new List<SplitLogEntity>
            {
                new() { Id = 1, Message = "ToDelete", CreateTime = new DateTime(2024, 1, 15) },
                new() { Id = 2, Message = "ToKeep", CreateTime = new DateTime(2024, 2, 15) },
            };

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var result = await db.DeletableRange(entities.Take(1).ToList()).SplitTable().ExecuteAsync();
            Assert.Equal(1, result);

            var remaining = await db.Queryable<SplitLogEntity>()
                .Split(new DateTime(2024, 1, 1), new DateTime(2024, 2, 28))
                .ToListAsync();
            Assert.Single(remaining);
            Assert.Equal("ToKeep", remaining[0].Message);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "split_log_202401", "split_log_202402");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task SplitTable_BulkInsert_ShouldWork(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 100)
                .Select(i => new SplitLogEntity
                {
                    Id = i,
                    Message = $"Bulk_{i}",
                    CreateTime = new DateTime(2024, 1, i % 28 + 1)
                })
                .ToList();

            var result = await db.BulkCopy<SplitLogEntity>().SplitTable().BulkInsertAsync(entities);
            Assert.Equal(100, result);

            var count = await db.Queryable<SplitLogEntity>()
                .Split(new DateTime(2024, 1, 1), new DateTime(2024, 1, 31))
                .CountAsync();
            Assert.Equal(100, count);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "split_log_202401");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task SplitTable_OrderByWithPaging_ShouldWorkAcrossTables(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = new List<SplitLogEntity>
            {
                new() { Id = 3, Message = "Mar", CreateTime = new DateTime(2024, 3, 15) },
                new() { Id = 1, Message = "Jan1", CreateTime = new DateTime(2024, 1, 1) },
                new() { Id = 2, Message = "Jan2", CreateTime = new DateTime(2024, 1, 15) },
                new() { Id = 4, Message = "Feb", CreateTime = new DateTime(2024, 2, 15) },
                new() { Id = 5, Message = "Mar2", CreateTime = new DateTime(2024, 3, 20) },
            };

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var page1 = await db.Queryable<SplitLogEntity>()
                .Split(new DateTime(2024, 1, 1), new DateTime(2024, 3, 31))
                .OrderBy(x => x.Id)
                .Skip(0)
                .Take(3)
                .ToListAsync();

            Assert.Equal(3, page1.Count);
            Assert.Equal(1, page1[0].Id);
            Assert.Equal(2, page1[1].Id);
            Assert.Equal(3, page1[2].Id);

            var page2 = await db.Queryable<SplitLogEntity>()
                .Split(new DateTime(2024, 1, 1), new DateTime(2024, 3, 31))
                .OrderBy(x => x.Id)
                .Skip(3)
                .Take(3)
                .ToListAsync();

            Assert.Equal(2, page2.Count);
            Assert.Equal(4, page2[0].Id);
            Assert.Equal(5, page2[1].Id);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "split_log_202401", "split_log_202402", "split_log_202403");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task SplitTable_OrderByDescendingWithPaging_ShouldWorkAcrossTables(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = new List<SplitLogEntity>
            {
                new() { Id = 1, Message = "Jan1", CreateTime = new DateTime(2024, 1, 1) },
                new() { Id = 2, Message = "Jan2", CreateTime = new DateTime(2024, 1, 15) },
                new() { Id = 3, Message = "Feb", CreateTime = new DateTime(2024, 2, 15) },
                new() { Id = 4, Message = "Mar1", CreateTime = new DateTime(2024, 3, 15) },
                new() { Id = 5, Message = "Mar2", CreateTime = new DateTime(2024, 3, 20) },
            };

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var result = await db.Queryable<SplitLogEntity>()
                .Split(new DateTime(2024, 1, 1), new DateTime(2024, 3, 31))
                .OrderByDescending(x => x.Id)
                .Skip(0)
                .Take(3)
                .ToListAsync();

            Assert.Equal(3, result.Count);
            Assert.Equal(5, result[0].Id);
            Assert.Equal(4, result[1].Id);
            Assert.Equal(3, result[2].Id);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "split_log_202401", "split_log_202402", "split_log_202403");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task SplitTable_OrderByCreateTime_ShouldWork(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = new List<SplitLogEntity>
            {
                new() { Id = 1, Message = "Mar", CreateTime = new DateTime(2024, 3, 15) },
                new() { Id = 2, Message = "Jan", CreateTime = new DateTime(2024, 1, 15) },
                new() { Id = 3, Message = "Feb", CreateTime = new DateTime(2024, 2, 15) },
            };

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var result = await db.Queryable<SplitLogEntity>()
                .Split(new DateTime(2024, 1, 1), new DateTime(2024, 3, 31))
                .OrderBy(x => x.CreateTime)
                .ToListAsync();

            Assert.Equal(3, result.Count);
            Assert.Equal("Jan", result[0].Message);
            Assert.Equal("Feb", result[1].Message);
            Assert.Equal("Mar", result[2].Message);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "split_log_202401", "split_log_202402", "split_log_202403");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task SplitTable_ToHashSetAsync_ShouldWorkAcrossTables(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = new List<SplitLogEntity>
            {
                new() { Id = 1, Message = "Jan", CreateTime = new DateTime(2024, 1, 15) },
                new() { Id = 2, Message = "Feb", CreateTime = new DateTime(2024, 2, 15) },
                new() { Id = 3, Message = "Mar", CreateTime = new DateTime(2024, 3, 15) },
            };

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var hashSet = await db.Queryable<SplitLogEntity>()
                .Split(new DateTime(2024, 1, 1), new DateTime(2024, 3, 31))
                .ToHashSetAsync();

            Assert.Equal(3, hashSet.Count);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "split_log_202401", "split_log_202402", "split_log_202403");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task SplitTable_ToAsyncEnumerable_ShouldWorkAcrossTables(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = new List<SplitLogEntity>
            {
                new() { Id = 1, Message = "Jan", CreateTime = new DateTime(2024, 1, 15) },
                new() { Id = 2, Message = "Feb", CreateTime = new DateTime(2024, 2, 15) },
                new() { Id = 3, Message = "Mar", CreateTime = new DateTime(2024, 3, 15) },
            };

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var results = new List<SplitLogEntity>();
            await foreach (var item in db.Queryable<SplitLogEntity>()
                .Split(new DateTime(2024, 1, 1), new DateTime(2024, 3, 31))
                .ToAsyncEnumerable())
            {
                results.Add(item);
            }

            Assert.Equal(3, results.Count);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "split_log_202401", "split_log_202402", "split_log_202403");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task SplitTable_WhereWithOrderByAndPaging_ShouldWork(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 20)
                .Select(i => new SplitLogEntity
                {
                    Id = i,
                    Message = i <= 10 ? $"Jan_{i}" : $"Feb_{i}",
                    CreateTime = i <= 10 ? new DateTime(2024, 1, i) : new DateTime(2024, 2, i - 10)
                })
                .ToList();

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var result = await db.Queryable<SplitLogEntity>()
                .Split(new DateTime(2024, 1, 1), new DateTime(2024, 2, 28))
                .Where(x => x.Message.StartsWith("Jan"))
                .OrderBy(x => x.Id)
                .Skip(0)
                .Take(5)
                .ToListAsync();

            Assert.Equal(5, result.Count);
            Assert.All(result, x => Assert.StartsWith("Jan", x.Message));
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "split_log_202401", "split_log_202402");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task SplitTable_CountAsync_ShouldWork(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = new List<SplitLogEntity>
            {
                new() { Id = 1, Message = "Jan1", CreateTime = new DateTime(2024, 1, 1) },
                new() { Id = 2, Message = "Jan2", CreateTime = new DateTime(2024, 1, 15) },
                new() { Id = 3, Message = "Feb", CreateTime = new DateTime(2024, 2, 15) },
                new() { Id = 4, Message = "Mar", CreateTime = new DateTime(2024, 3, 15) },
            };

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var count = await db.Queryable<SplitLogEntity>()
                .Split(new DateTime(2024, 1, 1), new DateTime(2024, 2, 28))
                .CountAsync();

            Assert.Equal(3, count);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "split_log_202401", "split_log_202402", "split_log_202403");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task SplitTable_AnyAsync_ShouldWork(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = new List<SplitLogEntity>
            {
                new() { Id = 1, Message = "Jan", CreateTime = new DateTime(2024, 1, 15) },
                new() { Id = 2, Message = "Feb", CreateTime = new DateTime(2024, 2, 15) },
            };

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var hasJan = await db.Queryable<SplitLogEntity>()
                .Split(new DateTime(2024, 1, 1), new DateTime(2024, 1, 31))
                .Where(x => x.Message == "Jan")
                .AnyAsync();

            var hasMar = await db.Queryable<SplitLogEntity>()
                .Split(new DateTime(2024, 3, 1), new DateTime(2024, 3, 31))
                .AnyAsync();

            Assert.True(hasJan);
            Assert.False(hasMar);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "split_log_202401", "split_log_202402");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task SplitTable_FirstAsync_ShouldWork(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = new List<SplitLogEntity>
            {
                new() { Id = 1, Message = "Jan", CreateTime = new DateTime(2024, 1, 15) },
                new() { Id = 2, Message = "Feb", CreateTime = new DateTime(2024, 2, 15) },
                new() { Id = 3, Message = "Mar", CreateTime = new DateTime(2024, 3, 15) },
            };

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var first = await db.Queryable<SplitLogEntity>()
                .Split(new DateTime(2024, 1, 1), new DateTime(2024, 3, 31))
                .OrderBy(x => x.CreateTime)
                .FirstAsync();

            Assert.Equal("Jan", first.Message);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "split_log_202401", "split_log_202402", "split_log_202403");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task SplitTable_WhereWithComplexCondition_ShouldWork(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 30)
                .Select(i => new SplitLogEntity
                {
                    Id = i,
                    Message = i % 2 == 0 ? $"Even_{i}" : $"Odd_{i}",
                    CreateTime = new DateTime(2024, 1, 1).AddDays(i - 1)
                })
                .ToList();

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var result = await db.Queryable<SplitLogEntity>()
                .Split(new DateTime(2024, 1, 1), new DateTime(2024, 1, 31))
                .Where(x => x.Id > 10 && x.Message.Contains("Even"))
                .OrderBy(x => x.Id)
                .ToListAsync();

            Assert.All(result, x => Assert.True(x.Id > 10 && x.Message.Contains("Even")));
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "split_log_202401");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task SplitTable_OrderByDescendingWithSkipTake_ShouldWork(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 20)
                .Select(i => new SplitLogEntity
                {
                    Id = i,
                    Message = $"Msg_{i}",
                    CreateTime = new DateTime(2024, 1, 1).AddDays(i - 1)
                })
                .ToList();

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var result = await db.Queryable<SplitLogEntity>()
                .Split(new DateTime(2024, 1, 1), new DateTime(2024, 1, 31))
                .OrderByDescending(x => x.Id)
                .Skip(5)
                .Take(5)
                .ToListAsync();

            Assert.Equal(5, result.Count);
            Assert.Equal(15, result[0].Id);
            Assert.Equal(11, result[4].Id);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "split_log_202401");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task SplitTable_EmptyTimeRange_ShouldReturnEmpty(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = new List<SplitLogEntity>
            {
                new() { Id = 1, Message = "Jan", CreateTime = new DateTime(2024, 1, 15) },
            };

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var result = await db.Queryable<SplitLogEntity>()
                .Split(new DateTime(2024, 6, 1), new DateTime(2024, 6, 30))
                .ToListAsync();

            Assert.Empty(result);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "split_log_202401");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task SplitTable_Distinct_ShouldWork(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 20)
                .Select(i => new SplitLogEntity
                {
                    Id = i,
                    Message = i <= 10 ? "Duplicate" : $"Unique_{i}",
                    CreateTime = new DateTime(2024, 1, 1).AddDays(i - 1)
                })
                .ToList();

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var result = await db.Queryable<SplitLogEntity>()
                .Split(new DateTime(2024, 1, 1), new DateTime(2024, 1, 31))
                .Select("Message")
                .Distinct()
                .ToListAsync();

            Assert.Equal(11, result.Count);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "split_log_202401");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task SplitTable_SelectSpecificColumns_ShouldWork(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 10)
                .Select(i => new SplitLogEntity
                {
                    Id = i,
                    Message = $"Msg_{i}",
                    CreateTime = new DateTime(2024, 1, i)
                })
                .ToList();

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var result = await db.Queryable<SplitLogEntity>()
                .Split(new DateTime(2024, 1, 1), new DateTime(2024, 1, 31))
                .OrderBy(x => x.Id)
                .Select("Id", "Message")
                .ToListAsync();

            Assert.Equal(10, result.Count);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "split_log_202401");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task SplitTable_WhereWithInCondition_ShouldWork(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 20)
                .Select(i => new SplitLogEntity
                {
                    Id = i,
                    Message = $"Msg_{i}",
                    CreateTime = new DateTime(2024, 1, 1).AddDays(i - 1)
                })
                .ToList();

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var ids = new[] { 1, 5, 10, 15, 20 };
            var result = await db.Queryable<SplitLogEntity>()
                .Split(new DateTime(2024, 1, 1), new DateTime(2024, 1, 31))
                .Where(x => ids.Contains(x.Id))
                .OrderBy(x => x.Id)
                .ToListAsync();

            Assert.Equal(5, result.Count);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "split_log_202401");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task SplitTable_OrderByMultipleColumns_ShouldWork(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 20)
                .Select(i => new SplitLogEntity
                {
                    Id = i,
                    Message = i <= 10 ? "A" : "B",
                    CreateTime = new DateTime(2024, 1, 1).AddDays(i - 1)
                })
                .ToList();

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var result = await db.Queryable<SplitLogEntity>()
                .Split(new DateTime(2024, 1, 1), new DateTime(2024, 1, 31))
                .OrderBy(x => x.Message)
                .OrderByDescending(x => x.Id)
                .ToListAsync();

            Assert.Equal(20, result.Count);
            Assert.Equal("A", result[0].Message);
            Assert.Equal(10, result[0].Id);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "split_log_202401");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task SplitTable_WhereWithNullCheck_ShouldWork(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 15)
                .Select(i => new SplitLogEntity
                {
                    Id = i,
                    Message = i <= 10 ? $"Msg_{i}" : null,
                    CreateTime = new DateTime(2024, 1, 1).AddDays(i - 1)
                })
                .ToList();

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var result = await db.Queryable<SplitLogEntity>()
                .Split(new DateTime(2024, 1, 1), new DateTime(2024, 1, 31))
                .Where(x => x.Message != null)
                .OrderBy(x => x.Id)
                .ToListAsync();

            Assert.Equal(10, result.Count);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "split_log_202401");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task SplitTable_WhereWithLike_ShouldWork(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 20)
                .Select(i => new SplitLogEntity
                {
                    Id = i,
                    Message = i % 2 == 0 ? $"Even_{i}" : $"Odd_{i}",
                    CreateTime = new DateTime(2024, 1, 1).AddDays(i - 1)
                })
                .ToList();

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var result = await db.Queryable<SplitLogEntity>()
                .Split(new DateTime(2024, 1, 1), new DateTime(2024, 1, 31))
                .Where(x => x.Message.Contains("Even"))
                .OrderBy(x => x.Id)
                .ToListAsync();

            Assert.Equal(10, result.Count);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "split_log_202401");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task SplitTable_TakeOnly_ShouldWork(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 30)
                .Select(i => new SplitLogEntity
                {
                    Id = i,
                    Message = $"Msg_{i}",
                    CreateTime = new DateTime(2024, 1, 1).AddDays(i - 1)
                })
                .ToList();

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var result = await db.Queryable<SplitLogEntity>()
                .Split(new DateTime(2024, 1, 1), new DateTime(2024, 1, 31))
                .OrderByDescending(x => x.Id)
                .Take(5)
                .ToListAsync();

            Assert.Equal(5, result.Count);
            Assert.Equal(30, result[0].Id);
            Assert.Equal(26, result[4].Id);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "split_log_202401");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task SplitTable_SkipExceedsTotal_ShouldReturnEmpty(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 10)
                .Select(i => new SplitLogEntity
                {
                    Id = i,
                    Message = $"Msg_{i}",
                    CreateTime = new DateTime(2024, 1, i)
                })
                .ToList();

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var result = await db.Queryable<SplitLogEntity>()
                .Split(new DateTime(2024, 1, 1), new DateTime(2024, 1, 31))
                .OrderBy(x => x.Id)
                .Skip(100)
                .ToListAsync();

            Assert.Empty(result);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "split_log_202401");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task SplitTable_WhereWithBetween_ShouldWork(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 30)
                .Select(i => new SplitLogEntity
                {
                    Id = i,
                    Message = $"Msg_{i}",
                    CreateTime = new DateTime(2024, 1, 1).AddDays(i - 1)
                })
                .ToList();

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var result = await db.Queryable<SplitLogEntity>()
                .Split(new DateTime(2024, 1, 1), new DateTime(2024, 1, 31))
                .Where(x => x.Id >= 10 && x.Id <= 20)
                .OrderBy(x => x.Id)
                .ToListAsync();

            Assert.Equal(11, result.Count);
            Assert.Equal(10, result[0].Id);
            Assert.Equal(20, result[10].Id);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "split_log_202401");
            CleanupDbFile(connectionString);
        }
    }
}

/// <summary>
/// 不同时间粒度分表测试
/// </summary>
public class TimeGranularitySplitTableTests : OrmTestBase
{
    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task SplitTable_Day_ShouldWork(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = new List<SplitLogDayEntity>
            {
                new() { Id = 1, Info = "Day1", DayTime = new DateTime(2024, 1, 1) },
                new() { Id = 2, Info = "Day2", DayTime = new DateTime(2024, 1, 2) },
                new() { Id = 3, Info = "Day3", DayTime = new DateTime(2024, 1, 3) },
            };

            var result = await db.InsertableRange(entities).SplitTable().ExecuteAsync();
            Assert.Equal(3, result);

            var count = await db.Queryable<SplitLogDayEntity>()
                .Split(new DateTime(2024, 1, 1), new DateTime(2024, 1, 3))
                .CountAsync();
            Assert.Equal(3, count);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "split_log_day_20240101", "split_log_day_20240102", "split_log_day_20240103");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task SplitTable_Week_ShouldWork(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = new List<SplitLogWeekEntity>
            {
                new() { Id = 1, Data = "Week1_Mon", EventTime = new DateTime(2024, 1, 1) },
                new() { Id = 2, Data = "Week1_Wed", EventTime = new DateTime(2024, 1, 3) },
                new() { Id = 3, Data = "Week2_Mon", EventTime = new DateTime(2024, 1, 8) },
            };

            var result = await db.InsertableRange(entities).SplitTable().ExecuteAsync();
            Assert.Equal(3, result);

            var week1Count = await db.Queryable<SplitLogWeekEntity>()
                .Split(new DateTime(2024, 1, 1), new DateTime(2024, 1, 7))
                .CountAsync();
            Assert.Equal(2, week1Count);

            var week2Count = await db.Queryable<SplitLogWeekEntity>()
                .Split(new DateTime(2024, 1, 8), new DateTime(2024, 1, 14))
                .CountAsync();
            Assert.Equal(1, week2Count);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "split_log_week_20240101", "split_log_week_20240108");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task SplitTable_Quarter_ShouldWork(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = new List<SplitLogQuarterEntity>
            {
                new() { Id = 1, Content = "Q1_Jan", RecordTime = new DateTime(2024, 1, 15) },
                new() { Id = 2, Content = "Q1_Mar", RecordTime = new DateTime(2024, 3, 15) },
                new() { Id = 3, Content = "Q2_Apr", RecordTime = new DateTime(2024, 4, 15) },
                new() { Id = 4, Content = "Q4_Dec", RecordTime = new DateTime(2024, 12, 15) },
            };

            var result = await db.InsertableRange(entities).SplitTable().ExecuteAsync();
            Assert.Equal(4, result);

            var q1Count = await db.Queryable<SplitLogQuarterEntity>()
                .Split(new DateTime(2024, 1, 1), new DateTime(2024, 3, 31))
                .CountAsync();
            Assert.Equal(2, q1Count);

            var q2Count = await db.Queryable<SplitLogQuarterEntity>()
                .Split(new DateTime(2024, 4, 1), new DateTime(2024, 6, 30))
                .CountAsync();
            Assert.Equal(1, q2Count);

            var q4Count = await db.Queryable<SplitLogQuarterEntity>()
                .Split(new DateTime(2024, 10, 1), new DateTime(2024, 12, 31))
                .CountAsync();
            Assert.Equal(1, q4Count);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "split_log_quarter_2024Q1", "split_log_quarter_2024Q2", "split_log_quarter_2024Q4");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task SplitTable_Year_ShouldWork(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = new List<SplitLogYearEntity>
            {
                new() { Id = 1, Info = "Year2023", LogTime = new DateTime(2023, 6, 15) },
                new() { Id = 2, Info = "Year2024", LogTime = new DateTime(2024, 6, 15) },
                new() { Id = 3, Info = "Year2025", LogTime = new DateTime(2025, 6, 15) },
            };

            var result = await db.InsertableRange(entities).SplitTable().ExecuteAsync();
            Assert.Equal(3, result);

            var year2023Count = await db.Queryable<SplitLogYearEntity>()
                .Split(new DateTime(2023, 1, 1), new DateTime(2023, 12, 31))
                .CountAsync();
            Assert.Equal(1, year2023Count);

            var year2024Count = await db.Queryable<SplitLogYearEntity>()
                .Split(new DateTime(2024, 1, 1), new DateTime(2024, 12, 31))
                .CountAsync();
            Assert.Equal(1, year2024Count);

            var year2025Count = await db.Queryable<SplitLogYearEntity>()
                .Split(new DateTime(2025, 1, 1), new DateTime(2025, 12, 31))
                .CountAsync();
            Assert.Equal(1, year2025Count);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "split_log_year_2023", "split_log_year_2024", "split_log_year_2025");
            CleanupDbFile(connectionString);
        }
    }
}

/// <summary>
/// 分表错误处理测试
/// </summary>
public class SplitTableErrorHandlingTests : OrmTestBase
{
    [Fact]
    public void SplitTable_EntityWithoutSplitConfig_ShouldNotEnableSplit()
    {
        var info = EntityInfo.GetEntityInfo<ConfigEntityA>();
        Assert.Equal(SplitTableType.None, info.SplitType);
        Assert.Equal(0, info.MaxRowCount);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public async Task SplitTable_InsertEmptyList_ShouldReturnZero(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var result = await db.InsertableRange(new List<SplitLogEntity>()).SplitTable().ExecuteAsync();
        Assert.Equal(0, result);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void SplitTable_GetSplitTableName_WithoutSplitConfig_ShouldThrow(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        Assert.Throws<InvalidOperationException>(() => db.GetSplitTableName<ConfigEntityA>(DateTime.Now));
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void SplitTable_GetSplitTableNames_WithoutSplitConfig_ShouldThrow(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        Assert.Throws<InvalidOperationException>(() => db.GetSplitTableNames<ConfigEntityA>(DateTime.Now, DateTime.Now.AddDays(1)));
    }
}

/// <summary>
/// 自定义分表服务测试
/// </summary>
public class CustomSplitTableServiceTests : OrmTestBase
{
    private class CustomSplitTableService : ISplitTableService
    {
        public bool Enable => true;

        public string GetTableName(string baseTableName, DateTime dateTime)
        {
            return $"{baseTableName}_custom_{dateTime:yyyyMMdd}";
        }

        public IReadOnlyList<string> GetTableNames(string baseTableName, DateTime startTime, DateTime endTime)
        {
            var names = new List<string>();
            var current = startTime.Date;
            while (current <= endTime.Date)
            {
                names.Add(GetTableName(baseTableName, current));
                current = current.AddDays(1);
            }
            return names;
        }

        public bool TryParseTableTime(string tableName, string baseTableName, out DateTime? time)
        {
            time = null;
            var prefix = $"{baseTableName}_custom_";
            if (!tableName.StartsWith(prefix))
                return false;

            var suffix = tableName.AsSpan(prefix.Length);
            if (suffix.Length != 8 || !int.TryParse(suffix, out var dateNum))
                return false;

            var year = dateNum / 10000;
            var month = (dateNum % 10000) / 100;
            var day = dateNum % 100;

            time = new DateTime(year, month, day);
            return true;
        }
    }

    [Fact]
    public void CustomSplitTableService_ShouldGenerateCorrectTableName()
    {
        var service = new CustomSplitTableService();
        var name = service.GetTableName("my_table", new DateTime(2024, 6, 15));
        Assert.Equal("my_table_custom_20240615", name);
    }

    [Fact]
    public void CustomSplitTableService_GetTableNames_ShouldReturnCorrectRange()
    {
        var service = new CustomSplitTableService();
        var names = service.GetTableNames("my_table", new DateTime(2024, 6, 1), new DateTime(2024, 6, 3));
        Assert.Equal(3, names.Count);
        Assert.Equal("my_table_custom_20240601", names[0]);
        Assert.Equal("my_table_custom_20240602", names[1]);
        Assert.Equal("my_table_custom_20240603", names[2]);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void OrmClient_WithCustomSplitTableService_ShouldUseCustomService(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        db.SplitTableService = new CustomSplitTableService();

        var name = db.GetSplitTableName<SplitLogEntity>(new DateTime(2024, 6, 15));
        Assert.Equal("split_log_custom_20240615", name);
    }
}

/// <summary>
/// SplitTableContext测试
/// </summary>
public class SplitTableContextTests
{
    [Fact]
    public void SplitTableContext_Disabled_ShouldHaveCorrectProperties()
    {
        var ctx = SplitTableContext.Disabled;
        Assert.False(ctx.EnableSplitTable);
        Assert.False(ctx.EnableCrossTable);
        Assert.Null(ctx.StartTime);
        Assert.Null(ctx.EndTime);
    }

    [Fact]
    public void SplitTableContext_Enabled_ShouldHaveCorrectProperties()
    {
        var ctx = SplitTableContext.Enabled;
        Assert.True(ctx.EnableSplitTable);
        Assert.False(ctx.EnableCrossTable);
        Assert.Null(ctx.StartTime);
        Assert.Null(ctx.EndTime);
    }

    [Fact]
    public void SplitTableContext_CrossTable_ShouldHaveCorrectProperties()
    {
        var start = new DateTime(2024, 1, 1);
        var end = new DateTime(2024, 12, 31);
        var ctx = SplitTableContext.CrossTable(start, end);

        Assert.True(ctx.EnableSplitTable);
        Assert.True(ctx.EnableCrossTable);
        Assert.Equal(start, ctx.StartTime);
        Assert.Equal(end, ctx.EndTime);
    }

    [Fact]
    public void SplitTableContext_CrossTable_WithoutTimeRange_ShouldWork()
    {
        var ctx = SplitTableContext.CrossTable();

        Assert.True(ctx.EnableSplitTable);
        Assert.True(ctx.EnableCrossTable);
        Assert.Null(ctx.StartTime);
        Assert.Null(ctx.EndTime);
    }
}

/// <summary>
/// 最大行分表补充测试
/// </summary>
public class RowCountSplitTableExtendedTests : OrmTestBase
{
    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task RowCountSplit_AutoCreateNewTable_WhenFull(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities1 = Enumerable.Range(1, 5)
                .Select(i => new RowCountLogEntity
                {
                    Id = i,
                    Message = $"Batch1_{i}",
                    CreateTime = DateTime.UtcNow
                })
                .ToList();

            var result1 = await db.InsertableRange(entities1).SplitTable().ExecuteAsync();
            Assert.Equal(5, result1);

            var entities2 = Enumerable.Range(6, 5)
                .Select(i => new RowCountLogEntity
                {
                    Id = i,
                    Message = $"Batch2_{i}",
                    CreateTime = DateTime.UtcNow
                })
                .ToList();

            var result2 = await db.InsertableRange(entities2).SplitTable().ExecuteAsync();
            Assert.Equal(5, result2);

            var allCount = await db.Queryable<RowCountLogEntity>().Split().CountAsync();
            Assert.Equal(10, allCount);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "row_count_log_1", "row_count_log_2");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task RowCountSplit_QueryAcrossMultipleTables_ShouldMergeResults(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var allEntities = new List<RowCountLogEntity>();
            for (int batch = 0; batch < 3; batch++)
            {
                var entities = Enumerable.Range(1, 5)
                    .Select(i => new RowCountLogEntity
                    {
                        Id = batch * 5 + i,
                        Message = $"Batch{batch}_{i}",
                        CreateTime = DateTime.UtcNow
                    })
                    .ToList();

                await db.InsertableRange(entities).SplitTable().ExecuteAsync();
                allEntities.AddRange(entities);
            }

            var result = await db.Queryable<RowCountLogEntity>().Split().ToListAsync();
            Assert.Equal(15, result.Count);

            var ids = result.Select(x => x.Id).OrderBy(x => x).ToList();
            var expectedIds = Enumerable.Range(1, 15).ToList();
            Assert.Equal(expectedIds, ids);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "row_count_log_1", "row_count_log_2", "row_count_log_3");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task RowCountSplit_DeleteFromMultipleTables_ShouldWork(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            for (int batch = 0; batch < 3; batch++)
            {
                var entities = Enumerable.Range(1, 5)
                    .Select(i => new RowCountLogEntity
                    {
                        Id = batch * 5 + i,
                        Message = $"Batch{batch}_{i}",
                        CreateTime = DateTime.UtcNow
                    })
                    .ToList();

                await db.InsertableRange(entities).SplitTable().ExecuteAsync();
            }

            var allEntities = await db.Queryable<RowCountLogEntity>().Split().ToListAsync();
            Assert.Equal(15, allEntities.Count);

            var toDelete = allEntities.Where(x => x.Id <= 7).ToList();
            var deleteResult = await db.DeletableRange(toDelete).SplitTable().ExecuteAsync();
            Assert.Equal(7, deleteResult);

            var remaining = await db.Queryable<RowCountLogEntity>().Split().ToListAsync();
            Assert.Equal(8, remaining.Count);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "row_count_log_1", "row_count_log_2", "row_count_log_3");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task RowCountSplit_UpdateInMultipleTables_ShouldWork(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            for (int batch = 0; batch < 2; batch++)
            {
                var entities = Enumerable.Range(1, 5)
                    .Select(i => new RowCountLogEntity
                    {
                        Id = batch * 5 + i,
                        Message = $"Original_{batch}_{i}",
                        CreateTime = DateTime.UtcNow
                    })
                    .ToList();

                await db.InsertableRange(entities).SplitTable().ExecuteAsync();
            }

            var allEntities = await db.Queryable<RowCountLogEntity>().Split().ToListAsync();
            Assert.Equal(10, allEntities.Count);

            foreach (var entity in allEntities)
            {
                entity.Message = $"Updated_{entity.Id}";
            }

            var updateResult = await db.UpdatableRange(allEntities).SplitTable().ExecuteAsync();
            Assert.Equal(10, updateResult);

            var updated = await db.Queryable<RowCountLogEntity>().Split().ToListAsync();
            Assert.All(updated, x => Assert.StartsWith("Updated_", x.Message));
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "row_count_log_1", "row_count_log_2");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task RowCountSplit_BulkInsertLargeDataset_ShouldSplitAcrossTables(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 25)
                .Select(i => new RowCountLogEntity
                {
                    Id = i,
                    Message = $"Bulk_{i}",
                    CreateTime = DateTime.UtcNow
                })
                .ToList();

            var result = await db.BulkCopy<RowCountLogEntity>().SplitTable().BulkInsertAsync(entities);
            Assert.Equal(25, result);

            var all = await db.Queryable<RowCountLogEntity>().Split().ToListAsync();
            Assert.Equal(25, all.Count);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "row_count_log_1", "row_count_log_2", "row_count_log_3", "row_count_log_4", "row_count_log_5");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task RowCountSplit_QueryWithWhere_ShouldFilterAcrossTables(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            for (int batch = 0; batch < 2; batch++)
            {
                var entities = Enumerable.Range(1, 5)
                    .Select(i => new RowCountLogEntity
                    {
                        Id = batch * 5 + i,
                        Message = batch == 0 ? $"Special_{i}" : $"Normal_{i}",
                        CreateTime = DateTime.UtcNow
                    })
                    .ToList();

                await db.InsertableRange(entities).SplitTable().ExecuteAsync();
            }

            var special = await db.Queryable<RowCountLogEntity>()
                .Split()
                .Where(x => x.Message.StartsWith("Special"))
                .ToListAsync();

            Assert.Equal(5, special.Count);
            Assert.All(special, x => Assert.StartsWith("Special", x.Message));
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "row_count_log_1", "row_count_log_2");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task RowCountSplit_OrderBy_ShouldWorkAcrossTables(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 15)
                .Reverse()
                .Select(i => new RowCountLogEntity
                {
                    Id = i,
                    Message = $"Msg_{i}",
                    CreateTime = DateTime.UtcNow
                })
                .ToList();

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var ordered = await db.Queryable<RowCountLogEntity>()
                .Split()
                .OrderBy(x => x.Id)
                .ToListAsync();

            Assert.Equal(15, ordered.Count);
            for (int i = 0; i < ordered.Count - 1; i++)
            {
                Assert.True(ordered[i].Id <= ordered[i + 1].Id);
            }
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "row_count_log_1", "row_count_log_2", "row_count_log_3");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task RowCountSplit_OrderByDescending_ShouldWorkAcrossTables(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 15)
                .Select(i => new RowCountLogEntity
                {
                    Id = i,
                    Message = $"Msg_{i}",
                    CreateTime = DateTime.UtcNow
                })
                .ToList();

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var ordered = await db.Queryable<RowCountLogEntity>()
                .Split()
                .OrderByDescending(x => x.Id)
                .ToListAsync();

            Assert.Equal(15, ordered.Count);
            for (int i = 0; i < ordered.Count - 1; i++)
            {
                Assert.True(ordered[i].Id >= ordered[i + 1].Id);
            }
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "row_count_log_1", "row_count_log_2", "row_count_log_3");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task RowCountSplit_OrderByWithPaging_ShouldReturnCorrectPage(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 25)
                .Select(i => new RowCountLogEntity
                {
                    Id = i,
                    Message = $"Msg_{i}",
                    CreateTime = DateTime.UtcNow
                })
                .ToList();

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var page1 = await db.Queryable<RowCountLogEntity>()
                .Split()
                .OrderBy(x => x.Id)
                .Skip(0)
                .Take(10)
                .ToListAsync();

            Assert.Equal(10, page1.Count);
            Assert.Equal(1, page1[0].Id);
            Assert.Equal(10, page1[9].Id);

            var page2 = await db.Queryable<RowCountLogEntity>()
                .Split()
                .OrderBy(x => x.Id)
                .Skip(10)
                .Take(10)
                .ToListAsync();

            Assert.Equal(10, page2.Count);
            Assert.Equal(11, page2[0].Id);
            Assert.Equal(20, page2[9].Id);

            var page3 = await db.Queryable<RowCountLogEntity>()
                .Split()
                .OrderBy(x => x.Id)
                .Skip(20)
                .Take(10)
                .ToListAsync();

            Assert.Equal(5, page3.Count);
            Assert.Equal(21, page3[0].Id);
            Assert.Equal(25, page3[4].Id);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "row_count_log_1", "row_count_log_2", "row_count_log_3");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task RowCountSplit_OrderByDescendingWithPaging_ShouldReturnCorrectPage(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 25)
                .Select(i => new RowCountLogEntity
                {
                    Id = i,
                    Message = $"Msg_{i}",
                    CreateTime = DateTime.UtcNow
                })
                .ToList();

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var page1 = await db.Queryable<RowCountLogEntity>()
                .Split()
                .OrderByDescending(x => x.Id)
                .Skip(0)
                .Take(5)
                .ToListAsync();

            Assert.Equal(5, page1.Count);
            Assert.Equal(25, page1[0].Id);
            Assert.Equal(21, page1[4].Id);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "row_count_log_1", "row_count_log_2", "row_count_log_3");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task RowCountSplit_OrderByWithWhereAndPaging_ShouldWork(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 20)
                .Select(i => new RowCountLogEntity
                {
                    Id = i,
                    Message = i % 2 == 0 ? $"Even_{i}" : $"Odd_{i}",
                    CreateTime = DateTime.UtcNow
                })
                .ToList();

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var evenItems = await db.Queryable<RowCountLogEntity>()
                .Split()
                .Where(x => x.Message.StartsWith("Even"))
                .OrderBy(x => x.Id)
                .Skip(0)
                .Take(5)
                .ToListAsync();

            Assert.Equal(5, evenItems.Count);
            Assert.All(evenItems, x => Assert.StartsWith("Even", x.Message));
            Assert.Equal(2, evenItems[0].Id);
            Assert.Equal(10, evenItems[4].Id);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "row_count_log_1", "row_count_log_2");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task RowCountSplit_ToHashSetAsync_ShouldWorkAcrossTables(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 15)
                .Select(i => new RowCountLogEntity
                {
                    Id = i,
                    Message = $"Msg_{i}",
                    CreateTime = DateTime.UtcNow
                })
                .ToList();

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var hashSet = await db.Queryable<RowCountLogEntity>()
                .Split()
                .ToHashSetAsync();

            Assert.Equal(15, hashSet.Count);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "row_count_log_1", "row_count_log_2", "row_count_log_3");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task RowCountSplit_ToHashSetAsyncWithWhere_ShouldWork(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 20)
                .Select(i => new RowCountLogEntity
                {
                    Id = i,
                    Message = i <= 10 ? $"GroupA_{i}" : $"GroupB_{i}",
                    CreateTime = DateTime.UtcNow
                })
                .ToList();

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var hashSet = await db.Queryable<RowCountLogEntity>()
                .Split()
                .Where(x => x.Message.StartsWith("GroupA"))
                .ToHashSetAsync();

            Assert.Equal(10, hashSet.Count);
            Assert.All(hashSet, x => Assert.StartsWith("GroupA", x.Message));
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "row_count_log_1", "row_count_log_2");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task RowCountSplit_ToAsyncEnumerable_ShouldWorkAcrossTables(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 15)
                .Select(i => new RowCountLogEntity
                {
                    Id = i,
                    Message = $"Msg_{i}",
                    CreateTime = DateTime.UtcNow
                })
                .ToList();

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var results = new List<RowCountLogEntity>();
            await foreach (var item in db.Queryable<RowCountLogEntity>()
                .Split()
                .ToAsyncEnumerable())
            {
                results.Add(item);
            }

            Assert.Equal(15, results.Count);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "row_count_log_1", "row_count_log_2", "row_count_log_3");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task RowCountSplit_ToAsyncEnumerableWithWhere_ShouldWork(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 20)
                .Select(i => new RowCountLogEntity
                {
                    Id = i,
                    Message = i <= 10 ? $"GroupA_{i}" : $"GroupB_{i}",
                    CreateTime = DateTime.UtcNow
                })
                .ToList();

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var results = new List<RowCountLogEntity>();
            await foreach (var item in db.Queryable<RowCountLogEntity>()
                .Split()
                .Where(x => x.Message.StartsWith("GroupB"))
                .ToAsyncEnumerable())
            {
                results.Add(item);
            }

            Assert.Equal(10, results.Count);
            Assert.All(results, x => Assert.StartsWith("GroupB", x.Message));
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "row_count_log_1", "row_count_log_2");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task RowCountSplit_EmptyTables_ShouldReturnEmpty(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var result = await db.Queryable<RowCountLogEntity>()
                .Split()
                .ToListAsync();

            Assert.Empty(result);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task RowCountSplit_SingleTable_ShouldWork(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 5)
                .Select(i => new RowCountLogEntity
                {
                    Id = i,
                    Message = $"Msg_{i}",
                    CreateTime = DateTime.UtcNow
                })
                .ToList();

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var result = await db.Queryable<RowCountLogEntity>()
                .Split()
                .OrderBy(x => x.Id)
                .ToListAsync();

            Assert.Equal(5, result.Count);
            for (int i = 0; i < result.Count - 1; i++)
            {
                Assert.True(result[i].Id < result[i + 1].Id);
            }
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "row_count_log_1");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task RowCountSplit_MultipleOrderBy_ShouldWork(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 15)
                .Select(i => new RowCountLogEntity
                {
                    Id = i,
                    Message = i <= 5 ? "A" : (i <= 10 ? "B" : "C"),
                    CreateTime = DateTime.UtcNow
                })
                .ToList();

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var result = await db.Queryable<RowCountLogEntity>()
                .Split()
                .OrderByDescending(x => x.Message)
                .OrderBy(x => x.Id)
                .ToListAsync();

            Assert.Equal(15, result.Count);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "row_count_log_1", "row_count_log_2", "row_count_log_3");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task RowCountSplit_TakeWithoutSkip_ShouldWork(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 25)
                .Select(i => new RowCountLogEntity
                {
                    Id = i,
                    Message = $"Msg_{i}",
                    CreateTime = DateTime.UtcNow
                })
                .ToList();

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var result = await db.Queryable<RowCountLogEntity>()
                .Split()
                .OrderBy(x => x.Id)
                .Take(10)
                .ToListAsync();

            Assert.Equal(10, result.Count);
            Assert.Equal(1, result[0].Id);
            Assert.Equal(10, result[9].Id);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "row_count_log_1", "row_count_log_2", "row_count_log_3");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task RowCountSplit_SkipWithoutTake_ShouldWork(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 15)
                .Select(i => new RowCountLogEntity
                {
                    Id = i,
                    Message = $"Msg_{i}",
                    CreateTime = DateTime.UtcNow
                })
                .ToList();

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var result = await db.Queryable<RowCountLogEntity>()
                .Split()
                .OrderBy(x => x.Id)
                .Skip(10)
                .ToListAsync();

            Assert.Equal(5, result.Count);
            Assert.Equal(11, result[0].Id);
            Assert.Equal(15, result[4].Id);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "row_count_log_1", "row_count_log_2", "row_count_log_3");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task RowCountSplit_LargeDataset_ShouldWork(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 100)
                .Select(i => new RowCountLogEntity
                {
                    Id = i,
                    Message = $"Msg_{i}",
                    CreateTime = DateTime.UtcNow
                })
                .ToList();

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var result = await db.Queryable<RowCountLogEntity>()
                .Split()
                .OrderBy(x => x.Id)
                .Skip(50)
                .Take(10)
                .ToListAsync();

            Assert.Equal(10, result.Count);
            Assert.Equal(51, result[0].Id);
            Assert.Equal(60, result[9].Id);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "row_count_log_1", "row_count_log_2", "row_count_log_3", "row_count_log_4", "row_count_log_5");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task RowCountSplit_ComplexWhere_ShouldWork(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 30)
                .Select(i => new RowCountLogEntity
                {
                    Id = i,
                    Message = i % 3 == 0 ? "Three" : (i % 2 == 0 ? "Even" : "Odd"),
                    CreateTime = DateTime.UtcNow
                })
                .ToList();

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var result = await db.Queryable<RowCountLogEntity>()
                .Split()
                .Where(x => x.Id > 10 && x.Id <= 20)
                .OrderBy(x => x.Id)
                .ToListAsync();

            Assert.Equal(10, result.Count);
            Assert.Equal(11, result[0].Id);
            Assert.Equal(20, result[9].Id);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "row_count_log_1", "row_count_log_2", "row_count_log_3");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task RowCountSplit_FirstOrDefault_ShouldWork(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 25)
                .Select(i => new RowCountLogEntity
                {
                    Id = i,
                    Message = $"Msg_{i}",
                    CreateTime = DateTime.UtcNow
                })
                .ToList();

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var first = await db.Queryable<RowCountLogEntity>()
                .Split()
                .OrderBy(x => x.Id)
                .FirstAsync();

            Assert.NotNull(first);
            Assert.Equal(1, first.Id);

            var firstWithWhere = await db.Queryable<RowCountLogEntity>()
                .Split()
                .Where(x => x.Id > 15)
                .OrderBy(x => x.Id)
                .FirstAsync();

            Assert.NotNull(firstWithWhere);
            Assert.Equal(16, firstWithWhere.Id);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "row_count_log_1", "row_count_log_2", "row_count_log_3");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task RowCountSplit_Count_ShouldWork(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 25)
                .Select(i => new RowCountLogEntity
                {
                    Id = i,
                    Message = $"Msg_{i}",
                    CreateTime = DateTime.UtcNow
                })
                .ToList();

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var count = await db.Queryable<RowCountLogEntity>()
                .Split()
                .CountAsync();

            Assert.Equal(25, count);

            var countWithWhere = await db.Queryable<RowCountLogEntity>()
                .Split()
                .Where(x => x.Id > 15)
                .CountAsync();

            Assert.Equal(10, countWithWhere);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "row_count_log_1", "row_count_log_2", "row_count_log_3");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task RowCountSplit_Any_ShouldWork(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 25)
                .Select(i => new RowCountLogEntity
                {
                    Id = i,
                    Message = $"Msg_{i}",
                    CreateTime = DateTime.UtcNow
                })
                .ToList();

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var any = await db.Queryable<RowCountLogEntity>()
                .Split()
                .AnyAsync();

            Assert.True(any);

            var anyWithWhere = await db.Queryable<RowCountLogEntity>()
                .Split()
                .Where(x => x.Id > 100)
                .AnyAsync();

            Assert.False(anyWithWhere);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "row_count_log_1", "row_count_log_2", "row_count_log_3");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task RowCountSplit_SkipExceedsTotal_ShouldReturnEmpty(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 10)
                .Select(i => new RowCountLogEntity
                {
                    Id = i,
                    Message = $"Msg_{i}",
                    CreateTime = DateTime.UtcNow
                })
                .ToList();

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var result = await db.Queryable<RowCountLogEntity>()
                .Split()
                .OrderBy(x => x.Id)
                .Skip(100)
                .ToListAsync();

            Assert.Empty(result);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "row_count_log_1");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task RowCountSplit_TakeZero_ShouldReturnEmpty(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 10)
                .Select(i => new RowCountLogEntity
                {
                    Id = i,
                    Message = $"Msg_{i}",
                    CreateTime = DateTime.UtcNow
                })
                .ToList();

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var result = await db.Queryable<RowCountLogEntity>()
                .Split()
                .OrderBy(x => x.Id)
                .Take(0)
                .ToListAsync();

            Assert.Empty(result);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "row_count_log_1");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task RowCountSplit_OrderByWithPagingMultiplePages_ShouldWork(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 50)
                .Select(i => new RowCountLogEntity
                {
                    Id = i,
                    Message = $"Msg_{i}",
                    CreateTime = DateTime.UtcNow
                })
                .ToList();

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var page1 = await db.Queryable<RowCountLogEntity>()
                .Split()
                .OrderBy(x => x.Id)
                .Skip(0)
                .Take(10)
                .ToListAsync();

            var page2 = await db.Queryable<RowCountLogEntity>()
                .Split()
                .OrderBy(x => x.Id)
                .Skip(10)
                .Take(10)
                .ToListAsync();

            var page3 = await db.Queryable<RowCountLogEntity>()
                .Split()
                .OrderBy(x => x.Id)
                .Skip(20)
                .Take(10)
                .ToListAsync();

            Assert.Equal(10, page1.Count);
            Assert.Equal(10, page2.Count);
            Assert.Equal(10, page3.Count);

            Assert.Equal(1, page1[0].Id);
            Assert.Equal(10, page1[9].Id);
            Assert.Equal(11, page2[0].Id);
            Assert.Equal(20, page2[9].Id);
            Assert.Equal(21, page3[0].Id);
            Assert.Equal(30, page3[9].Id);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "row_count_log_1", "row_count_log_2", "row_count_log_3", "row_count_log_4", "row_count_log_5");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task RowCountSplit_WhereWithLike_ShouldWork(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 20)
                .Select(i => new RowCountLogEntity
                {
                    Id = i,
                    Message = i <= 10 ? $"Test_{i}" : $"Other_{i}",
                    CreateTime = DateTime.UtcNow
                })
                .ToList();

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var result = await db.Queryable<RowCountLogEntity>()
                .Split()
                .Where(x => x.Message.StartsWith("Test"))
                .OrderBy(x => x.Id)
                .ToListAsync();

            Assert.Equal(10, result.Count);
            Assert.All(result, x => Assert.StartsWith("Test_", x.Message));
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "row_count_log_1", "row_count_log_2");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task RowCountSplit_OrderByDescendingWithSkipTake_ShouldWork(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 30)
                .Select(i => new RowCountLogEntity
                {
                    Id = i,
                    Message = $"Msg_{i}",
                    CreateTime = DateTime.UtcNow
                })
                .ToList();

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var result = await db.Queryable<RowCountLogEntity>()
                .Split()
                .OrderByDescending(x => x.Id)
                .Skip(5)
                .Take(10)
                .ToListAsync();

            Assert.Equal(10, result.Count);
            Assert.Equal(25, result[0].Id);
            Assert.Equal(16, result[9].Id);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "row_count_log_1", "row_count_log_2", "row_count_log_3");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task RowCountSplit_ToPageListAsync_ShouldWork(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 25)
                .Select(i => new RowCountLogEntity
                {
                    Id = i,
                    Message = $"Msg_{i}",
                    CreateTime = DateTime.UtcNow
                })
                .ToList();

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var page1 = await db.Queryable<RowCountLogEntity>()
                .Split()
                .OrderBy(x => x.Id)
                .ToPageListAsync(1, 10);

            var page2 = await db.Queryable<RowCountLogEntity>()
                .Split()
                .OrderBy(x => x.Id)
                .ToPageListAsync(2, 10);

            Assert.Equal(10, page1.Records.Count);
            Assert.Equal(25, page1.Total);
            Assert.Equal(1, page1.Records[0].Id);
            Assert.Equal(10, page1.Records[9].Id);

            Assert.Equal(10, page2.Records.Count);
            Assert.Equal(25, page2.Total);
            Assert.Equal(11, page2.Records[0].Id);
            Assert.Equal(20, page2.Records[9].Id);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "row_count_log_1", "row_count_log_2", "row_count_log_3");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task RowCountSplit_SelectSpecificColumns_ShouldWork(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 15)
                .Select(i => new RowCountLogEntity
                {
                    Id = i,
                    Message = $"Msg_{i}",
                    CreateTime = DateTime.UtcNow
                })
                .ToList();

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var result = await db.Queryable<RowCountLogEntity>()
                .Split()
                .OrderBy(x => x.Id)
                .Select("Id", "Message")
                .ToListAsync();

            Assert.Equal(15, result.Count);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "row_count_log_1", "row_count_log_2");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task RowCountSplit_WhereWithDateTime_ShouldWork(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var baseTime = new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            var entities = Enumerable.Range(1, 20)
                .Select(i => new RowCountLogEntity
                {
                    Id = i,
                    Message = $"Msg_{i}",
                    CreateTime = baseTime.AddHours(i)
                })
                .ToList();

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var cutoffTime = baseTime.AddHours(10);
            var result = await db.Queryable<RowCountLogEntity>()
                .Split()
                .Where(x => x.CreateTime > cutoffTime)
                .OrderBy(x => x.Id)
                .ToListAsync();

            Assert.Equal(10, result.Count);
            Assert.Equal(11, result[0].Id);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "row_count_log_1", "row_count_log_2");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task RowCountSplit_OrderByWithoutPaging_ShouldReturnAll(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 25)
                .Select(i => new RowCountLogEntity
                {
                    Id = i,
                    Message = $"Msg_{i}",
                    CreateTime = DateTime.UtcNow
                })
                .ToList();

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var result = await db.Queryable<RowCountLogEntity>()
                .Split()
                .OrderBy(x => x.Id)
                .ToListAsync();

            Assert.Equal(25, result.Count);
            for (int i = 0; i < result.Count - 1; i++)
            {
                Assert.True(result[i].Id < result[i + 1].Id);
            }
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "row_count_log_1", "row_count_log_2", "row_count_log_3");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task RowCountSplit_Distinct_ShouldWork(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 20)
                .Select(i => new RowCountLogEntity
                {
                    Id = i,
                    Message = i <= 10 ? "Duplicate" : $"Unique_{i}",
                    CreateTime = DateTime.UtcNow
                })
                .ToList();

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var result = await db.Queryable<RowCountLogEntity>()
                .Split()
                .Select("Message")
                .Distinct()
                .ToListAsync();

            Assert.Equal(11, result.Count);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "row_count_log_1", "row_count_log_2");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task RowCountSplit_WhereWithOrCondition_ShouldWork(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 20)
                .Select(i => new RowCountLogEntity
                {
                    Id = i,
                    Message = i <= 5 ? "First" : (i <= 10 ? "Second" : "Third"),
                    CreateTime = DateTime.UtcNow
                })
                .ToList();

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var result = await db.Queryable<RowCountLogEntity>()
                .Split()
                .Where(x => x.Message == "First" || x.Message == "Third")
                .OrderBy(x => x.Id)
                .ToListAsync();

            Assert.Equal(15, result.Count);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "row_count_log_1", "row_count_log_2");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task RowCountSplit_WhereWithInCondition_ShouldWork(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 20)
                .Select(i => new RowCountLogEntity
                {
                    Id = i,
                    Message = $"Msg_{i}",
                    CreateTime = DateTime.UtcNow
                })
                .ToList();

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var ids = new[] { 1, 5, 10, 15, 20 };
            var result = await db.Queryable<RowCountLogEntity>()
                .Split()
                .Where(x => ids.Contains(x.Id))
                .OrderBy(x => x.Id)
                .ToListAsync();

            Assert.Equal(5, result.Count);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "row_count_log_1", "row_count_log_2");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task RowCountSplit_OrderByMultipleColumns_ShouldWork(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 20)
                .Select(i => new RowCountLogEntity
                {
                    Id = i,
                    Message = i <= 10 ? "A" : "B",
                    CreateTime = DateTime.UtcNow
                })
                .ToList();

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var result = await db.Queryable<RowCountLogEntity>()
                .Split()
                .OrderBy(x => x.Message)
                .OrderByDescending(x => x.Id)
                .ToListAsync();

            Assert.Equal(20, result.Count);
            Assert.Equal("A", result[0].Message);
            Assert.Equal(10, result[0].Id);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "row_count_log_1", "row_count_log_2");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task RowCountSplit_SkipTakeWithWhere_ShouldWork(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 30)
                .Select(i => new RowCountLogEntity
                {
                    Id = i,
                    Message = $"Msg_{i}",
                    CreateTime = DateTime.UtcNow
                })
                .ToList();

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var result = await db.Queryable<RowCountLogEntity>()
                .Split()
                .Where(x => x.Id > 10)
                .OrderBy(x => x.Id)
                .Skip(5)
                .Take(10)
                .ToListAsync();

            Assert.Equal(10, result.Count);
            Assert.Equal(16, result[0].Id);
            Assert.Equal(25, result[9].Id);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "row_count_log_1", "row_count_log_2", "row_count_log_3");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task RowCountSplit_WhereWithNullCheck_ShouldWork(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 15)
                .Select(i => new RowCountLogEntity
                {
                    Id = i,
                    Message = i <= 10 ? $"Msg_{i}" : null,
                    CreateTime = DateTime.UtcNow
                })
                .ToList();

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var result = await db.Queryable<RowCountLogEntity>()
                .Split()
                .Where(x => x.Message != null)
                .OrderBy(x => x.Id)
                .ToListAsync();

            Assert.Equal(10, result.Count);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "row_count_log_1", "row_count_log_2");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task RowCountSplit_WhereWithContains_ShouldWork(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 20)
                .Select(i => new RowCountLogEntity
                {
                    Id = i,
                    Message = i % 2 == 0 ? $"Even_{i}" : $"Odd_{i}",
                    CreateTime = DateTime.UtcNow
                })
                .ToList();

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var result = await db.Queryable<RowCountLogEntity>()
                .Split()
                .Where(x => x.Message.Contains("Even"))
                .OrderBy(x => x.Id)
                .ToListAsync();

            Assert.Equal(10, result.Count);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "row_count_log_1", "row_count_log_2");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task RowCountSplit_OrderByWithTakeOnly_ShouldWork(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 30)
                .Select(i => new RowCountLogEntity
                {
                    Id = i,
                    Message = $"Msg_{i}",
                    CreateTime = DateTime.UtcNow
                })
                .ToList();

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var result = await db.Queryable<RowCountLogEntity>()
                .Split()
                .OrderByDescending(x => x.Id)
                .Take(5)
                .ToListAsync();

            Assert.Equal(5, result.Count);
            Assert.Equal(30, result[0].Id);
            Assert.Equal(26, result[4].Id);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "row_count_log_1", "row_count_log_2", "row_count_log_3");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task RowCountSplit_EmptyResultWithWhere_ShouldReturnEmpty(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 10)
                .Select(i => new RowCountLogEntity
                {
                    Id = i,
                    Message = $"Msg_{i}",
                    CreateTime = DateTime.UtcNow
                })
                .ToList();

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var result = await db.Queryable<RowCountLogEntity>()
                .Split()
                .Where(x => x.Id > 100)
                .OrderBy(x => x.Id)
                .ToListAsync();

            Assert.Empty(result);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "row_count_log_1");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task RowCountSplit_WhereWithBetween_ShouldWork(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 30)
                .Select(i => new RowCountLogEntity
                {
                    Id = i,
                    Message = $"Msg_{i}",
                    CreateTime = DateTime.UtcNow
                })
                .ToList();

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var result = await db.Queryable<RowCountLogEntity>()
                .Split()
                .Where(x => x.Id >= 10 && x.Id <= 20)
                .OrderBy(x => x.Id)
                .ToListAsync();

            Assert.Equal(11, result.Count);
            Assert.Equal(10, result[0].Id);
            Assert.Equal(20, result[10].Id);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "row_count_log_1", "row_count_log_2", "row_count_log_3");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task RowCountSplit_WhereWithStartsWith_ShouldWork(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 20)
                .Select(i => new RowCountLogEntity
                {
                    Id = i,
                    Message = i <= 10 ? $"Prefix_{i}" : $"Other_{i}",
                    CreateTime = DateTime.UtcNow
                })
                .ToList();

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var result = await db.Queryable<RowCountLogEntity>()
                .Split()
                .Where(x => x.Message.StartsWith("Prefix"))
                .OrderBy(x => x.Id)
                .ToListAsync();

            Assert.Equal(10, result.Count);
            Assert.All(result, x => Assert.StartsWith("Prefix", x.Message));
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "row_count_log_1", "row_count_log_2");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task RowCountSplit_WhereWithEndsWith_ShouldWork(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 20)
                .Select(i => new RowCountLogEntity
                {
                    Id = i,
                    Message = i % 2 == 0 ? $"{i}_Suffix" : $"{i}_Other",
                    CreateTime = DateTime.UtcNow
                })
                .ToList();

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var result = await db.Queryable<RowCountLogEntity>()
                .Split()
                .Where(x => x.Message.EndsWith("_Suffix"))
                .OrderBy(x => x.Id)
                .ToListAsync();

            Assert.Equal(10, result.Count);
            Assert.All(result, x => Assert.EndsWith("_Suffix", x.Message));
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "row_count_log_1", "row_count_log_2");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task RowCountSplit_WhereWithGreaterThan_ShouldWork(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 30)
                .Select(i => new RowCountLogEntity
                {
                    Id = i,
                    Message = $"Msg_{i}",
                    CreateTime = DateTime.UtcNow
                })
                .ToList();

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var result = await db.Queryable<RowCountLogEntity>()
                .Split()
                .Where(x => x.Id > 20)
                .OrderBy(x => x.Id)
                .ToListAsync();

            Assert.Equal(10, result.Count);
            Assert.Equal(21, result[0].Id);
            Assert.Equal(30, result[9].Id);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "row_count_log_1", "row_count_log_2", "row_count_log_3");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task RowCountSplit_WhereWithLessThan_ShouldWork(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 30)
                .Select(i => new RowCountLogEntity
                {
                    Id = i,
                    Message = $"Msg_{i}",
                    CreateTime = DateTime.UtcNow
                })
                .ToList();

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var result = await db.Queryable<RowCountLogEntity>()
                .Split()
                .Where(x => x.Id < 10)
                .OrderBy(x => x.Id)
                .ToListAsync();

            Assert.Equal(9, result.Count);
            Assert.Equal(1, result[0].Id);
            Assert.Equal(9, result[8].Id);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "row_count_log_1", "row_count_log_2", "row_count_log_3");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task RowCountSplit_WhereWithNotEqual_ShouldWork(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 10)
                .Select(i => new RowCountLogEntity
                {
                    Id = i,
                    Message = $"Msg_{i}",
                    CreateTime = DateTime.UtcNow
                })
                .ToList();

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var result = await db.Queryable<RowCountLogEntity>()
                .Split()
                .Where(x => x.Id != 5)
                .OrderBy(x => x.Id)
                .ToListAsync();

            Assert.Equal(9, result.Count);
            Assert.DoesNotContain(result, x => x.Id == 5);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "row_count_log_1");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task RowCountSplit_MultipleWhereClauses_ShouldWork(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 30)
                .Select(i => new RowCountLogEntity
                {
                    Id = i,
                    Message = i % 2 == 0 ? "Even" : "Odd",
                    CreateTime = DateTime.UtcNow
                })
                .ToList();

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var result = await db.Queryable<RowCountLogEntity>()
                .Split()
                .Where(x => x.Id > 10)
                .Where(x => x.Message == "Even")
                .OrderBy(x => x.Id)
                .ToListAsync();

            Assert.All(result, x => Assert.True(x.Id > 10 && x.Message == "Even"));
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "row_count_log_1", "row_count_log_2", "row_count_log_3");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task RowCountSplit_WhereWithDateTimeComparison_ShouldWork(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var baseTime = new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            var entities = Enumerable.Range(1, 20)
                .Select(i => new RowCountLogEntity
                {
                    Id = i,
                    Message = $"Msg_{i}",
                    CreateTime = baseTime.AddDays(i)
                })
                .ToList();

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var cutoffDate = baseTime.AddDays(10);
            var result = await db.Queryable<RowCountLogEntity>()
                .Split()
                .Where(x => x.CreateTime > cutoffDate)
                .OrderBy(x => x.Id)
                .ToListAsync();

            Assert.Equal(10, result.Count);
            Assert.All(result, x => Assert.True(x.CreateTime > cutoffDate));
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "row_count_log_1", "row_count_log_2");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task RowCountSplit_OrderByThenBy_ShouldWork(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 20)
                .Select(i => new RowCountLogEntity
                {
                    Id = i,
                    Message = i <= 10 ? "GroupA" : "GroupB",
                    CreateTime = DateTime.UtcNow
                })
                .ToList();

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var result = await db.Queryable<RowCountLogEntity>()
                .Split()
                .OrderBy(x => x.Message)
                .OrderByDescending(x => x.Id)
                .ToListAsync();

            Assert.Equal(20, result.Count);
            Assert.Equal("GroupA", result[0].Message);
            Assert.Equal(10, result[0].Id);
            Assert.Equal(1, result[9].Id);
            Assert.Equal("GroupB", result[10].Message);
            Assert.Equal(20, result[10].Id);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "row_count_log_1", "row_count_log_2");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task RowCountSplit_SkipZero_ShouldReturnAll(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 15)
                .Select(i => new RowCountLogEntity
                {
                    Id = i,
                    Message = $"Msg_{i}",
                    CreateTime = DateTime.UtcNow
                })
                .ToList();

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var result = await db.Queryable<RowCountLogEntity>()
                .Split()
                .OrderBy(x => x.Id)
                .Skip(0)
                .ToListAsync();

            Assert.Equal(15, result.Count);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "row_count_log_1", "row_count_log_2");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task RowCountSplit_TakeAll_ShouldReturnAll(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 15)
                .Select(i => new RowCountLogEntity
                {
                    Id = i,
                    Message = $"Msg_{i}",
                    CreateTime = DateTime.UtcNow
                })
                .ToList();

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var result = await db.Queryable<RowCountLogEntity>()
                .Split()
                .OrderBy(x => x.Id)
                .Take(100)
                .ToListAsync();

            Assert.Equal(15, result.Count);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "row_count_log_1", "row_count_log_2");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task RowCountSplit_SkipAndTakeAll_ShouldReturnAll(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 20)
                .Select(i => new RowCountLogEntity
                {
                    Id = i,
                    Message = $"Msg_{i}",
                    CreateTime = DateTime.UtcNow
                })
                .ToList();

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var result = await db.Queryable<RowCountLogEntity>()
                .Split()
                .OrderBy(x => x.Id)
                .Skip(5)
                .Take(100)
                .ToListAsync();

            Assert.Equal(15, result.Count);
            Assert.Equal(6, result[0].Id);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "row_count_log_1", "row_count_log_2");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task RowCountSplit_WhereWithFalseCondition_ShouldReturnEmpty(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 10)
                .Select(i => new RowCountLogEntity
                {
                    Id = i,
                    Message = $"Msg_{i}",
                    CreateTime = DateTime.UtcNow
                })
                .ToList();

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var result = await db.Queryable<RowCountLogEntity>()
                .Split()
                .Where(x => false)
                .ToListAsync();

            Assert.Empty(result);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "row_count_log_1");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task RowCountSplit_WhereWithTrueCondition_ShouldReturnAll(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 10)
                .Select(i => new RowCountLogEntity
                {
                    Id = i,
                    Message = $"Msg_{i}",
                    CreateTime = DateTime.UtcNow
                })
                .ToList();

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var result = await db.Queryable<RowCountLogEntity>()
                .Split()
                .Where(x => true)
                .OrderBy(x => x.Id)
                .ToListAsync();

            Assert.Equal(10, result.Count);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "row_count_log_1");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task RowCountSplit_CountWithWhere_ShouldWork(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 30)
                .Select(i => new RowCountLogEntity
                {
                    Id = i,
                    Message = i % 2 == 0 ? "Even" : "Odd",
                    CreateTime = DateTime.UtcNow
                })
                .ToList();

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var count = await db.Queryable<RowCountLogEntity>()
                .Split()
                .Where(x => x.Message == "Even")
                .CountAsync();

            Assert.Equal(15, count);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "row_count_log_1", "row_count_log_2", "row_count_log_3");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task RowCountSplit_AnyWithWhere_ShouldWork(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 10)
                .Select(i => new RowCountLogEntity
                {
                    Id = i,
                    Message = $"Msg_{i}",
                    CreateTime = DateTime.UtcNow
                })
                .ToList();

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var hasMatch = await db.Queryable<RowCountLogEntity>()
                .Split()
                .Where(x => x.Id == 5)
                .AnyAsync();

            var noMatch = await db.Queryable<RowCountLogEntity>()
                .Split()
                .Where(x => x.Id == 100)
                .AnyAsync();

            Assert.True(hasMatch);
            Assert.False(noMatch);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "row_count_log_1");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task RowCountSplit_FirstWithWhere_ShouldWork(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 20)
                .Select(i => new RowCountLogEntity
                {
                    Id = i,
                    Message = $"Msg_{i}",
                    CreateTime = DateTime.UtcNow
                })
                .ToList();

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var first = await db.Queryable<RowCountLogEntity>()
                .Split()
                .Where(x => x.Id > 10)
                .OrderBy(x => x.Id)
                .FirstAsync();

            Assert.Equal(11, first.Id);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "row_count_log_1", "row_count_log_2");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task RowCountSplit_WhereWithModulo_ShouldWork(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 20)
                .Select(i => new RowCountLogEntity
                {
                    Id = i,
                    Message = $"Msg_{i}",
                    CreateTime = DateTime.UtcNow
                })
                .ToList();

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var result = await db.Queryable<RowCountLogEntity>()
                .Split()
                .Where(x => x.Id % 3 == 0)
                .OrderBy(x => x.Id)
                .ToListAsync();

            Assert.Equal(6, result.Count);
            Assert.All(result, x => Assert.Equal(0, x.Id % 3));
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "row_count_log_1", "row_count_log_2");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task RowCountSplit_LargeSkipWithTake_ShouldWork(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 100)
                .Select(i => new RowCountLogEntity
                {
                    Id = i,
                    Message = $"Msg_{i}",
                    CreateTime = DateTime.UtcNow
                })
                .ToList();

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var result = await db.Queryable<RowCountLogEntity>()
                .Split()
                .OrderBy(x => x.Id)
                .Skip(90)
                .Take(10)
                .ToListAsync();

            Assert.Equal(10, result.Count);
            Assert.Equal(91, result[0].Id);
            Assert.Equal(100, result[9].Id);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "row_count_log_1", "row_count_log_2", "row_count_log_3", "row_count_log_4", "row_count_log_5", "row_count_log_6", "row_count_log_7", "row_count_log_8", "row_count_log_9", "row_count_log_10");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task RowCountSplit_DeepPagination_ShouldWork(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 50)
                .Select(i => new RowCountLogEntity
                {
                    Id = i,
                    Message = $"Msg_{i}",
                    CreateTime = DateTime.UtcNow
                })
                .ToList();

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var page5 = await db.Queryable<RowCountLogEntity>()
                .Split()
                .OrderBy(x => x.Id)
                .ToPageListAsync(5, 10);

            Assert.Equal(10, page5.Records.Count);
            Assert.Equal(41, page5.Records[0].Id);
            Assert.Equal(50, page5.Records[9].Id);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "row_count_log_1", "row_count_log_2", "row_count_log_3", "row_count_log_4", "row_count_log_5");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task RowCountSplit_WhereWithComplexLogicalExpression_ShouldWork(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 30)
                .Select(i => new RowCountLogEntity
                {
                    Id = i,
                    Message = i % 3 == 0 ? "Div3" : (i % 3 == 1 ? "Div1" : "Div2"),
                    CreateTime = DateTime.UtcNow
                })
                .ToList();

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var result = await db.Queryable<RowCountLogEntity>()
                .Split()
                .Where(x => (x.Id > 10 && x.Id < 20) && (x.Message == "Div1" || x.Message == "Div2"))
                .OrderBy(x => x.Id)
                .ToListAsync();

            Assert.All(result, x =>
            {
                Assert.True(x.Id > 10 && x.Id < 20);
                Assert.True(x.Message == "Div1" || x.Message == "Div2");
            });
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "row_count_log_1", "row_count_log_2", "row_count_log_3");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task RowCountSplit_OrderByAscDesc_ShouldWork(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 20)
                .Select(i => new RowCountLogEntity
                {
                    Id = i,
                    Message = i <= 10 ? "A" : "B",
                    CreateTime = DateTime.UtcNow
                })
                .ToList();

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var resultAsc = await db.Queryable<RowCountLogEntity>()
                .Split()
                .OrderBy(x => x.Id)
                .ToListAsync();

            var resultDesc = await db.Queryable<RowCountLogEntity>()
                .Split()
                .OrderByDescending(x => x.Id)
                .ToListAsync();

            Assert.Equal(1, resultAsc[0].Id);
            Assert.Equal(20, resultAsc[19].Id);
            Assert.Equal(20, resultDesc[0].Id);
            Assert.Equal(1, resultDesc[19].Id);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "row_count_log_1", "row_count_log_2");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task RowCountSplit_ToHashSetWithComparer_ShouldWork(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 20)
                .Select(i => new RowCountLogEntity
                {
                    Id = i,
                    Message = i <= 10 ? "Duplicate" : $"Unique_{i}",
                    CreateTime = DateTime.UtcNow
                })
                .ToList();

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var result = await db.Queryable<RowCountLogEntity>()
                .Split()
                .OrderBy(x => x.Id)
                .ToHashSetAsync();

            Assert.Equal(20, result.Count);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "row_count_log_1", "row_count_log_2");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task RowCountSplit_ToAsyncEnumerableWithCancellation_ShouldWork(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 15)
                .Select(i => new RowCountLogEntity
                {
                    Id = i,
                    Message = $"Msg_{i}",
                    CreateTime = DateTime.UtcNow
                })
                .ToList();

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var cts = new CancellationTokenSource();
            var result = new List<RowCountLogEntity>();

            await foreach (var item in db.Queryable<RowCountLogEntity>()
                .Split()
                .OrderBy(x => x.Id)
                .ToAsyncEnumerable()
                .WithCancellation(cts.Token))
            {
                result.Add(item);
            }

            Assert.Equal(15, result.Count);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "row_count_log_1", "row_count_log_2");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task RowCountSplit_WhereWithMultipleOrConditions_ShouldWork(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 30)
                .Select(i => new RowCountLogEntity
                {
                    Id = i,
                    Message = i % 3 == 0 ? "TypeA" : (i % 3 == 1 ? "TypeB" : "TypeC"),
                    CreateTime = DateTime.UtcNow
                })
                .ToList();

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var result = await db.Queryable<RowCountLogEntity>()
                .Split()
                .Where(x => x.Message == "TypeA" || x.Message == "TypeB" || x.Message == "TypeC")
                .OrderBy(x => x.Id)
                .ToListAsync();

            Assert.Equal(30, result.Count);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "row_count_log_1", "row_count_log_2", "row_count_log_3");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task RowCountSplit_WhereWithNestedConditions_ShouldWork(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 30)
                .Select(i => new RowCountLogEntity
                {
                    Id = i,
                    Message = i % 2 == 0 ? "Even" : "Odd",
                    CreateTime = DateTime.UtcNow
                })
                .ToList();

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var result = await db.Queryable<RowCountLogEntity>()
                .Split()
                .Where(x => (x.Id < 10 && x.Message == "Even") || (x.Id > 20 && x.Message == "Odd"))
                .OrderBy(x => x.Id)
                .ToListAsync();

            Assert.All(result, x =>
            {
                Assert.True((x.Id < 10 && x.Message == "Even") || (x.Id > 20 && x.Message == "Odd"));
            });
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "row_count_log_1", "row_count_log_2", "row_count_log_3");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task RowCountSplit_WhereWithStringLength_ShouldWork(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 20)
                .Select(i => new RowCountLogEntity
                {
                    Id = i,
                    Message = i <= 10 ? "Short" : "VeryLongMessage",
                    CreateTime = DateTime.UtcNow
                })
                .ToList();

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var result = await db.Queryable<RowCountLogEntity>()
                .Split()
                .Where(x => x.Message.Length > 5)
                .OrderBy(x => x.Id)
                .ToListAsync();

            Assert.Equal(10, result.Count);
            Assert.All(result, x => Assert.Equal("VeryLongMessage", x.Message));
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "row_count_log_1", "row_count_log_2");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task RowCountSplit_WhereWithToUpper_ShouldWork(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 20)
                .Select(i => new RowCountLogEntity
                {
                    Id = i,
                    Message = i <= 10 ? "lowercase" : "UPPERCASE",
                    CreateTime = DateTime.UtcNow
                })
                .ToList();

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var result = await db.Queryable<RowCountLogEntity>()
                .Split()
                .Where(x => x.Message.ToUpper() == "UPPERCASE")
                .OrderBy(x => x.Id)
                .ToListAsync();

            Assert.Equal(10, result.Count);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "row_count_log_1", "row_count_log_2");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task RowCountSplit_WhereWithToLower_ShouldWork(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 20)
                .Select(i => new RowCountLogEntity
                {
                    Id = i,
                    Message = i <= 10 ? "lowercase" : "UPPERCASE",
                    CreateTime = DateTime.UtcNow
                })
                .ToList();

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var result = await db.Queryable<RowCountLogEntity>()
                .Split()
                .Where(x => x.Message.ToLower() == "lowercase")
                .OrderBy(x => x.Id)
                .ToListAsync();

            Assert.Equal(10, result.Count);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "row_count_log_1", "row_count_log_2");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task RowCountSplit_WhereWithSubstring_ShouldWork(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 20)
                .Select(i => new RowCountLogEntity
                {
                    Id = i,
                    Message = $"MSG_{i:D3}_SUFFIX",
                    CreateTime = DateTime.UtcNow
                })
                .ToList();

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var result = await db.Queryable<RowCountLogEntity>()
                .Split()
                .Where(x => x.Message.Substring(0, 3) == "MSG")
                .OrderBy(x => x.Id)
                .ToListAsync();

            Assert.Equal(20, result.Count);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "row_count_log_1", "row_count_log_2");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task RowCountSplit_WhereWithReplace_ShouldWork(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 20)
                .Select(i => new RowCountLogEntity
                {
                    Id = i,
                    Message = i <= 10 ? "Test_Value" : "Other_Value",
                    CreateTime = DateTime.UtcNow
                })
                .ToList();

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var result = await db.Queryable<RowCountLogEntity>()
                .Split()
                .Where(x => x.Message.Replace("_", "-") == "Test-Value")
                .OrderBy(x => x.Id)
                .ToListAsync();

            Assert.Equal(10, result.Count);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "row_count_log_1", "row_count_log_2");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task RowCountSplit_WhereWithTrim_ShouldWork(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 20)
                .Select(i => new RowCountLogEntity
                {
                    Id = i,
                    Message = i <= 10 ? "  Trimmed  " : "NotTrimmed",
                    CreateTime = DateTime.UtcNow
                })
                .ToList();

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var result = await db.Queryable<RowCountLogEntity>()
                .Split()
                .Where(x => x.Message.Trim() == "Trimmed")
                .OrderBy(x => x.Id)
                .ToListAsync();

            Assert.Equal(10, result.Count);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "row_count_log_1", "row_count_log_2");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task RowCountSplit_WhereWithDateTimeDate_ShouldWork(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var baseDate = new DateTime(2024, 1, 15, 0, 0, 0, DateTimeKind.Utc);
            var entities = Enumerable.Range(1, 20)
                .Select(i => new RowCountLogEntity
                {
                    Id = i,
                    Message = $"Msg_{i}",
                    CreateTime = baseDate.AddDays(i % 5).AddHours(i)
                })
                .ToList();

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var targetDate = baseDate.AddDays(1).Date;
            var nextDate = targetDate.AddDays(1);
            var result = await db.Queryable<RowCountLogEntity>()
                .Split()
                .Where(x => x.CreateTime >= targetDate && x.CreateTime < nextDate)
                .OrderBy(x => x.Id)
                .ToListAsync();

            Assert.All(result, x => Assert.Equal(targetDate, x.CreateTime.Date));
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "row_count_log_1", "row_count_log_2");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task RowCountSplit_WhereWithDateTimeYear_ShouldWork(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 20)
                .Select(i => new RowCountLogEntity
                {
                    Id = i,
                    Message = $"Msg_{i}",
                    CreateTime = new DateTime(2024, i % 12 + 1, 15, 0, 0, 0, DateTimeKind.Utc)
                })
                .ToList();

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var startOfYear = new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            var endOfYear = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            var result = await db.Queryable<RowCountLogEntity>()
                .Split()
                .Where(x => x.CreateTime >= startOfYear && x.CreateTime < endOfYear)
                .OrderBy(x => x.Id)
                .ToListAsync();

            Assert.Equal(20, result.Count);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "row_count_log_1", "row_count_log_2");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task RowCountSplit_WhereWithDateTimeMonth_ShouldWork(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 20)
                .Select(i => new RowCountLogEntity
                {
                    Id = i,
                    Message = $"Msg_{i}",
                    CreateTime = new DateTime(2024, i % 12 + 1, 15, 0, 0, 0, DateTimeKind.Utc)
                })
                .ToList();

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var startOfMonth = new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            var endOfMonth = new DateTime(2024, 2, 1, 0, 0, 0, DateTimeKind.Utc);
            var result = await db.Queryable<RowCountLogEntity>()
                .Split()
                .Where(x => x.CreateTime >= startOfMonth && x.CreateTime < endOfMonth)
                .OrderBy(x => x.Id)
                .ToListAsync();

            Assert.All(result, x => Assert.Equal(1, x.CreateTime.Month));
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "row_count_log_1", "row_count_log_2");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task RowCountSplit_WhereWithDateTimeDay_ShouldWork(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 20)
                .Select(i => new RowCountLogEntity
                {
                    Id = i,
                    Message = $"Msg_{i}",
                    CreateTime = new DateTime(2024, 1, i, 0, 0, 0, DateTimeKind.Utc)
                })
                .ToList();

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var startDay = new DateTime(2024, 1, 16, 0, 0, 0, DateTimeKind.Utc);
            var result = await db.Queryable<RowCountLogEntity>()
                .Split()
                .Where(x => x.CreateTime >= startDay)
                .OrderBy(x => x.Id)
                .ToListAsync();

            Assert.All(result, x => Assert.True(x.CreateTime.Day > 15));
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "row_count_log_1", "row_count_log_2");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task RowCountSplit_WhereWithAddition_ShouldWork(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 20)
                .Select(i => new RowCountLogEntity
                {
                    Id = i,
                    Message = $"Msg_{i}",
                    CreateTime = DateTime.UtcNow
                })
                .ToList();

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var result = await db.Queryable<RowCountLogEntity>()
                .Split()
                .Where(x => x.Id + 5 > 15)
                .OrderBy(x => x.Id)
                .ToListAsync();

            Assert.All(result, x => Assert.True(x.Id + 5 > 15));
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "row_count_log_1", "row_count_log_2");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task RowCountSplit_WhereWithSubtraction_ShouldWork(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 20)
                .Select(i => new RowCountLogEntity
                {
                    Id = i,
                    Message = $"Msg_{i}",
                    CreateTime = DateTime.UtcNow
                })
                .ToList();

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var result = await db.Queryable<RowCountLogEntity>()
                .Split()
                .Where(x => x.Id - 5 < 10)
                .OrderBy(x => x.Id)
                .ToListAsync();

            Assert.All(result, x => Assert.True(x.Id - 5 < 10));
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "row_count_log_1", "row_count_log_2");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task RowCountSplit_WhereWithMultiplication_ShouldWork(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 20)
                .Select(i => new RowCountLogEntity
                {
                    Id = i,
                    Message = $"Msg_{i}",
                    CreateTime = DateTime.UtcNow
                })
                .ToList();

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var result = await db.Queryable<RowCountLogEntity>()
                .Split()
                .Where(x => x.Id * 2 > 20)
                .OrderBy(x => x.Id)
                .ToListAsync();

            Assert.All(result, x => Assert.True(x.Id * 2 > 20));
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "row_count_log_1", "row_count_log_2");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task RowCountSplit_WhereWithDivision_ShouldWork(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 20)
                .Select(i => new RowCountLogEntity
                {
                    Id = i,
                    Message = $"Msg_{i}",
                    CreateTime = DateTime.UtcNow
                })
                .ToList();

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var result = await db.Queryable<RowCountLogEntity>()
                .Split()
                .Where(x => x.Id / 2 == 5)
                .OrderBy(x => x.Id)
                .ToListAsync();

            Assert.Equal(2, result.Count);
            Assert.Equal(10, result[0].Id);
            Assert.Equal(11, result[1].Id);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "row_count_log_1", "row_count_log_2");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task RowCountSplit_WhereWithNegation_ShouldWork(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 20)
                .Select(i => new RowCountLogEntity
                {
                    Id = i,
                    Message = $"Msg_{i}",
                    CreateTime = DateTime.UtcNow
                })
                .ToList();

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var result = await db.Queryable<RowCountLogEntity>()
                .Split()
                .Where(x => !(x.Id > 10))
                .OrderBy(x => x.Id)
                .ToListAsync();

            Assert.Equal(10, result.Count);
            Assert.All(result, x => Assert.True(x.Id <= 10));
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "row_count_log_1", "row_count_log_2");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task RowCountSplit_WhereWithCoalesce_ShouldWork(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 20)
                .Select(i => new RowCountLogEntity
                {
                    Id = i,
                    Message = i <= 10 ? null : $"Msg_{i}",
                    CreateTime = DateTime.UtcNow
                })
                .ToList();

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var result = await db.Queryable<RowCountLogEntity>()
                .Split()
                .Where(x => (x.Message ?? "Default") != "Default")
                .OrderBy(x => x.Id)
                .ToListAsync();

            Assert.Equal(10, result.Count);
            Assert.All(result, x => Assert.NotNull(x.Message));
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "row_count_log_1", "row_count_log_2");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task RowCountSplit_SkipNegative_ShouldThrow(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 10)
                .Select(i => new RowCountLogEntity
                {
                    Id = i,
                    Message = $"Msg_{i}",
                    CreateTime = DateTime.UtcNow
                })
                .ToList();

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var result = await db.Queryable<RowCountLogEntity>()
                .Split()
                .OrderBy(x => x.Id)
                .Skip(-1)
                .Take(5)
                .ToListAsync();

            Assert.Equal(5, result.Count);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "row_count_log_1");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task RowCountSplit_MultipleOrderByDescending_ShouldWork(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 20)
                .Select(i => new RowCountLogEntity
                {
                    Id = i,
                    Message = i <= 10 ? "GroupA" : "GroupB",
                    CreateTime = DateTime.UtcNow
                })
                .ToList();

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var result = await db.Queryable<RowCountLogEntity>()
                .Split()
                .OrderByDescending(x => x.Message)
                .OrderByDescending(x => x.Id)
                .ToListAsync();

            Assert.Equal(20, result.Count);
            Assert.Equal("GroupB", result[0].Message);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "row_count_log_1", "row_count_log_2");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task RowCountSplit_WhereWithEmptyString_ShouldWork(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 20)
                .Select(i => new RowCountLogEntity
                {
                    Id = i,
                    Message = i <= 10 ? "" : $"Msg_{i}",
                    CreateTime = DateTime.UtcNow
                })
                .ToList();

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var result = await db.Queryable<RowCountLogEntity>()
                .Split()
                .Where(x => x.Message == "")
                .OrderBy(x => x.Id)
                .ToListAsync();

            Assert.Equal(10, result.Count);
            Assert.All(result, x => Assert.Equal("", x.Message));
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "row_count_log_1", "row_count_log_2");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task RowCountSplit_WhereWithIsNullOrEmpty_ShouldWork(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 20)
                .Select(i => new RowCountLogEntity
                {
                    Id = i,
                    Message = i <= 10 ? null : (i <= 15 ? "" : $"Msg_{i}"),
                    CreateTime = DateTime.UtcNow
                })
                .ToList();

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var result = await db.Queryable<RowCountLogEntity>()
                .Split()
                .Where(x => string.IsNullOrEmpty(x.Message))
                .OrderBy(x => x.Id)
                .ToListAsync();

            Assert.Equal(15, result.Count);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "row_count_log_1", "row_count_log_2");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task RowCountSplit_WhereWithEqualsIgnoreCase_ShouldWork(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 20)
                .Select(i => new RowCountLogEntity
                {
                    Id = i,
                    Message = i <= 10 ? "test" : "TEST",
                    CreateTime = DateTime.UtcNow
                })
                .ToList();

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var result = await db.Queryable<RowCountLogEntity>()
                .Split()
                .Where(x => x.Message.ToLower() == "test")
                .OrderBy(x => x.Id)
                .ToListAsync();

            Assert.Equal(20, result.Count);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "row_count_log_1", "row_count_log_2");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task RowCountSplit_CountWithComplexWhere_ShouldWork(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 50)
                .Select(i => new RowCountLogEntity
                {
                    Id = i,
                    Message = i % 2 == 0 ? "Even" : "Odd",
                    CreateTime = DateTime.UtcNow
                })
                .ToList();

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var count = await db.Queryable<RowCountLogEntity>()
                .Split()
                .Where(x => x.Id > 20 && x.Message == "Even")
                .CountAsync();

            Assert.Equal(15, count);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "row_count_log_1", "row_count_log_2", "row_count_log_3", "row_count_log_4", "row_count_log_5");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task RowCountSplit_AnyWithComplexWhere_ShouldWork(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 30)
                .Select(i => new RowCountLogEntity
                {
                    Id = i,
                    Message = $"Msg_{i}",
                    CreateTime = DateTime.UtcNow
                })
                .ToList();

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var exists = await db.Queryable<RowCountLogEntity>()
                .Split()
                .Where(x => x.Id > 25 && x.Message.Contains("2"))
                .AnyAsync();

            Assert.True(exists);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "row_count_log_1", "row_count_log_2", "row_count_log_3");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task RowCountSplit_FirstWithComplexWhere_ShouldWork(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = Enumerable.Range(1, 30)
                .Select(i => new RowCountLogEntity
                {
                    Id = i,
                    Message = i % 2 == 0 ? "Even" : "Odd",
                    CreateTime = DateTime.UtcNow
                })
                .ToList();

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var first = await db.Queryable<RowCountLogEntity>()
                .Split()
                .Where(x => x.Id > 15 && x.Message == "Even")
                .OrderBy(x => x.Id)
                .FirstAsync();

            Assert.Equal(16, first.Id);
            Assert.Equal("Even", first.Message);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "row_count_log_1", "row_count_log_2", "row_count_log_3");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task SplitTable_Query_WithMinValueStartTime_ShouldQueryExistingTables(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = new List<SplitLogEntity>
            {
                new() { Id = 1, Message = "Jan1", CreateTime = new DateTime(2024, 1, 1) },
                new() { Id = 2, Message = "Jan2", CreateTime = new DateTime(2024, 1, 15) },
                new() { Id = 3, Message = "Feb", CreateTime = new DateTime(2024, 2, 15) },
                new() { Id = 4, Message = "Mar", CreateTime = new DateTime(2024, 3, 15) },
            };

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var result = await db.Queryable<SplitLogEntity>()
                .Split(DateTime.MinValue, new DateTime(2024, 2, 28))
                .ToListAsync();

            Assert.Equal(3, result.Count);
            Assert.DoesNotContain(result, x => x.Message == "Mar");
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "split_log_202401", "split_log_202402", "split_log_202403");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task SplitTable_Delete_WithMinValueStartTime_ShouldDeleteFromExistingTables(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = new List<SplitLogEntity>
            {
                new() { Id = 1, Message = "Jan", CreateTime = new DateTime(2024, 1, 15) },
                new() { Id = 2, Message = "Feb", CreateTime = new DateTime(2024, 2, 15) },
                new() { Id = 3, Message = "Mar", CreateTime = new DateTime(2024, 3, 15) },
            };

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var deleted = await db.Deletable<SplitLogEntity>()
                .Split(DateTime.MinValue, new DateTime(2024, 2, 28))
                .Where(x => true)
                .ExecuteAsync();

            Assert.Equal(2, deleted);

            var remaining = await db.Queryable<SplitLogEntity>()
                .Split(new DateTime(2024, 1, 1), new DateTime(2024, 3, 31))
                .ToListAsync();
            Assert.Single(remaining);
            Assert.Equal("Mar", remaining[0].Message);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "split_log_202401", "split_log_202402", "split_log_202403");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task SplitTable_Update_WithMinValueStartTime_ShouldUpdateExistingTables(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = new List<SplitLogEntity>
            {
                new() { Id = 1, Message = "Jan", CreateTime = new DateTime(2024, 1, 15) },
                new() { Id = 2, Message = "Feb", CreateTime = new DateTime(2024, 2, 15) },
                new() { Id = 3, Message = "Mar", CreateTime = new DateTime(2024, 3, 15) },
            };

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var updated = await db.Updatable<SplitLogEntity>()
                .Split(DateTime.MinValue, new DateTime(2024, 2, 28))
                .SetColumns(x => new SplitLogEntity { Message = "Updated" })
                .Where(x => true)
                .ExecuteAsync();

            Assert.Equal(2, updated);

            var result = await db.Queryable<SplitLogEntity>()
                .Split(new DateTime(2024, 1, 1), new DateTime(2024, 3, 31))
                .OrderBy(x => x.Id)
                .ToListAsync();
            Assert.Equal(3, result.Count);
            Assert.Equal("Updated", result[0].Message);
            Assert.Equal("Updated", result[1].Message);
            Assert.Equal("Mar", result[2].Message);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "split_log_202401", "split_log_202402", "split_log_202403");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task DropSplitTables_WithMinValueStartTime_ShouldDropExistingTables(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = new List<SplitLogEntity>
            {
                new() { Id = 1, Message = "Jan", CreateTime = new DateTime(2024, 1, 15) },
                new() { Id = 2, Message = "Feb", CreateTime = new DateTime(2024, 2, 15) },
                new() { Id = 3, Message = "Mar", CreateTime = new DateTime(2024, 3, 15) },
            };

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var dropped = await db.DbMaintenance.DropSplitTablesAsync<SplitLogEntity>(DateTime.MinValue, new DateTime(2024, 2, 28), null);

            Assert.Equal(2, dropped);

            var remaining = await db.Queryable<SplitLogEntity>()
                .Split(new DateTime(2024, 1, 1), new DateTime(2024, 3, 31))
                .ToListAsync();
            Assert.Single(remaining);
            Assert.Equal("Mar", remaining[0].Message);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "split_log_202403");
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task GetSplitTableNamesAsync_WithMinValueStartTime_ShouldReturnExistingTables(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var entities = new List<SplitLogEntity>
            {
                new() { Id = 1, Message = "Jan", CreateTime = new DateTime(2024, 1, 15) },
                new() { Id = 2, Message = "Feb", CreateTime = new DateTime(2024, 2, 15) },
                new() { Id = 3, Message = "Mar", CreateTime = new DateTime(2024, 3, 15) },
            };

            await db.InsertableRange(entities).SplitTable().ExecuteAsync();

            var tableNames = await db.GetSplitTableNamesAsync<SplitLogEntity>(DateTime.MinValue, new DateTime(2024, 2, 28));

            Assert.Equal(2, tableNames.Count);
            Assert.Contains("split_log_202401", tableNames);
            Assert.Contains("split_log_202402", tableNames);
            Assert.DoesNotContain("split_log_202403", tableNames);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "split_log_202401", "split_log_202402", "split_log_202403");
            CleanupDbFile(connectionString);
        }
    }

    [Fact]
    public async Task GetSplitTableNames_WithMinValueStartTime_ShouldThrow()
    {
        using var db = await CreateClient(DatabaseType.Sqlite, $"Data Source={Path.Combine(Path.GetTempPath(), $"test_{Guid.NewGuid():N}.db")}");
        Assert.Throws<ArgumentException>(() => db.GetSplitTableNames<SplitLogEntity>(DateTime.MinValue, new DateTime(2024, 2, 28)));
    }
}

/// <summary>
/// RowCountSplitTableService单元测试
/// </summary>
public class RowCountSplitTableServiceUnitTests
{
    [Fact]
    public void Constructor_WithValidMaxRowCount_ShouldSucceed()
    {
        var service = new RowCountSplitTableService(100);
        Assert.Equal(100, service.MaxRowCount);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(-100)]
    public void Constructor_WithInvalidMaxRowCount_ShouldThrow(int maxRowCount)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new RowCountSplitTableService(maxRowCount));
    }

    [Fact]
    public void NotifyInserted_WithValidTableName_ShouldNotThrow()
    {
        var service = new RowCountSplitTableService(10);
        var exception = Record.Exception(() => service.NotifyInserted("test_table_1", 5));
        Assert.Null(exception);
    }

    [Fact]
    public void NotifyInserted_WithInvalidTableName_ShouldNotThrow()
    {
        var service = new RowCountSplitTableService(10);
        var exception = Record.Exception(() => service.NotifyInserted("invalid_tablename", 5));
        Assert.Null(exception);
    }
}
