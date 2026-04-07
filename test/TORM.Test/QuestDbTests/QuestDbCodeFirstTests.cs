//------------------------------------------------------------------------------
//  此代码版权声明为全文件覆盖，如有原作者特别声明，会在下方手动补充
//  此代码版权（除特别声明外的代码）归作者本人Diego所有
//  源代码使用协议遵循本仓库的开源协议及附加协议
//  Gitee源代码仓库：https://gitee.com/diego2098/ThingsGateway
//  Github源代码仓库：https://github.com/kimdiego2098/ThingsGateway
//  使用文档：https://thingsgateway.cn/
//  QQ群：605534569
//------------------------------------------------------------------------------

using Xunit;

namespace ThingsGatewayRuntime.Test.QuestDbTests;

public class QuestDbCodeFirstTests
{
    #region 测试实体

    [QuestDbTable("simple_table")]
    private class SimpleEntity
    {
        [OrmColumn(IsPrimaryKey = true)]
        public int Id { get; set; }

        public string? Name { get; set; }

        public double Value { get; set; }

        public DateTime Timestamp { get; set; }
    }

    [QuestDbTable("partitioned_table", PartitionBy = QuestDbPartitionBy.Day, Ttl = "30d")]
    private class PartitionedEntity
    {
        [OrmColumn(IsPrimaryKey = true)]
        public int Id { get; set; }

        public string? Name { get; set; }

        [QuestDbColumn(IsTimestamp = true)]
        public DateTime Timestamp { get; set; }
    }

    [QuestDbTable("hourly_partition", PartitionBy = QuestDbPartitionBy.Hour, Ttl = "7d", EnableWal = true)]
    private class HourlyPartitionEntity
    {
        [OrmColumn(IsPrimaryKey = true)]
        public int Id { get; set; }

        [QuestDbColumn(IsSymbol = true, SymbolCapacity = 128)]
        public string? Tag { get; set; }

        public double Value { get; set; }

        [QuestDbColumn(IsTimestamp = true)]
        public DateTime Timestamp { get; set; }
    }

    [QuestDbTable("monthly_partition", PartitionBy = QuestDbPartitionBy.Month, Ttl = "1y")]
    private class MonthlyPartitionEntity
    {
        [OrmColumn(IsPrimaryKey = true)]
        public int Id { get; set; }

        public string? Category { get; set; }

        public long Count { get; set; }

        [QuestDbColumn(IsTimestamp = true)]
        public DateTime CreatedAt { get; set; }
    }

    [QuestDbTable("wal_enabled", EnableWal = true)]
    private class WalEnabledEntity
    {
        [OrmColumn(IsPrimaryKey = true)]
        public int Id { get; set; }

        public string? Data { get; set; }

        public DateTime Timestamp { get; set; }
    }

    [QuestDbTable("symbol_table", SymbolCapacity = 512, SymbolIndex = true)]
    private class SymbolEntity
    {
        [OrmColumn(IsPrimaryKey = true)]
        public int Id { get; set; }

        [QuestDbColumn(IsSymbol = true, SymbolCapacity = 256, SymbolIndex = true)]
        public string? Tag { get; set; }

        [QuestDbColumn(IsSymbol = true, SymbolCapacity = 128, SymbolIndex = false)]
        public string? Category { get; set; }

        public double Value { get; set; }

        public DateTime Timestamp { get; set; }
    }

    [QuestDbTable("no_o3_table", O3 = false)]
    private class NoO3Entity
    {
        [OrmColumn(IsPrimaryKey = true)]
        public int Id { get; set; }

        public string? Message { get; set; }

        public DateTime Timestamp { get; set; }
    }

    private class NoAttributeEntity
    {
        [OrmColumn(IsPrimaryKey = true)]
        public int Id { get; set; }

        public string? Name { get; set; }

        public DateTime Timestamp { get; set; }
    }

    #endregion

    #region EntityInfo特性测试

    [Fact]
    public void EntityInfo_WithQuestDbTableAttribute_ShouldHaveCorrectProperties()
    {
        var entityInfo = EntityInfo.GetEntityInfo<PartitionedEntity>();

        Assert.Equal("partitioned_table", entityInfo.TableName);
        Assert.Equal(QuestDbPartitionBy.Day, entityInfo.QuestDbPartitionBy);
        Assert.Equal("30d", entityInfo.QuestDbTtl);
        Assert.False(entityInfo.QuestDbEnableWal);
    }

    [Fact]
    public void EntityInfo_WithHourlyPartition_ShouldHaveCorrectProperties()
    {
        var entityInfo = EntityInfo.GetEntityInfo<HourlyPartitionEntity>();

        Assert.Equal("hourly_partition", entityInfo.TableName);
        Assert.Equal(QuestDbPartitionBy.Hour, entityInfo.QuestDbPartitionBy);
        Assert.Equal("7d", entityInfo.QuestDbTtl);
        Assert.True(entityInfo.QuestDbEnableWal);
    }

    [Fact]
    public void EntityInfo_WithWalEnabled_ShouldHaveCorrectProperties()
    {
        var entityInfo = EntityInfo.GetEntityInfo<WalEnabledEntity>();

        Assert.True(entityInfo.QuestDbEnableWal);
    }

    [Fact]
    public void EntityInfo_WithNoO3_ShouldHaveCorrectProperties()
    {
        var entityInfo = EntityInfo.GetEntityInfo<NoO3Entity>();

        Assert.False(entityInfo.QuestDbO3);
    }

    [Fact]
    public void EntityInfo_WithNoAttribute_ShouldHaveDefaults()
    {
        var entityInfo = EntityInfo.GetEntityInfo<NoAttributeEntity>();

        Assert.Equal("NoAttributeEntity", entityInfo.TableName);
        Assert.Equal(QuestDbPartitionBy.None, entityInfo.QuestDbPartitionBy);
        Assert.Null(entityInfo.QuestDbTtl);
        Assert.False(entityInfo.QuestDbEnableWal);
        Assert.True(entityInfo.QuestDbO3);
    }

    [Fact]
    public void EntityColumnInfo_WithSymbolAttribute_ShouldHaveCorrectProperties()
    {
        var entityInfo = EntityInfo.GetEntityInfo<SymbolEntity>();
        var tagColumn = entityInfo.Columns.First(c => c.PropertyName == "Tag");
        var categoryColumn = entityInfo.Columns.First(c => c.PropertyName == "Category");

        Assert.True(tagColumn.QuestDbIsSymbol);
        Assert.Equal(256, tagColumn.QuestDbSymbolCapacity);
        Assert.True(tagColumn.QuestDbSymbolIndex);

        Assert.True(categoryColumn.QuestDbIsSymbol);
        Assert.Equal(128, categoryColumn.QuestDbSymbolCapacity);
        Assert.False(categoryColumn.QuestDbSymbolIndex);
    }

    [Fact]
    public void EntityColumnInfo_WithTimestampAttribute_ShouldHaveCorrectProperties()
    {
        var entityInfo = EntityInfo.GetEntityInfo<PartitionedEntity>();
        var timestampColumn = entityInfo.Columns.First(c => c.PropertyName == "Timestamp");

        Assert.True(timestampColumn.QuestDbIsTimestamp);
    }

    #endregion

    #region SQL生成测试

    [Fact]
    public void BuildCreateTableSql_SimpleTable_ShouldGenerateCorrectSql()
    {
        var entityInfo = EntityInfo.GetEntityInfo<SimpleEntity>();
        var sql = InvokeBuildCreateTableSql("simple_table", entityInfo);

        Assert.Contains("CREATE TABLE IF NOT EXISTS \"simple_table\"", sql);
        Assert.Contains("\"Id\" INT NOT NULL", sql);
        Assert.Contains("\"Name\" STRING", sql);
        Assert.Contains("\"Value\" DOUBLE", sql);
        Assert.Contains("\"Timestamp\" TIMESTAMP", sql);
        Assert.Contains("TIMESTAMP(\"Timestamp\")", sql);
    }

    [Fact]
    public void BuildCreateTableSql_PartitionedTable_ShouldIncludePartitionBy()
    {
        var entityInfo = EntityInfo.GetEntityInfo<PartitionedEntity>();
        var sql = InvokeBuildCreateTableSql("partitioned_table", entityInfo);

        Assert.Contains("PARTITION BY DAY", sql);
        Assert.Contains("TTL 30d", sql);
    }

    [Fact]
    public void BuildCreateTableSql_HourlyPartition_ShouldIncludeCorrectPartition()
    {
        var entityInfo = EntityInfo.GetEntityInfo<HourlyPartitionEntity>();
        var sql = InvokeBuildCreateTableSql("hourly_partition", entityInfo);

        Assert.Contains("PARTITION BY HOUR", sql);
        Assert.Contains("TTL 7d", sql);
        Assert.Contains("WAL", sql);
    }

    [Fact]
    public void BuildCreateTableSql_MonthlyPartition_ShouldIncludeCorrectPartition()
    {
        var entityInfo = EntityInfo.GetEntityInfo<MonthlyPartitionEntity>();
        var sql = InvokeBuildCreateTableSql("monthly_partition", entityInfo);

        Assert.Contains("PARTITION BY MONTH", sql);
        Assert.Contains("TTL 1y", sql);
    }

    [Fact]
    public void BuildCreateTableSql_WalEnabled_ShouldIncludeWal()
    {
        var entityInfo = EntityInfo.GetEntityInfo<WalEnabledEntity>();
        var sql = InvokeBuildCreateTableSql("wal_enabled", entityInfo);

        Assert.Contains("WAL", sql);
    }

    [Fact]
    public void BuildCreateTableSql_SymbolColumn_ShouldIncludeSymbolDefinition()
    {
        var entityInfo = EntityInfo.GetEntityInfo<SymbolEntity>();
        var sql = InvokeBuildCreateTableSql("symbol_table", entityInfo);

        Assert.Contains("\"Tag\" SYMBOL(256) INDEX", sql);
        Assert.Contains("\"Category\" SYMBOL(128)", sql);
        Assert.DoesNotContain("\"Category\" SYMBOL(128) INDEX", sql);
    }

    [Fact]
    public void BuildCreateTableSql_NoO3_ShouldIncludeDisableO3()
    {
        var entityInfo = EntityInfo.GetEntityInfo<NoO3Entity>();
        var sql = InvokeBuildCreateTableSql("no_o3_table", entityInfo);

        Assert.Contains("DISABLE O3", sql);
    }

    [Fact]
    public void BuildCreateTableSql_NoAttribute_ShouldGenerateBasicTable()
    {
        var entityInfo = EntityInfo.GetEntityInfo<NoAttributeEntity>();
        var sql = InvokeBuildCreateTableSql("NoAttributeEntity", entityInfo);

        Assert.Contains("CREATE TABLE IF NOT EXISTS \"NoAttributeEntity\"", sql);
        Assert.DoesNotContain("PARTITION BY", sql);
        Assert.DoesNotContain("TTL", sql);
        Assert.DoesNotContain("WAL", sql);
        Assert.DoesNotContain("DISABLE O3", sql);
    }

    private static string InvokeBuildCreateTableSql(string tableName, EntityInfo entityInfo)
    {
        var method = typeof(QuestDbCodeFirst).GetMethod("BuildCreateTableSql", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
        return (string)method!.Invoke(null, new object[] { tableName, entityInfo })!;
    }

    #endregion

    #region 集成测试（需要真实连接）

    public static IEnumerable<object[]> GetQuestDbConnectionStrings()
    {
        var questDbConn = Environment.GetEnvironmentVariable("ORM_TEST_QUESTDB");
        if (!string.IsNullOrEmpty(questDbConn))
        {
            yield return [questDbConn];
        }
        else
        {
            yield return [string.Empty];
        }
    }

    [Theory]
    [MemberData(nameof(GetQuestDbConnectionStrings))]
    public async Task InitTableAsync_WithRealConnection_ShouldSucceed(string connectionString)
    {
        if (string.IsNullOrEmpty(connectionString))
        {
            return;
        }

        var codeFirst = new QuestDbCodeFirst(connectionString);
        await codeFirst.InitTableAsync<SimpleEntity>();
    }

    [Theory]
    [MemberData(nameof(GetQuestDbConnectionStrings))]
    public async Task InitTableAsync_PartitionedTable_ShouldSucceed(string connectionString)
    {
        if (string.IsNullOrEmpty(connectionString))
        {
            return;
        }

        var codeFirst = new QuestDbCodeFirst(connectionString);
        await codeFirst.InitTableAsync<PartitionedEntity>();
    }

    [Theory]
    [MemberData(nameof(GetQuestDbConnectionStrings))]
    public async Task TableExistsAsync_ShouldReturnCorrectResult(string connectionString)
    {
        if (string.IsNullOrEmpty(connectionString))
        {
            return;
        }

        var codeFirst = new QuestDbCodeFirst(connectionString);
        await codeFirst.InitTableAsync<SimpleEntity>();
        var exists = await codeFirst.TableExistsAsync<SimpleEntity>();
        Assert.True(exists);
    }

    #endregion
}
