using Xunit;

using DatabaseType = TORM.DatabaseType;

namespace ThingsGatewayRuntime.Test.OrmTest;

public class OrmSplitTableTests : OrmTestBase
{
    #region SplitTableService

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void OrmClient_SplitTableService_SetAndGet(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var splitTableService = new DefaultSplitTableService(SplitTableType.Month);

        db.SplitTableService = splitTableService;

        Assert.Same(splitTableService, db.SplitTableService);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void OrmClient_SplitTableService_DefaultIsNull(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);

        Assert.Null(db.SplitTableService);
    }

    #endregion

    #region As method for table name override

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Queryable_As_UsesSpecifiedTableName(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var user = CreateTestUser();
            await db.Insertable(user).ExecuteAsync();

            var result = await db.Queryable<TestUser>()
                .As("test_user") // 使用实体的默认表名
                .FirstAsync();

            Assert.NotNull(result);
            Assert.Equal("Alice", result.Name);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Insertable_As_UsesSpecifiedTableName(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var user = CreateTestUser();
            await db.Insertable(user)
                .As("test_user") // 使用实体的默认表名
                .ExecuteAsync();

            var result = await db.Queryable<TestUser>().FirstAsync();
            Assert.NotNull(result);
            Assert.Equal("Alice", result.Name);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Updatable_As_UsesSpecifiedTableName(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var user = CreateTestUser();
            await db.Insertable(user).ExecuteAsync();

            user.Name = "UpdatedName";
            await db.Updatable(user)
                .As("test_user")
                .ExecuteAsync();

            var result = await db.Queryable<TestUser>().FirstAsync();
            Assert.NotNull(result);
            Assert.Equal("UpdatedName", result.Name);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Deletable_As_UsesSpecifiedTableName(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            var user = CreateTestUser();
            await db.Insertable(user).ExecuteAsync();

            await db.Deletable<TestUser>()
                .As("test_user")
                .Where(x => x.Id == 1)
                .ExecuteAsync();

            var count = await db.Queryable<TestUser>().CountAsync();
            Assert.Equal(0, count);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Savable_As_UsesSpecifiedTableName(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestSavableEntity>();

            var entity = new TestSavableEntity { Id = 1, Name = "split_test", Score = 90 };
            await db.Savable(entity)
                .As("TestSavableEntity") // 使用实体的默认表名
                .ExecuteAsync();

            var result = await db.Queryable<TestSavableEntity>().FirstAsync();
            Assert.NotNull(result);
            Assert.Equal("split_test", result.Name);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task BulkCopy_As_UsesSpecifiedTableName(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestSavableEntity>();

            var entities = new List<TestSavableEntity>
            {
                new() { Id = 1, Name = "bulk_split1", Score = 90 },
                new() { Id = 2, Name = "bulk_split2", Score = 80 }
            };

            await db.BulkCopy<TestSavableEntity>()
                .As("TestSavableEntity") // 使用实体的默认表名
                .BulkInsertAsync(entities);

            var count = await db.Queryable<TestSavableEntity>().CountAsync();
            Assert.Equal(2, count);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    #endregion

    #region SplitTableHelper

    [Fact]
    public void SplitTableHelper_GetTableName_WithDateTime()
    {
        // 使用已配置分表的实体
        var entityInfo = EntityInfo.GetEntityInfo<SplitLogEntity>();

        var service = new DefaultSplitTableService(SplitTableType.Month);
        var tableName = SplitTableHelper.GetTableName(entityInfo, new DateTime(2024, 1, 1), service);
        Assert.Equal("split_log_202401", tableName);
    }

    [Fact]
    public void SplitTableHelper_GetTableNames_ReturnsAllTablesInRange()
    {
        // 使用已配置分表的实体
        var entityInfo = EntityInfo.GetEntityInfo<SplitLogEntity>();

        var service = new DefaultSplitTableService(SplitTableType.Month);
        var tableNames = SplitTableHelper.GetTableNames(entityInfo, new DateTime(2024, 1, 1), new DateTime(2024, 3, 1), service);

        Assert.Equal(3, tableNames.Count);
        Assert.Equal("split_log_202401", tableNames[0]);
        Assert.Equal("split_log_202402", tableNames[1]);
        Assert.Equal("split_log_202403", tableNames[2]);
    }

    #endregion

    #region Custom SplitTableService

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task OrmClient_CustomSplitTableService_CanBeUsed(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            // 创建自定义分表服务
            var customSplitTableService = new CustomSplitTableService();
            db.SplitTableService = customSplitTableService;

            // 注意：实际的分表逻辑需要在具体的Provider中实现
            // 这里主要测试服务可以被设置和获取
            Assert.Same(customSplitTableService, db.SplitTableService);

        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    #endregion

    #region Test Models and Classes

    [OrmTable(TableName = "TestSavableEntity")]
    public class TestSavableEntity
    {
        [OrmColumn(IsPrimaryKey = true)]
        public int Id { get; set; }

        public string? Name { get; set; }

        public int Score { get; set; }
    }

    public class CustomSplitTableService : ISplitTableService
    {
        /// <inheritdoc/>
        public bool Enable => true;

        public string GetTableName(string baseTableName, DateTime dateTime)
        {
            // 简单的分表策略：根据日期后缀
            return $"{baseTableName}_{dateTime:yyyyMMdd}";
        }

        public IReadOnlyList<string> GetTableNames(string baseTableName, DateTime startTime, DateTime endTime)
        {
            // 返回日期范围内的所有表名
            var result = new List<string>();
            var current = startTime.Date;
            while (current <= endTime.Date)
            {
                result.Add($"{baseTableName}_{current:yyyyMMdd}");
                current = current.AddDays(1);
            }
            return result;
        }

        public bool TryParseTableTime(string tableName, string baseTableName, out DateTime? time)
        {
            time = null;
            var prefix = $"{baseTableName}_";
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

    #endregion
}