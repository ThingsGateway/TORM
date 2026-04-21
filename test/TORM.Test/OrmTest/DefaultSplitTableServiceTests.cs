using Xunit;

namespace ThingsGatewayRuntime.Test.OrmTest;

public class DefaultSplitTableServiceTests
{
    #region Constructor Tests

    [Fact]
    public void Constructor_ValidSplitType_CreatesInstance()
    {
        var service = new DefaultSplitTableService(SplitTableType.Month);
        Assert.NotNull(service);
    }

    #endregion

    #region Day Split Tests

    [Fact]
    public void GetTableName_Day_SpecificDate_ReturnsCorrectSuffix()
    {
        var service = new DefaultSplitTableService(SplitTableType.Day);
        var result = service.GetTableName("log", new DateTime(2024, 1, 15));

        Assert.Equal("log_20240115", result);
    }

    [Fact]
    public void GetTableName_Day_FirstDayOfYear_ReturnsCorrectSuffix()
    {
        var service = new DefaultSplitTableService(SplitTableType.Day);
        var result = service.GetTableName("log", new DateTime(2024, 1, 1));

        Assert.Equal("log_20240101", result);
    }

    [Fact]
    public void GetTableName_Day_LastDayOfYear_ReturnsCorrectSuffix()
    {
        var service = new DefaultSplitTableService(SplitTableType.Day);
        var result = service.GetTableName("log", new DateTime(2024, 12, 31));

        Assert.Equal("log_20241231", result);
    }

    [Fact]
    public void GetTableName_Day_MidYear_ReturnsCorrectSuffix()
    {
        var service = new DefaultSplitTableService(SplitTableType.Day);
        var result = service.GetTableName("log", new DateTime(2024, 6, 15));

        Assert.Equal("log_20240615", result);
    }

    [Fact]
    public void GetTableNames_Day_SingleDay_ReturnsOneTable()
    {
        var service = new DefaultSplitTableService(SplitTableType.Day);
        var result = service.GetTableNames("log", new DateTime(2024, 1, 15), new DateTime(2024, 1, 15));

        Assert.Single(result);
        Assert.Equal("log_20240115", result[0]);
    }

    [Fact]
    public void GetTableNames_Day_MultipleDays_ReturnsCorrectTables()
    {
        var service = new DefaultSplitTableService(SplitTableType.Day);
        var result = service.GetTableNames("log", new DateTime(2024, 1, 1), new DateTime(2024, 1, 3));

        Assert.Equal(3, result.Count);
        Assert.Equal("log_20240101", result[0]);
        Assert.Equal("log_20240102", result[1]);
        Assert.Equal("log_20240103", result[2]);
    }

    [Fact]
    public void GetTableNames_Day_CrossMonth_ReturnsCorrectTables()
    {
        var service = new DefaultSplitTableService(SplitTableType.Day);
        var result = service.GetTableNames("log", new DateTime(2024, 1, 30), new DateTime(2024, 2, 2));

        Assert.Equal(4, result.Count);
        Assert.Equal("log_20240130", result[0]);
        Assert.Equal("log_20240131", result[1]);
        Assert.Equal("log_20240201", result[2]);
        Assert.Equal("log_20240202", result[3]);
    }

    [Fact]
    public void GetTableNames_Day_CrossYear_ReturnsCorrectTables()
    {
        var service = new DefaultSplitTableService(SplitTableType.Day);
        var result = service.GetTableNames("log", new DateTime(2024, 12, 30), new DateTime(2025, 1, 2));

        Assert.Equal(4, result.Count);
        Assert.Equal("log_20241230", result[0]);
        Assert.Equal("log_20241231", result[1]);
        Assert.Equal("log_20250101", result[2]);
        Assert.Equal("log_20250102", result[3]);
    }

    [Fact]
    public void GetTableNames_Day_SameDate_ReturnsOneTable()
    {
        var service = new DefaultSplitTableService(SplitTableType.Day);
        var sameDate = new DateTime(2024, 6, 15);
        var result = service.GetTableNames("log", sameDate, sameDate);

        Assert.Single(result);
        Assert.Equal("log_20240615", result[0]);
    }

    #endregion

    #region Month Split Tests

    [Fact]
    public void GetTableName_Month_January2024_ReturnsCorrectSuffix()
    {
        var service = new DefaultSplitTableService(SplitTableType.Month);
        var result = service.GetTableName("log", new DateTime(2024, 1, 15));

        Assert.Equal("log_202401", result);
    }

    [Fact]
    public void GetTableName_Month_December2024_ReturnsCorrectSuffix()
    {
        var service = new DefaultSplitTableService(SplitTableType.Month);
        var result = service.GetTableName("log", new DateTime(2024, 12, 31));

        Assert.Equal("log_202412", result);
    }

    [Fact]
    public void GetTableName_Month_MidYear_ReturnsCorrectSuffix()
    {
        var service = new DefaultSplitTableService(SplitTableType.Month);
        var result = service.GetTableName("log", new DateTime(2024, 6, 15));

        Assert.Equal("log_202406", result);
    }

    [Fact]
    public void GetTableNames_Month_SingleMonth_ReturnsOneTable()
    {
        var service = new DefaultSplitTableService(SplitTableType.Month);
        var result = service.GetTableNames("log", new DateTime(2024, 1, 1), new DateTime(2024, 1, 31));

        Assert.Single(result);
        Assert.Equal("log_202401", result[0]);
    }

    [Fact]
    public void GetTableNames_Month_MultipleMonths_ReturnsCorrectTables()
    {
        var service = new DefaultSplitTableService(SplitTableType.Month);
        var result = service.GetTableNames("log", new DateTime(2024, 1, 1), new DateTime(2024, 3, 31));

        Assert.Equal(3, result.Count);
        Assert.Equal("log_202401", result[0]);
        Assert.Equal("log_202402", result[1]);
        Assert.Equal("log_202403", result[2]);
    }

    [Fact]
    public void GetTableNames_Month_CrossYear_ReturnsCorrectTables()
    {
        var service = new DefaultSplitTableService(SplitTableType.Month);
        var result = service.GetTableNames("log", new DateTime(2024, 11, 1), new DateTime(2025, 2, 28));

        Assert.Equal(4, result.Count);
        Assert.Equal("log_202411", result[0]);
        Assert.Equal("log_202412", result[1]);
        Assert.Equal("log_202501", result[2]);
        Assert.Equal("log_202502", result[3]);
    }

    #endregion

    #region Week Split Tests

    [Fact]
    public void GetTableName_Week_Monday_ReturnsCorrectSuffix()
    {
        var service = new DefaultSplitTableService(SplitTableType.Week);
        var monday = new DateTime(2024, 1, 1);
        Assert.Equal(DayOfWeek.Monday, monday.DayOfWeek);

        var result = service.GetTableName("log", monday);

        Assert.Equal("log_20240101", result);
    }

    [Fact]
    public void GetTableName_Week_Wednesday_ReturnsMondaySuffix()
    {
        var service = new DefaultSplitTableService(SplitTableType.Week);
        var wednesday = new DateTime(2024, 1, 3);
        Assert.Equal(DayOfWeek.Wednesday, wednesday.DayOfWeek);

        var result = service.GetTableName("log", wednesday);

        Assert.Equal("log_20240101", result);
    }

    [Fact]
    public void GetTableName_Week_Sunday_ReturnsMondaySuffix()
    {
        var service = new DefaultSplitTableService(SplitTableType.Week);
        var sunday = new DateTime(2024, 1, 7);
        Assert.Equal(DayOfWeek.Sunday, sunday.DayOfWeek);

        var result = service.GetTableName("log", sunday);

        Assert.Equal("log_20240101", result);
    }

    [Fact]
    public void GetTableName_Week_NextWeek_ReturnsNextMondaySuffix()
    {
        var service = new DefaultSplitTableService(SplitTableType.Week);
        var nextMonday = new DateTime(2024, 1, 8);
        Assert.Equal(DayOfWeek.Monday, nextMonday.DayOfWeek);

        var result = service.GetTableName("log", nextMonday);

        Assert.Equal("log_20240108", result);
    }

    [Fact]
    public void GetTableNames_Week_SingleWeek_ReturnsOneTable()
    {
        var service = new DefaultSplitTableService(SplitTableType.Week);
        var result = service.GetTableNames("log", new DateTime(2024, 1, 1), new DateTime(2024, 1, 7));

        Assert.Single(result);
        Assert.Equal("log_20240101", result[0]);
    }

    [Fact]
    public void GetTableNames_Week_MultipleWeeks_ReturnsCorrectTables()
    {
        var service = new DefaultSplitTableService(SplitTableType.Week);
        var result = service.GetTableNames("log", new DateTime(2024, 1, 1), new DateTime(2024, 1, 21));

        Assert.Equal(3, result.Count);
        Assert.Equal("log_20240101", result[0]);
        Assert.Equal("log_20240108", result[1]);
        Assert.Equal("log_20240115", result[2]);
    }

    [Fact]
    public void GetTableNames_Week_CrossMonth_ReturnsCorrectTables()
    {
        var service = new DefaultSplitTableService(SplitTableType.Week);
        var result = service.GetTableNames("log", new DateTime(2024, 1, 29), new DateTime(2024, 2, 4));

        Assert.Single(result);
        Assert.Equal("log_20240129", result[0]);
    }

    [Fact]
    public void GetTableNames_Week_TwoWeeksCrossMonth_ReturnsCorrectTables()
    {
        var service = new DefaultSplitTableService(SplitTableType.Week);
        var result = service.GetTableNames("log", new DateTime(2024, 1, 29), new DateTime(2024, 2, 11));

        Assert.Equal(2, result.Count);
        Assert.Equal("log_20240129", result[0]);
        Assert.Equal("log_20240205", result[1]);
    }

    #endregion

    #region Quarter Split Tests

    [Fact]
    public void GetTableName_Quarter_Q1_ReturnsCorrectSuffix()
    {
        var service = new DefaultSplitTableService(SplitTableType.Quarter);

        Assert.Equal("log_2024Q1", service.GetTableName("log", new DateTime(2024, 1, 15)));
        Assert.Equal("log_2024Q1", service.GetTableName("log", new DateTime(2024, 2, 28)));
        Assert.Equal("log_2024Q1", service.GetTableName("log", new DateTime(2024, 3, 31)));
    }

    [Fact]
    public void GetTableName_Quarter_Q2_ReturnsCorrectSuffix()
    {
        var service = new DefaultSplitTableService(SplitTableType.Quarter);

        Assert.Equal("log_2024Q2", service.GetTableName("log", new DateTime(2024, 4, 1)));
        Assert.Equal("log_2024Q2", service.GetTableName("log", new DateTime(2024, 5, 15)));
        Assert.Equal("log_2024Q2", service.GetTableName("log", new DateTime(2024, 6, 30)));
    }

    [Fact]
    public void GetTableName_Quarter_Q3_ReturnsCorrectSuffix()
    {
        var service = new DefaultSplitTableService(SplitTableType.Quarter);

        Assert.Equal("log_2024Q3", service.GetTableName("log", new DateTime(2024, 7, 1)));
        Assert.Equal("log_2024Q3", service.GetTableName("log", new DateTime(2024, 8, 15)));
        Assert.Equal("log_2024Q3", service.GetTableName("log", new DateTime(2024, 9, 30)));
    }

    [Fact]
    public void GetTableName_Quarter_Q4_ReturnsCorrectSuffix()
    {
        var service = new DefaultSplitTableService(SplitTableType.Quarter);

        Assert.Equal("log_2024Q4", service.GetTableName("log", new DateTime(2024, 10, 1)));
        Assert.Equal("log_2024Q4", service.GetTableName("log", new DateTime(2024, 11, 15)));
        Assert.Equal("log_2024Q4", service.GetTableName("log", new DateTime(2024, 12, 31)));
    }

    [Fact]
    public void GetTableNames_Quarter_SingleQuarter_ReturnsOneTable()
    {
        var service = new DefaultSplitTableService(SplitTableType.Quarter);
        var result = service.GetTableNames("log", new DateTime(2024, 1, 1), new DateTime(2024, 3, 31));

        Assert.Single(result);
        Assert.Equal("log_2024Q1", result[0]);
    }

    [Fact]
    public void GetTableNames_Quarter_MultipleQuarters_ReturnsCorrectTables()
    {
        var service = new DefaultSplitTableService(SplitTableType.Quarter);
        var result = service.GetTableNames("log", new DateTime(2024, 1, 1), new DateTime(2024, 9, 30));

        Assert.Equal(3, result.Count);
        Assert.Equal("log_2024Q1", result[0]);
        Assert.Equal("log_2024Q2", result[1]);
        Assert.Equal("log_2024Q3", result[2]);
    }

    [Fact]
    public void GetTableNames_Quarter_CrossYear_ReturnsCorrectTables()
    {
        var service = new DefaultSplitTableService(SplitTableType.Quarter);
        var result = service.GetTableNames("log", new DateTime(2024, 10, 1), new DateTime(2025, 3, 31));

        Assert.Equal(2, result.Count);
        Assert.Equal("log_2024Q4", result[0]);
        Assert.Equal("log_2025Q1", result[1]);
    }

    #endregion

    #region Year Split Tests

    [Fact]
    public void GetTableName_Year_2024_ReturnsCorrectSuffix()
    {
        var service = new DefaultSplitTableService(SplitTableType.Year);
        var result = service.GetTableName("log", new DateTime(2024, 6, 15));

        Assert.Equal("log_2024", result);
    }

    [Fact]
    public void GetTableName_Year_2025_ReturnsCorrectSuffix()
    {
        var service = new DefaultSplitTableService(SplitTableType.Year);
        var result = service.GetTableName("log", new DateTime(2025, 12, 31));

        Assert.Equal("log_2025", result);
    }

    [Fact]
    public void GetTableName_Year_January1_ReturnsCorrectSuffix()
    {
        var service = new DefaultSplitTableService(SplitTableType.Year);
        var result = service.GetTableName("log", new DateTime(2024, 1, 1));

        Assert.Equal("log_2024", result);
    }

    [Fact]
    public void GetTableNames_Year_SingleYear_ReturnsOneTable()
    {
        var service = new DefaultSplitTableService(SplitTableType.Year);
        var result = service.GetTableNames("log", new DateTime(2024, 1, 1), new DateTime(2024, 12, 31));

        Assert.Single(result);
        Assert.Equal("log_2024", result[0]);
    }

    [Fact]
    public void GetTableNames_Year_MultipleYears_ReturnsCorrectTables()
    {
        var service = new DefaultSplitTableService(SplitTableType.Year);
        var result = service.GetTableNames("log", new DateTime(2022, 1, 1), new DateTime(2024, 12, 31));

        Assert.Equal(3, result.Count);
        Assert.Equal("log_2022", result[0]);
        Assert.Equal("log_2023", result[1]);
        Assert.Equal("log_2024", result[2]);
    }

    [Fact]
    public void GetTableNames_Year_SameStartAndEnd_ReturnsOneTable()
    {
        var service = new DefaultSplitTableService(SplitTableType.Year);
        var result = service.GetTableNames("log", new DateTime(2024, 6, 15), new DateTime(2024, 6, 15));

        Assert.Single(result);
        Assert.Equal("log_2024", result[0]);
    }

    #endregion

    #region None Split Tests

    [Fact]
    public void GetTableName_None_ReturnsBaseTableName()
    {
        var service = new DefaultSplitTableService(SplitTableType.None);
        var result = service.GetTableName("log", new DateTime(2024, 6, 15));

        Assert.Equal("log", result);
    }

    [Fact]
    public void GetTableNames_None_SingleDay_ReturnsBaseTableName()
    {
        var service = new DefaultSplitTableService(SplitTableType.None);
        var result = service.GetTableNames("log", new DateTime(2024, 1, 1), new DateTime(2024, 1, 1));

        Assert.Single(result);
        Assert.Equal("log", result[0]);
    }

    [Fact]
    public void GetTableNames_None_MultipleDays_ReturnsBaseTableNameForEachDay()
    {
        var service = new DefaultSplitTableService(SplitTableType.None);
        var result = service.GetTableNames("log", new DateTime(2024, 1, 1), new DateTime(2024, 1, 3));

        Assert.Equal(3, result.Count);
        Assert.All(result, r => Assert.Equal("log", r));
    }

    #endregion

    #region TryParseTableTime Tests

    [Fact]
    public void TryParseTableTime_Day_ValidTable_ReturnsTrue()
    {
        var service = new DefaultSplitTableService(SplitTableType.Day);
        var result = service.TryParseTableTime("log_20240115", "log", out var time);

        Assert.True(result);
        Assert.Equal(new DateTime(2024, 1, 15), time);
    }

    [Fact]
    public void TryParseTableTime_Day_InvalidFormat_ReturnsFalse()
    {
        var service = new DefaultSplitTableService(SplitTableType.Day);
        var result = service.TryParseTableTime("log_202401", "log", out var time);

        Assert.False(result);
        Assert.Null(time);
    }

    [Fact]
    public void TryParseTableTime_Month_ValidTable_ReturnsTrue()
    {
        var service = new DefaultSplitTableService(SplitTableType.Month);
        var result = service.TryParseTableTime("log_202401", "log", out var time);

        Assert.True(result);
        Assert.Equal(new DateTime(2024, 1, 1), time);
    }

    [Fact]
    public void TryParseTableTime_Month_InvalidFormat_ReturnsFalse()
    {
        var service = new DefaultSplitTableService(SplitTableType.Month);
        var result = service.TryParseTableTime("log_20240115", "log", out var time);

        Assert.False(result);
        Assert.Null(time);
    }

    [Fact]
    public void TryParseTableTime_Week_ValidTable_ReturnsTrue()
    {
        var service = new DefaultSplitTableService(SplitTableType.Week);
        var result = service.TryParseTableTime("log_20240101", "log", out var time);

        Assert.True(result);
        Assert.Equal(new DateTime(2024, 1, 1), time);
    }

    [Fact]
    public void TryParseTableTime_Quarter_ValidTable_ReturnsTrue()
    {
        var service = new DefaultSplitTableService(SplitTableType.Quarter);
        var result = service.TryParseTableTime("log_2024Q1", "log", out var time);

        Assert.True(result);
        Assert.Equal(new DateTime(2024, 1, 1), time);
    }

    [Fact]
    public void TryParseTableTime_Quarter_Q2_ReturnsCorrectTime()
    {
        var service = new DefaultSplitTableService(SplitTableType.Quarter);
        var result = service.TryParseTableTime("log_2024Q2", "log", out var time);

        Assert.True(result);
        Assert.Equal(new DateTime(2024, 4, 1), time);
    }

    [Fact]
    public void TryParseTableTime_Quarter_Q4_ReturnsCorrectTime()
    {
        var service = new DefaultSplitTableService(SplitTableType.Quarter);
        var result = service.TryParseTableTime("log_2024Q4", "log", out var time);

        Assert.True(result);
        Assert.Equal(new DateTime(2024, 10, 1), time);
    }

    [Fact]
    public void TryParseTableTime_Quarter_InvalidFormat_ReturnsFalse()
    {
        var service = new DefaultSplitTableService(SplitTableType.Quarter);
        var result = service.TryParseTableTime("log_202401", "log", out var time);

        Assert.False(result);
        Assert.Null(time);
    }

    [Fact]
    public void TryParseTableTime_Year_ValidTable_ReturnsTrue()
    {
        var service = new DefaultSplitTableService(SplitTableType.Year);
        var result = service.TryParseTableTime("log_2024", "log", out var time);

        Assert.True(result);
        Assert.Equal(new DateTime(2024, 1, 1), time);
    }

    [Fact]
    public void TryParseTableTime_Year_InvalidFormat_ReturnsFalse()
    {
        var service = new DefaultSplitTableService(SplitTableType.Year);
        var result = service.TryParseTableTime("log_202401", "log", out var time);

        Assert.False(result);
        Assert.Null(time);
    }

    [Fact]
    public void TryParseTableTime_WrongBaseTable_ReturnsFalse()
    {
        var service = new DefaultSplitTableService(SplitTableType.Month);
        var result = service.TryParseTableTime("other_202401", "log", out var time);

        Assert.False(result);
        Assert.Null(time);
    }

    [Fact]
    public void TryParseTableTime_NoSuffix_ReturnsFalse()
    {
        var service = new DefaultSplitTableService(SplitTableType.Month);
        var result = service.TryParseTableTime("log_", "log", out var time);

        Assert.False(result);
        Assert.Null(time);
    }

    [Fact]
    public void TryParseTableTime_None_ReturnsFalse()
    {
        var service = new DefaultSplitTableService(SplitTableType.None);
        var result = service.TryParseTableTime("log", "log", out var time);

        Assert.False(result);
        Assert.Null(time);
    }

    #endregion

    #region Edge Cases

    [Fact]
    public void GetTableName_EmptyBaseTableName_ReturnsSuffixOnly()
    {
        var service = new DefaultSplitTableService(SplitTableType.Month);
        var result = service.GetTableName("", new DateTime(2024, 1, 1));

        Assert.Equal("_202401", result);
    }

    [Fact]
    public void GetTableNames_StartAfterEnd_ReturnsEmptyOrSingle()
    {
        var service = new DefaultSplitTableService(SplitTableType.Month);
        var result = service.GetTableNames("log", new DateTime(2024, 12, 1), new DateTime(2024, 1, 1));

        Assert.Empty(result);
    }

    [Fact]
    public void GetTableNames_SameStartAndEnd_ReturnsOneTable()
    {
        var service = new DefaultSplitTableService(SplitTableType.Month);
        var sameDate = new DateTime(2024, 6, 15);
        var result = service.GetTableNames("log", sameDate, sameDate);

        Assert.Single(result);
        Assert.Equal("log_202406", result[0]);
    }

    #endregion
}
