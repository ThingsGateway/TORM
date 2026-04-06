using Xunit;

namespace ThingsGatewayRuntime.Test.OrmTest;

public class OrmIndexAttributeTests
{
    #region OrmIndexAttribute Constructor Tests

    [Fact]
    public void Constructor_SingleColumn_SetsPropertiesCorrectly()
    {
        var attr = new OrmIndexAttribute("IX_Name", "Name", OrderByType.Asc);

        Assert.Equal("IX_Name", attr.Name);
        Assert.Single(attr.Columns);
        Assert.Equal("Name", attr.Columns[0]);
        Assert.Single(attr.OrderByTypes);
        Assert.Equal(OrderByType.Asc, attr.OrderByTypes[0]);
        Assert.False(attr.IsUnique);
    }

    [Fact]
    public void Constructor_SingleColumnUnique_SetsIsUnique()
    {
        var attr = new OrmIndexAttribute("IX_Code", "Code", OrderByType.Asc, true);

        Assert.Equal("IX_Code", attr.Name);
        Assert.True(attr.IsUnique);
    }

    [Fact]
    public void Constructor_TwoColumns_SetsPropertiesCorrectly()
    {
        var attr = new OrmIndexAttribute("IX_Name_Age", "Name", OrderByType.Asc, "Age", OrderByType.Desc);

        Assert.Equal("IX_Name_Age", attr.Name);
        Assert.Equal(2, attr.Columns.Length);
        Assert.Equal("Name", attr.Columns[0]);
        Assert.Equal("Age", attr.Columns[1]);
        Assert.Equal(2, attr.OrderByTypes.Length);
        Assert.Equal(OrderByType.Asc, attr.OrderByTypes[0]);
        Assert.Equal(OrderByType.Desc, attr.OrderByTypes[1]);
        Assert.False(attr.IsUnique);
    }

    [Fact]
    public void Constructor_TwoColumnsUnique_SetsIsUnique()
    {
        var attr = new OrmIndexAttribute("IX_Name_Code", "Name", OrderByType.Asc, "Code", OrderByType.Desc, true);

        Assert.True(attr.IsUnique);
    }

    [Fact]
    public void Constructor_ThreeColumns_SetsPropertiesCorrectly()
    {
        var attr = new OrmIndexAttribute("IX_A_B_C", "A", OrderByType.Asc, "B", OrderByType.Desc, "C", OrderByType.Asc);

        Assert.Equal("IX_A_B_C", attr.Name);
        Assert.Equal(3, attr.Columns.Length);
        Assert.Equal("A", attr.Columns[0]);
        Assert.Equal("B", attr.Columns[1]);
        Assert.Equal("C", attr.Columns[2]);
        Assert.Equal(3, attr.OrderByTypes.Length);
        Assert.Equal(OrderByType.Asc, attr.OrderByTypes[0]);
        Assert.Equal(OrderByType.Desc, attr.OrderByTypes[1]);
        Assert.Equal(OrderByType.Asc, attr.OrderByTypes[2]);
    }

    [Fact]
    public void Constructor_ThreeColumnsUnique_SetsIsUnique()
    {
        var attr = new OrmIndexAttribute("IX_A_B_C", "A", OrderByType.Asc, "B", OrderByType.Desc, "C", OrderByType.Asc, true);

        Assert.True(attr.IsUnique);
    }

    [Fact]
    public void Constructor_FourColumns_SetsPropertiesCorrectly()
    {
        var attr = new OrmIndexAttribute("IX_A_B_C_D", "A", OrderByType.Asc, "B", OrderByType.Desc, "C", OrderByType.Asc, "D", OrderByType.Desc);

        Assert.Equal("IX_A_B_C_D", attr.Name);
        Assert.Equal(4, attr.Columns.Length);
        Assert.Equal(4, attr.OrderByTypes.Length);
    }

    [Fact]
    public void Constructor_FourColumnsUnique_SetsIsUnique()
    {
        var attr = new OrmIndexAttribute("IX_A_B_C_D", "A", OrderByType.Asc, "B", OrderByType.Desc, "C", OrderByType.Asc, "D", OrderByType.Desc, true);

        Assert.True(attr.IsUnique);
    }

    #endregion

    #region OrderByType Tests

    [Fact]
    public void OrderByType_Asc_HasCorrectValue()
    {
        Assert.Equal(0, (int)OrderByType.Asc);
    }

    [Fact]
    public void OrderByType_Desc_HasCorrectValue()
    {
        Assert.Equal(1, (int)OrderByType.Desc);
    }

    #endregion
}

public class EntityIndexInfoTests
{
    #region Test Models with Indexes

    [OrmTable(TableName = "indexed_entity")]
    [OrmIndex("IX_Name", "Name", OrderByType.Asc)]
    public class SingleIndexEntity
    {
        [OrmColumn(IsPrimaryKey = true)]
        public int Id { get; set; }
        public string? Name { get; set; }
    }

    [OrmTable(TableName = "unique_index_entity")]
    [OrmIndex("IX_Code_Unique", "Code", OrderByType.Asc, true)]
    public class UniqueIndexEntity
    {
        [OrmColumn(IsPrimaryKey = true)]
        public int Id { get; set; }
        public string? Code { get; set; }
    }

    [OrmTable(TableName = "multi_column_index_entity")]
    [OrmIndex("IX_Name_Age", "Name", OrderByType.Asc, "Age", OrderByType.Desc)]
    public class MultiColumnIndexEntity
    {
        [OrmColumn(IsPrimaryKey = true)]
        public int Id { get; set; }
        public string? Name { get; set; }
        public int Age { get; set; }
    }

    [OrmTable(TableName = "multiple_indexes_entity")]
    [OrmIndex("IX_Name", "Name", OrderByType.Asc)]
    [OrmIndex("IX_Age", "Age", OrderByType.Desc)]
    public class MultipleIndexesEntity
    {
        [OrmColumn(IsPrimaryKey = true)]
        public int Id { get; set; }
        public string? Name { get; set; }
        public int Age { get; set; }
    }

    [OrmTable(TableName = "unique_multi_column_index_entity")]
    [OrmIndex("IX_Name_Code_Unique", "Name", OrderByType.Asc, "Code", OrderByType.Desc, true)]
    public class UniqueMultiColumnIndexEntity
    {
        [OrmColumn(IsPrimaryKey = true)]
        public int Id { get; set; }
        public string? Name { get; set; }
        public string? Code { get; set; }
    }

    [OrmTable(TableName = "column_name_mapping_index_entity")]
    [OrmIndex("IX_UserName", "Name", OrderByType.Asc)]
    public class ColumnNameMappingIndexEntity
    {
        [OrmColumn(IsPrimaryKey = true)]
        public int Id { get; set; }
        [OrmColumn(ColumnName = "user_name")]
        public string? Name { get; set; }
    }

    [OrmTable(TableName = "no_index_entity")]
    public class NoIndexEntity
    {
        [OrmColumn(IsPrimaryKey = true)]
        public int Id { get; set; }
        public string? Name { get; set; }
    }

    #endregion

    #region EntityInfo Index Tests

    [Fact]
    public void EntityInfo_SingleIndex_DetectedCorrectly()
    {
        var info = EntityInfo.GetEntityInfo<SingleIndexEntity>();

        Assert.Single(info.Indexes);
        var index = info.Indexes[0];
        Assert.Equal("IX_Name", index.Name);
        Assert.Single(index.Columns);
        Assert.Equal("Name", index.Columns[0]);
        Assert.False(index.IsUnique);
        Assert.Single(index.OrderByTypes);
        Assert.Equal(OrderByType.Asc, index.OrderByTypes[0]);
    }

    [Fact]
    public void EntityInfo_UniqueIndex_DetectedCorrectly()
    {
        var info = EntityInfo.GetEntityInfo<UniqueIndexEntity>();

        Assert.Single(info.Indexes);
        var index = info.Indexes[0];
        Assert.Equal("IX_Code_Unique", index.Name);
        Assert.True(index.IsUnique);
    }

    [Fact]
    public void EntityInfo_MultiColumnIndex_DetectedCorrectly()
    {
        var info = EntityInfo.GetEntityInfo<MultiColumnIndexEntity>();

        Assert.Single(info.Indexes);
        var index = info.Indexes[0];
        Assert.Equal("IX_Name_Age", index.Name);
        Assert.Equal(2, index.Columns.Count);
        Assert.Equal("Name", index.Columns[0]);
        Assert.Equal("Age", index.Columns[1]);
        Assert.Equal(2, index.OrderByTypes.Count);
        Assert.Equal(OrderByType.Asc, index.OrderByTypes[0]);
        Assert.Equal(OrderByType.Desc, index.OrderByTypes[1]);
    }

    [Fact]
    public void EntityInfo_MultipleIndexes_DetectedCorrectly()
    {
        var info = EntityInfo.GetEntityInfo<MultipleIndexesEntity>();

        Assert.Equal(2, info.Indexes.Count);

        var nameIndex = info.Indexes.FirstOrDefault(i => i.Name == "IX_Name");
        Assert.NotNull(nameIndex);
        Assert.Single(nameIndex.Columns);
        Assert.Equal("Name", nameIndex.Columns[0]);

        var ageIndex = info.Indexes.FirstOrDefault(i => i.Name == "IX_Age");
        Assert.NotNull(ageIndex);
        Assert.Single(ageIndex.Columns);
        Assert.Equal("Age", ageIndex.Columns[0]);
        Assert.Equal(OrderByType.Desc, ageIndex.OrderByTypes[0]);
    }

    [Fact]
    public void EntityInfo_UniqueMultiColumnIndex_DetectedCorrectly()
    {
        var info = EntityInfo.GetEntityInfo<UniqueMultiColumnIndexEntity>();

        Assert.Single(info.Indexes);
        var index = info.Indexes[0];
        Assert.True(index.IsUnique);
        Assert.Equal(2, index.Columns.Count);
    }

    [Fact]
    public void EntityInfo_ColumnNameMapping_UsesMappedName()
    {
        var info = EntityInfo.GetEntityInfo<ColumnNameMappingIndexEntity>();

        Assert.Single(info.Indexes);
        var index = info.Indexes[0];
        Assert.Single(index.Columns);
        Assert.Equal("user_name", index.Columns[0]);
    }

    [Fact]
    public void EntityInfo_NoIndex_ReturnsEmptyList()
    {
        var info = EntityInfo.GetEntityInfo<NoIndexEntity>();

        Assert.Empty(info.Indexes);
    }

    #endregion

    #region EntityIndexInfo Properties Tests

    [Fact]
    public void EntityIndexInfo_Name_IsSetCorrectly()
    {
        var info = EntityInfo.GetEntityInfo<SingleIndexEntity>();
        var index = info.Indexes[0];

        Assert.Equal("IX_Name", index.Name);
    }

    [Fact]
    public void EntityIndexInfo_Columns_IsReadOnly()
    {
        var info = EntityInfo.GetEntityInfo<MultiColumnIndexEntity>();
        var index = info.Indexes[0];

        Assert.IsAssignableFrom<IReadOnlyList<string>>(index.Columns);
    }

    [Fact]
    public void EntityIndexInfo_OrderByTypes_IsReadOnly()
    {
        var info = EntityInfo.GetEntityInfo<MultiColumnIndexEntity>();
        var index = info.Indexes[0];

        Assert.IsAssignableFrom<IReadOnlyList<OrderByType>>(index.OrderByTypes);
    }

    [Fact]
    public void EntityIndexInfo_IsUnique_DefaultFalse()
    {
        var info = EntityInfo.GetEntityInfo<SingleIndexEntity>();
        var index = info.Indexes[0];

        Assert.False(index.IsUnique);
    }

    #endregion
}
