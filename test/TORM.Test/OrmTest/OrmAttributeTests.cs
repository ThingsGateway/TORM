using Xunit;

namespace ThingsGatewayRuntime.Test.OrmTest;

public class OrmAttributeTests
{
    #region OrmColumnAttribute Tests

    [Fact]
    public void OrmColumnAttribute_DefaultValues()
    {
        var attr = new OrmColumnAttribute();

        Assert.Null(attr.ColumnName);
        Assert.False(attr.IsPrimaryKey);
        Assert.False(attr.IsIdentity);
        Assert.Null(attr.ColumnDataType);
        Assert.Equal(NullableState.NotSpecified, attr.IsNullable);
        Assert.Null(attr.ColumnDescription);
        Assert.False(attr.IsJson);
        Assert.Equal(0, attr.Length);
        Assert.False(attr.IsOnlyIgnoreUpdate);
        Assert.False(attr.IsOnlyIgnoreInsert);
        Assert.False(attr.Ignore);
    }

    [Fact]
    public void OrmColumnAttribute_ColumnName_SetCorrectly()
    {
        var attr = new OrmColumnAttribute { ColumnName = "custom_column" };

        Assert.Equal("custom_column", attr.ColumnName);
    }

    [Fact]
    public void OrmColumnAttribute_IsPrimaryKey_SetCorrectly()
    {
        var attr = new OrmColumnAttribute { IsPrimaryKey = true };

        Assert.True(attr.IsPrimaryKey);
    }

    [Fact]
    public void OrmColumnAttribute_IsIdentity_SetCorrectly()
    {
        var attr = new OrmColumnAttribute { IsIdentity = true };

        Assert.True(attr.IsIdentity);
    }

    [Fact]
    public void OrmColumnAttribute_ColumnDataType_SetCorrectly()
    {
        var attr = new OrmColumnAttribute { ColumnDataType = "nvarchar(50),varchar(50),TEXT" };

        Assert.Equal("nvarchar(50),varchar(50),TEXT", attr.ColumnDataType);
    }

    [Fact]
    public void OrmColumnAttribute_IsNullable_SetCorrectly()
    {
        var attrNullable = new OrmColumnAttribute { IsNullable = NullableState.Nullable };
        var attrNotNullable = new OrmColumnAttribute { IsNullable = NullableState.NotNullable };
        var attrNotSpecified = new OrmColumnAttribute { IsNullable = NullableState.NotSpecified };

        Assert.Equal(NullableState.Nullable, attrNullable.IsNullable);
        Assert.Equal(NullableState.NotNullable, attrNotNullable.IsNullable);
        Assert.Equal(NullableState.NotSpecified, attrNotSpecified.IsNullable);
    }

    [Fact]
    public void OrmColumnAttribute_ColumnDescription_SetCorrectly()
    {
        var attr = new OrmColumnAttribute { ColumnDescription = "This is a description" };

        Assert.Equal("This is a description", attr.ColumnDescription);
    }

    [Fact]
    public void OrmColumnAttribute_IsJson_SetCorrectly()
    {
        var attr = new OrmColumnAttribute { IsJson = true };

        Assert.True(attr.IsJson);
    }

    [Fact]
    public void OrmColumnAttribute_Length_SetCorrectly()
    {
        var attr = new OrmColumnAttribute { Length = 255 };

        Assert.Equal(255, attr.Length);
    }

    [Fact]
    public void OrmColumnAttribute_IsOnlyIgnoreUpdate_SetCorrectly()
    {
        var attr = new OrmColumnAttribute { IsOnlyIgnoreUpdate = true };

        Assert.True(attr.IsOnlyIgnoreUpdate);
    }

    [Fact]
    public void OrmColumnAttribute_IsOnlyIgnoreInsert_SetCorrectly()
    {
        var attr = new OrmColumnAttribute { IsOnlyIgnoreInsert = true };

        Assert.True(attr.IsOnlyIgnoreInsert);
    }

    [Fact]
    public void OrmColumnAttribute_Ignore_SetCorrectly()
    {
        var attr = new OrmColumnAttribute { Ignore = true };

        Assert.True(attr.Ignore);
    }

    #endregion

    #region OrmTableAttribute Tests

    [Fact]
    public void OrmTableAttribute_DefaultConstructor_DefaultValues()
    {
        var attr = new OrmTableAttribute();

        Assert.Null(attr.TableName);
        Assert.Null(attr.TableDescription);
        Assert.Equal(SplitTableType.None, attr.SplitType);
        Assert.Null(attr.SplitColumn);
        Assert.Equal(0, attr.MaxRowCount);
        Assert.Null(attr.ConfigId);
    }

    [Fact]
    public void OrmTableAttribute_TableNameConstructor_SetsTableName()
    {
        var attr = new OrmTableAttribute("my_table");

        Assert.Equal("my_table", attr.TableName);
    }

    [Fact]
    public void OrmTableAttribute_TableName_SetCorrectly()
    {
        var attr = new OrmTableAttribute { TableName = "custom_table" };

        Assert.Equal("custom_table", attr.TableName);
    }

    [Fact]
    public void OrmTableAttribute_TableDescription_SetCorrectly()
    {
        var attr = new OrmTableAttribute { TableDescription = "This is a table description" };

        Assert.Equal("This is a table description", attr.TableDescription);
    }

    [Fact]
    public void OrmTableAttribute_SplitType_SetCorrectly()
    {
        var attrDay = new OrmTableAttribute { SplitType = SplitTableType.Day };
        var attrMonth = new OrmTableAttribute { SplitType = SplitTableType.Month };
        var attrWeek = new OrmTableAttribute { SplitType = SplitTableType.Week };
        var attrQuarter = new OrmTableAttribute { SplitType = SplitTableType.Quarter };
        var attrYear = new OrmTableAttribute { SplitType = SplitTableType.Year };

        Assert.Equal(SplitTableType.Day, attrDay.SplitType);
        Assert.Equal(SplitTableType.Month, attrMonth.SplitType);
        Assert.Equal(SplitTableType.Week, attrWeek.SplitType);
        Assert.Equal(SplitTableType.Quarter, attrQuarter.SplitType);
        Assert.Equal(SplitTableType.Year, attrYear.SplitType);
    }

    [Fact]
    public void OrmTableAttribute_SplitColumn_SetCorrectly()
    {
        var attr = new OrmTableAttribute { SplitColumn = "CreateTime" };

        Assert.Equal("CreateTime", attr.SplitColumn);
    }

    [Fact]
    public void OrmTableAttribute_MaxRowCount_SetCorrectly()
    {
        var attr = new OrmTableAttribute { MaxRowCount = 10000 };

        Assert.Equal(10000, attr.MaxRowCount);
    }

    [Fact]
    public void OrmTableAttribute_ConfigId_SetCorrectly()
    {
        var attr = new OrmTableAttribute { ConfigId = "db_secondary" };

        Assert.Equal("db_secondary", attr.ConfigId);
    }

    #endregion

    #region OrmIgnoreAttribute Tests

    [Fact]
    public void OrmIgnoreAttribute_CanBeCreated()
    {
        var attr = new OrmIgnoreAttribute();

        Assert.NotNull(attr);
    }

    #endregion

    #region NullableState Enum Tests

    [Fact]
    public void NullableState_NotSpecified_HasCorrectValue()
    {
        Assert.Equal(0, (int)NullableState.NotSpecified);
    }

    [Fact]
    public void NullableState_Nullable_HasCorrectValue()
    {
        Assert.Equal(1, (int)NullableState.Nullable);
    }

    [Fact]
    public void NullableState_NotNullable_HasCorrectValue()
    {
        Assert.Equal(2, (int)NullableState.NotNullable);
    }

    #endregion

    #region EntityInfo Integration Tests

    [OrmTable(TableName = "full_attr_test")]
    public class FullAttributeTestEntity
    {
        [OrmColumn(IsPrimaryKey = true, IsIdentity = true)]
        public int Id { get; set; }

        [OrmColumn(ColumnName = "user_name", Length = 100, ColumnDescription = "User name")]
        public string? Name { get; set; }

        [OrmColumn(IsOnlyIgnoreUpdate = true)]
        public DateTime CreateTime { get; set; }

        [OrmColumn(IsOnlyIgnoreInsert = true)]
        public DateTime? UpdateTime { get; set; }

        [OrmColumn(IsJson = true)]
        public string? JsonData { get; set; }

        [OrmColumn(IsNullable = NullableState.NotNullable)]
        public string RequiredField { get; set; } = string.Empty;

        [OrmColumn(Ignore = true)]
        public string? IgnoredField { get; set; }

        [OrmIgnore]
        public string? AnotherIgnoredField { get; set; }
    }

    [Fact]
    public void EntityInfo_FullAttributeEntity_ParsesAllAttributes()
    {
        var info = EntityInfo.GetEntityInfo<FullAttributeTestEntity>();

        Assert.Equal("full_attr_test", info.TableName);

        var idColumn = info.Columns.First(c => c.PropertyName == "Id");
        Assert.True(idColumn.IsPrimaryKey);
        Assert.True(idColumn.IsIdentity);

        var nameColumn = info.Columns.First(c => c.PropertyName == "Name");
        Assert.Equal("user_name", nameColumn.ColumnName);
        Assert.Equal(100, nameColumn.Length);
        Assert.Equal("User name", nameColumn.ColumnDescription);

        var createTimeColumn = info.Columns.First(c => c.PropertyName == "CreateTime");
        Assert.True(createTimeColumn.IsOnlyIgnoreUpdate);
        Assert.False(createTimeColumn.IsOnlyIgnoreInsert);

        var updateTimeColumn = info.Columns.First(c => c.PropertyName == "UpdateTime");
        Assert.False(updateTimeColumn.IsOnlyIgnoreUpdate);
        Assert.True(updateTimeColumn.IsOnlyIgnoreInsert);

        var jsonDataColumn = info.Columns.First(c => c.PropertyName == "JsonData");
        Assert.True(jsonDataColumn.IsJson);

        var requiredColumn = info.Columns.First(c => c.PropertyName == "RequiredField");
        Assert.False(requiredColumn.IsNullable);

        Assert.DoesNotContain(info.Columns, c => c.PropertyName == "IgnoredField");
        Assert.DoesNotContain(info.Columns, c => c.PropertyName == "AnotherIgnoredField");
    }

    #endregion

    #region SplitTable Attribute Integration Tests

    [OrmTable(TableName = "split_test_month", SplitType = SplitTableType.Month, SplitColumn = "CreatedAt")]
    public class SplitTestMonthEntity
    {
        [OrmColumn(IsPrimaryKey = true)]
        public int Id { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    [OrmTable(TableName = "split_test_row", MaxRowCount = 1000)]
    public class SplitTestRowEntity
    {
        [OrmColumn(IsPrimaryKey = true)]
        public int Id { get; set; }
    }

    [OrmTable(TableName = "split_test_hybrid", SplitType = SplitTableType.Month, SplitColumn = "CreatedAt", MaxRowCount = 5000)]
    public class SplitTestHybridEntity
    {
        [OrmColumn(IsPrimaryKey = true)]
        public int Id { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    [Fact]
    public void EntityInfo_SplitTestMonthEntity_ParsesSplitAttributes()
    {
        var info = EntityInfo.GetEntityInfo<SplitTestMonthEntity>();

        Assert.Equal(SplitTableType.Month, info.SplitType);
        Assert.Equal("CreatedAt", info.SplitColumn);
        Assert.Equal(0, info.MaxRowCount);
    }

    [Fact]
    public void EntityInfo_SplitTestRowEntity_ParsesMaxRowCount()
    {
        var info = EntityInfo.GetEntityInfo<SplitTestRowEntity>();

        Assert.Equal(SplitTableType.None, info.SplitType);
        Assert.Equal(1000, info.MaxRowCount);
    }

    [Fact]
    public void EntityInfo_SplitTestHybridEntity_ParsesHybridSplit()
    {
        var info = EntityInfo.GetEntityInfo<SplitTestHybridEntity>();

        Assert.Equal(SplitTableType.Month, info.SplitType);
        Assert.Equal("CreatedAt", info.SplitColumn);
        Assert.Equal(5000, info.MaxRowCount);
    }

    #endregion

    #region ConfigId Integration Tests

    [OrmTable(TableName = "config_test_a", ConfigId = "primary_db")]
    public class ConfigTestEntityA
    {
        [OrmColumn(IsPrimaryKey = true)]
        public int Id { get; set; }
    }

    [OrmTable(TableName = "config_test_b", ConfigId = "secondary_db")]
    public class ConfigTestEntityB
    {
        [OrmColumn(IsPrimaryKey = true)]
        public int Id { get; set; }
    }

    [Fact]
    public void EntityInfo_ConfigTestEntityA_ParsesConfigId()
    {
        var info = EntityInfo.GetEntityInfo<ConfigTestEntityA>();

        Assert.Equal("primary_db", info.ConfigId);
    }

    [Fact]
    public void EntityInfo_ConfigTestEntityB_ParsesConfigId()
    {
        var info = EntityInfo.GetEntityInfo<ConfigTestEntityB>();

        Assert.Equal("secondary_db", info.ConfigId);
    }

    #endregion
}
