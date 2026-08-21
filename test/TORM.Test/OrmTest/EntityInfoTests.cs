using Xunit;

namespace ThingsGatewayRuntime.Test.OrmTest;

public class EntityInfoTests : OrmTestBase
{
    #region GetEntityInfo Tests

    [Fact]
    public void EntityInfo_GetEntityInfo_ReturnsCachedInstance()
    {
        var info1 = EntityInfo.GetEntityInfo<TestUser>();
        var info2 = EntityInfo.GetEntityInfo<TestUser>();

        Assert.Same(info1, info2);
    }

    [Fact]
    public void EntityInfo_GetEntityInfo_TableName_FromAttribute()
    {
        var info = EntityInfo.GetEntityInfo<TestUser>();

        Assert.Equal("test_user", info.TableName);
    }

    [Fact]
    public void EntityInfo_GetEntityInfo_Columns_NotEmpty()
    {
        var info = EntityInfo.GetEntityInfo<TestUser>();

        Assert.NotEmpty(info.Columns);
    }

    [Fact]
    public void EntityInfo_GetEntityInfo_PrimaryKey_Detected()
    {
        var info = EntityInfo.GetEntityInfo<TestUser>();
        var pkColumn = info.Columns.FirstOrDefault(c => c.IsPrimaryKey);

        Assert.NotNull(pkColumn);
        Assert.Equal("Id", pkColumn.PropertyName);
    }

    [Fact]
    public void EntityInfo_GetEntityInfo_Identity_Detected()
    {
        var info = EntityInfo.GetEntityInfo<TestUser>();
        var identityColumn = info.Columns.FirstOrDefault(c => c.IsIdentity);

        Assert.NotNull(identityColumn);
        Assert.Equal("Id", identityColumn.PropertyName);
    }

    [Fact]
    public void EntityInfo_GetEntityInfo_ColumnName_FromAttribute()
    {
        var info = EntityInfo.GetEntityInfo<TestUser>();
        var nameColumn = info.Columns.FirstOrDefault(c => c.PropertyName == "Name");

        Assert.NotNull(nameColumn);
        Assert.Equal("user_name", nameColumn.ColumnName);
    }

    [Fact]
    public void EntityInfo_GetEntityInfo_IgnoreColumn_NotIncluded()
    {
        var info = EntityInfo.GetEntityInfo<TestUser>();
        var ignoredColumn = info.Columns.FirstOrDefault(c => c.PropertyName == "IgnoredField");

        Assert.Null(ignoredColumn);
    }

    [Fact]
    public void EntityInfo_GetEntityInfo_CompositePK_BothDetected()
    {
        var info = EntityInfo.GetEntityInfo<TestOrder>();
        var pkColumns = info.Columns.Where(c => c.IsPrimaryKey).ToList();

        Assert.Equal(2, pkColumns.Count);
        Assert.Contains(pkColumns, c => c.PropertyName == "OrderId");
        Assert.Contains(pkColumns, c => c.PropertyName == "ProductId");
    }

    #endregion

    #region WithTableName Tests

    [Fact]
    public void EntityInfo_WithTableName_ReturnsNewInstance()
    {
        var info = EntityInfo.GetEntityInfo<TestUser>();
        var newInfo = info.WithTableName("custom_table");

        Assert.NotSame(info, newInfo);
        Assert.Equal("custom_table", newInfo.TableName);
        Assert.Equal("test_user", info.TableName);
    }

    [Fact]
    public void EntityInfo_WithTableName_PreservesColumns()
    {
        var info = EntityInfo.GetEntityInfo<TestUser>();
        var newInfo = info.WithTableName("custom_table");

        Assert.Equal(info.Columns.Count, newInfo.Columns.Count);
    }

    #endregion

    #region ColumnNameKeys Tests

    [Fact]
    public void EntityInfo_ColumnNameKeys_ContainsAllColumns()
    {
        var info = EntityInfo.GetEntityInfo<TestUser>();

        Assert.NotEmpty(info.ColumnNameKeys);
        Assert.Contains("user_name", info.ColumnNameKeys.Keys);
        Assert.Contains("Age", info.ColumnNameKeys.Keys);
    }

    /// <summary>
    /// 验证参数列映射同时支持实体属性名、数据库列名和大小写差异。
    /// </summary>
    [Fact]
    public void EntityInfo_ParameterColumnKeys_ContainsBothNameAliases()
    {
        var info = EntityInfo.GetEntityInfo<TestUser>();

        Assert.Same(info.ParameterColumnKeys["Name"], info.ParameterColumnKeys["user_name"]);
        Assert.Same(info.ParameterColumnKeys["name"], info.ParameterColumnKeys["USER_NAME"]);
    }

    #endregion

    #region IsJson Tests

    [Fact]
    public void EntityInfo_IsJson_DetectedFromAttribute()
    {
        var info = EntityInfo.GetEntityInfo<TestJsonEntity>();
        var payloadCol = info.Columns.FirstOrDefault(c => c.PropertyName == "Payload");
        var tagsCol = info.Columns.FirstOrDefault(c => c.PropertyName == "Tags");
        var nameCol = info.Columns.FirstOrDefault(c => c.PropertyName == "Name");

        Assert.True(payloadCol!.IsJson);
        Assert.True(tagsCol!.IsJson);
        Assert.False(nameCol!.IsJson);
    }

    #endregion

    #region ColumnDataType Tests

    [Fact]
    public void EntityInfo_ColumnDataType_FromAttribute()
    {
        var info = EntityInfo.GetEntityInfo<CfCustomType>();
        var remarkCol = info.Columns.FirstOrDefault(c => c.PropertyName == "Remark");

        Assert.NotNull(remarkCol);
        Assert.Equal("TEXT", remarkCol.ColumnDataType);
    }

    #endregion

    #region Entity Without Attribute Tests

    [OrmTable(TableName = "simple_entity")]
    public class SimpleEntity
    {
        public int Id { get; set; }
        public string? Name { get; set; }
    }

    [Fact]
    public void EntityInfo_SimpleEntity_DefaultTableName()
    {
        var info = EntityInfo.GetEntityInfo<SimpleEntity>();

        Assert.Equal("simple_entity", info.TableName);
    }

    [Fact]
    public void EntityInfo_SimpleEntity_NoPrimaryKey()
    {
        var info = EntityInfo.GetEntityInfo<SimpleEntity>();
        var pkColumns = info.Columns.Where(c => c.IsPrimaryKey).ToList();

        Assert.Empty(pkColumns);
    }

    #endregion

    #region Entity with ConfigId Tests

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
        public string? Name { get; set; }
    }

    [Fact]
    public void EntityInfo_ConfigId_FromAttribute()
    {
        var infoA = EntityInfo.GetEntityInfo<ConfigEntityA>();
        var infoB = EntityInfo.GetEntityInfo<ConfigEntityB>();

        Assert.Equal("db_a", infoA.ConfigId);
        Assert.Equal("db_b", infoB.ConfigId);
    }

    #endregion
}
