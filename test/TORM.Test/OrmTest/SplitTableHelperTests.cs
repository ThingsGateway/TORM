using Xunit;

namespace ThingsGatewayRuntime.Test.OrmTest;

public class SplitTableHelperTests
{
    #region GetTableName with Entity Tests

    [Fact]
    public void GetTableName_WithEntity_NoSplit_ReturnsBaseTableName()
    {
        var entityInfo = EntityInfo.GetEntityInfo<TestUser>();
        var entity = new TestUser { Id = 1, CreateTime = DateTime.Now };

        var result = SplitTableHelper.GetTableName(entityInfo, entity, null);

        Assert.Equal("test_user", result);
    }

    [Fact]
    public void GetTableName_WithEntity_MonthSplit_ReturnsCorrectTableName()
    {
        var entityInfo = EntityInfo.GetEntityInfo<SplitLogEntity>();
        var entity = new SplitLogEntity { Id = 1, CreateTime = new DateTime(2024, 6, 15) };
        var service = new DefaultSplitTableService(SplitTableType.Month);

        var result = SplitTableHelper.GetTableName(entityInfo, entity, service);

        Assert.Equal("split_log_202406", result);
    }

    [Fact]
    public void GetTableName_WithEntity_NullService_ReturnsBaseTableName()
    {
        var entityInfo = EntityInfo.GetEntityInfo<SplitLogEntity>();
        var entity = new SplitLogEntity { Id = 1, CreateTime = new DateTime(2024, 6, 15) };

        var result = SplitTableHelper.GetTableName(entityInfo, entity, null);

        Assert.Equal("split_log", result);
    }

    #endregion

    #region GetTableName with DateTime Tests

    [Fact]
    public void GetTableName_WithDateTime_NoSplit_ReturnsBaseTableName()
    {
        var entityInfo = EntityInfo.GetEntityInfo<TestUser>();

        var result = SplitTableHelper.GetTableName(entityInfo, new DateTime(2024, 6, 15), null);

        Assert.Equal("test_user", result);
    }

    [Fact]
    public void GetTableName_WithDateTime_MonthSplit_ReturnsCorrectTableName()
    {
        var entityInfo = EntityInfo.GetEntityInfo<SplitLogEntity>();
        var service = new DefaultSplitTableService(SplitTableType.Month);

        var result = SplitTableHelper.GetTableName(entityInfo, new DateTime(2024, 6, 15), service);

        Assert.Equal("split_log_202406", result);
    }

    [Fact]
    public void GetTableName_WithDateTime_WeekSplit_ReturnsCorrectTableName()
    {
        var entityInfo = EntityInfo.GetEntityInfo<SplitLogWeekEntity>();
        var service = new DefaultSplitTableService(SplitTableType.Week);

        var result = SplitTableHelper.GetTableName(entityInfo, new DateTime(2024, 1, 3), service);

        Assert.Equal("split_log_week_20240101", result);
    }

    [Fact]
    public void GetTableName_WithDateTime_QuarterSplit_ReturnsCorrectTableName()
    {
        var entityInfo = EntityInfo.GetEntityInfo<SplitLogQuarterEntity>();
        var service = new DefaultSplitTableService(SplitTableType.Quarter);

        var result = SplitTableHelper.GetTableName(entityInfo, new DateTime(2024, 5, 15), service);

        Assert.Equal("split_log_quarter_2024Q2", result);
    }

    [Fact]
    public void GetTableName_WithDateTime_YearSplit_ReturnsCorrectTableName()
    {
        var entityInfo = EntityInfo.GetEntityInfo<SplitLogYearEntity>();
        var service = new DefaultSplitTableService(SplitTableType.Year);

        var result = SplitTableHelper.GetTableName(entityInfo, new DateTime(2024, 6, 15), service);

        Assert.Equal("split_log_year_2024", result);
    }

    [Fact]
    public void GetTableName_WithDateTime_DaySplit_ReturnsCorrectTableName()
    {
        var entityInfo = EntityInfo.GetEntityInfo<SplitLogDayEntity>();
        var service = new DefaultSplitTableService(SplitTableType.Day);

        var result = SplitTableHelper.GetTableName(entityInfo, new DateTime(2024, 6, 15), service);

        Assert.Equal("split_log_day_20240615", result);
    }

    #endregion

    #region GetTableNames Tests

    [Fact]
    public void GetTableNames_NoSplit_ReturnsBaseTableName()
    {
        var entityInfo = EntityInfo.GetEntityInfo<TestUser>();

        var result = SplitTableHelper.GetTableNames(entityInfo, new DateTime(2024, 1, 1), new DateTime(2024, 12, 31), null);

        Assert.Single(result);
        Assert.Equal("test_user", result[0]);
    }

    [Fact]
    public void GetTableNames_MonthSplit_ReturnsCorrectTableNames()
    {
        var entityInfo = EntityInfo.GetEntityInfo<SplitLogEntity>();
        var service = new DefaultSplitTableService(SplitTableType.Month);

        var result = SplitTableHelper.GetTableNames(entityInfo, new DateTime(2024, 1, 1), new DateTime(2024, 3, 31), service);

        Assert.Equal(3, result.Count);
        Assert.Equal("split_log_202401", result[0]);
        Assert.Equal("split_log_202402", result[1]);
        Assert.Equal("split_log_202403", result[2]);
    }

    [Fact]
    public void GetTableNames_NullService_ReturnsBaseTableName()
    {
        var entityInfo = EntityInfo.GetEntityInfo<SplitLogEntity>();

        var result = SplitTableHelper.GetTableNames(entityInfo, new DateTime(2024, 1, 1), new DateTime(2024, 3, 31), null);

        Assert.Single(result);
        Assert.Equal("split_log", result[0]);
    }

    #endregion

    #region GetSplitColumnValue Tests

    [Fact]
    public void GetSplitColumnValue_ValidEntity_ReturnsDateTime()
    {
        var entityInfo = EntityInfo.GetEntityInfo<SplitLogEntity>();
        var entity = new SplitLogEntity { Id = 1, CreateTime = new DateTime(2024, 6, 15, 10, 30, 0) };

        var result = SplitTableHelper.GetSplitColumnValue(entityInfo, entity);

        Assert.Equal(new DateTime(2024, 6, 15, 10, 30, 0), result);
    }

    [Fact]
    public void GetSplitColumnValue_WeekSplitEntity_ReturnsDateTime()
    {
        var entityInfo = EntityInfo.GetEntityInfo<SplitLogWeekEntity>();
        var entity = new SplitLogWeekEntity { Id = 1, EventTime = new DateTime(2024, 1, 5) };

        var result = SplitTableHelper.GetSplitColumnValue(entityInfo, entity);

        Assert.Equal(new DateTime(2024, 1, 5), result);
    }

    [Fact]
    public void GetSplitColumnValue_NoSplitColumn_ThrowsException()
    {
        var entityInfo = EntityInfo.GetEntityInfo<TestUser>();
        var entity = new TestUser { Id = 1 };

        Assert.Throws<InvalidOperationException>(() => SplitTableHelper.GetSplitColumnValue(entityInfo, entity));
    }

    #endregion

    #region GroupByTable Tests

    [Fact]
    public void GroupByTable_MonthSplit_GroupsCorrectly()
    {
        var entityInfo = EntityInfo.GetEntityInfo<SplitLogEntity>();
        var service = new DefaultSplitTableService(SplitTableType.Month);
        var entities = new List<SplitLogEntity>
        {
            new() { Id = 1, CreateTime = new DateTime(2024, 1, 5) },
            new() { Id = 2, CreateTime = new DateTime(2024, 1, 15) },
            new() { Id = 3, CreateTime = new DateTime(2024, 2, 10) },
            new() { Id = 4, CreateTime = new DateTime(2024, 3, 20) },
            new() { Id = 5, CreateTime = new DateTime(2024, 1, 25) },
        };

        var result = SplitTableHelper.GroupByTable(entityInfo, entities, service);

        Assert.Equal(3, result.Count);
        Assert.Equal(3, result["split_log_202401"].Count);
        Assert.Single(result["split_log_202402"]);
        Assert.Single(result["split_log_202403"]);
    }

    [Fact]
    public void GroupByTable_NoSplit_AllInSameGroup()
    {
        var entityInfo = EntityInfo.GetEntityInfo<TestUser>();
        var entities = new List<TestUser>
        {
            new() { Id = 1, CreateTime = new DateTime(2024, 1, 5) },
            new() { Id = 2, CreateTime = new DateTime(2024, 6, 15) },
        };

        var result = SplitTableHelper.GroupByTable(entityInfo, entities, null!);

        Assert.Single(result);
        Assert.Equal(2, result["test_user"].Count);
    }

    [Fact]
    public void GroupByTable_EmptyList_ReturnsEmptyDictionary()
    {
        var entityInfo = EntityInfo.GetEntityInfo<SplitLogEntity>();
        var service = new DefaultSplitTableService(SplitTableType.Month);
        var entities = new List<SplitLogEntity>();

        var result = SplitTableHelper.GroupByTable(entityInfo, entities, service);

        Assert.Empty(result);
    }

    #endregion

    #region GroupByTimeTable Tests

    [Fact]
    public void GroupByTimeTable_MonthSplit_GroupsCorrectly()
    {
        var entityInfo = EntityInfo.GetEntityInfo<SplitLogEntity>();
        var service = new DefaultSplitTableService(SplitTableType.Month);
        var entities = new List<SplitLogEntity>
        {
            new() { Id = 1, CreateTime = new DateTime(2024, 1, 5) },
            new() { Id = 2, CreateTime = new DateTime(2024, 1, 15) },
            new() { Id = 3, CreateTime = new DateTime(2024, 2, 10) },
        };

        var result = SplitTableHelper.GroupByTimeTable(entityInfo, entities, service);

        Assert.Equal(2, result.Count);
        Assert.Equal("split_log_202401", result["split_log_202401"].TimeTableName);
        Assert.Equal(2, result["split_log_202401"].Entities.Count);
        Assert.Single(result["split_log_202402"].Entities);
    }

    [Fact]
    public void GroupByTimeTable_NoSplit_AllInBaseTable()
    {
        var entityInfo = EntityInfo.GetEntityInfo<TestUser>();
        var entities = new List<TestUser>
        {
            new() { Id = 1, CreateTime = new DateTime(2024, 1, 5) },
            new() { Id = 2, CreateTime = new DateTime(2024, 6, 15) },
        };

        var result = SplitTableHelper.GroupByTimeTable(entityInfo, entities, null);

        Assert.Single(result);
        Assert.Equal("test_user", result["test_user"].TimeTableName);
        Assert.Equal(2, result["test_user"].Entities.Count);
    }

    #endregion

    #region NeedRowCountSplit Tests

    [Fact]
    public void NeedRowCountSplit_WithMaxRowCount_ReturnsTrue()
    {
        var entityInfo = EntityInfo.GetEntityInfo<RowCountLogEntity>();

        var result = SplitTableHelper.NeedRowCountSplit(entityInfo);

        Assert.True(result);
    }

    [Fact]
    public void NeedRowCountSplit_WithoutMaxRowCount_ReturnsFalse()
    {
        var entityInfo = EntityInfo.GetEntityInfo<SplitLogEntity>();

        var result = SplitTableHelper.NeedRowCountSplit(entityInfo);

        Assert.False(result);
    }

    [Fact]
    public void NeedRowCountSplit_TestUser_ReturnsFalse()
    {
        var entityInfo = EntityInfo.GetEntityInfo<TestUser>();

        var result = SplitTableHelper.NeedRowCountSplit(entityInfo);

        Assert.False(result);
    }

    #endregion

    #region NeedTimeSplit Tests

    [Fact]
    public void NeedTimeSplit_WithSplitType_ReturnsTrue()
    {
        var entityInfo = EntityInfo.GetEntityInfo<SplitLogEntity>();

        var result = SplitTableHelper.NeedTimeSplit(entityInfo);

        Assert.True(result);
    }

    [Fact]
    public void NeedTimeSplit_WithoutSplitType_ReturnsFalse()
    {
        var entityInfo = EntityInfo.GetEntityInfo<TestUser>();

        var result = SplitTableHelper.NeedTimeSplit(entityInfo);

        Assert.False(result);
    }

    [Fact]
    public void NeedTimeSplit_RowCountOnly_ReturnsFalse()
    {
        var entityInfo = EntityInfo.GetEntityInfo<RowCountLogEntity>();

        var result = SplitTableHelper.NeedTimeSplit(entityInfo);

        Assert.False(result);
    }

    #endregion

    #region IsHybridSplit Tests

    [Fact]
    public void IsHybridSplit_WithBothSplitTypeAndMaxRowCount_ReturnsTrue()
    {
        var entityInfo = EntityInfo.GetEntityInfo<HybridSplitLogEntity>();

        var result = SplitTableHelper.IsHybridSplit(entityInfo);

        Assert.True(result);
    }

    [Fact]
    public void IsHybridSplit_WithOnlySplitType_ReturnsFalse()
    {
        var entityInfo = EntityInfo.GetEntityInfo<SplitLogEntity>();

        var result = SplitTableHelper.IsHybridSplit(entityInfo);

        Assert.False(result);
    }

    [Fact]
    public void IsHybridSplit_WithOnlyMaxRowCount_ReturnsFalse()
    {
        var entityInfo = EntityInfo.GetEntityInfo<RowCountLogEntity>();

        var result = SplitTableHelper.IsHybridSplit(entityInfo);

        Assert.False(result);
    }

    [Fact]
    public void IsHybridSplit_WithNeither_ReturnsFalse()
    {
        var entityInfo = EntityInfo.GetEntityInfo<TestUser>();

        var result = SplitTableHelper.IsHybridSplit(entityInfo);

        Assert.False(result);
    }

    #endregion
}
