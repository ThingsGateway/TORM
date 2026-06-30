using Xunit;

namespace ThingsGatewayRuntime.Test.OrmTest;

public class DataExecutingEventArgsTests
{
    #region Constructor Tests

    [Fact]
    public void Constructor_Default_DoesNotThrow()
    {
        var args = new DataExecutingEventArgs();
        Assert.NotNull(args);
    }

    [Fact]
    public void Constructor_WithParameters_SetsPropertiesCorrectly()
    {
        var entity = new TestUser { Id = 1, Name = "Test" };
        var entityInfo = EntityInfo.GetEntityInfo<TestUser>();
        var column = entityInfo.Columns.First(c => c.PropertyName == "Name");

        var args = new DataExecutingEventArgs(entity, column, "test_user", DataExecutingType.Insert, "TestValue");

        Assert.Same(entity, args.Entity);
        Assert.Same(column, args.Column);
        Assert.Equal("test_user", args.TableName);
        Assert.Equal(DataExecutingType.Insert, args.DataExecutingType);
        Assert.Equal("TestValue", args.Value);
    }

    #endregion

    #region Reset Tests

    [Fact]
    public void Reset_UpdatesAllProperties()
    {
        var args = new DataExecutingEventArgs();
        var entity = new TestUser { Id = 2, Name = "Reset" };
        var entityInfo = EntityInfo.GetEntityInfo<TestUser>();
        var column = entityInfo.Columns.First(c => c.PropertyName == "Age");

        args.Reset(entity, column, "new_table", DataExecutingType.Update, 25);

        Assert.Same(entity, args.Entity);
        Assert.Same(column, args.Column);
        Assert.Equal("new_table", args.TableName);
        Assert.Equal(DataExecutingType.Update, args.DataExecutingType);
        Assert.Equal(25, args.Value);
    }

    [Fact]
    public void Reset_CanBeCalledMultipleTimes()
    {
        var args = new DataExecutingEventArgs();
        var entity1 = new TestUser { Id = 1 };
        var entity2 = new TestUser { Id = 2 };
        var entityInfo = EntityInfo.GetEntityInfo<TestUser>();
        var column = entityInfo.Columns.First(c => c.PropertyName == "Name");

        args.Reset(entity1, column, "table1", DataExecutingType.Insert, "value1");
        Assert.Same(entity1, args.Entity);

        args.Reset(entity2, column, "table2", DataExecutingType.Update, "value2");
        Assert.Same(entity2, args.Entity);
        Assert.Equal("table2", args.TableName);
        Assert.Equal(DataExecutingType.Update, args.DataExecutingType);
    }

    #endregion

    #region Value Property Tests

    [Fact]
    public void Value_CanBeSetToNull()
    {
        var args = new DataExecutingEventArgs
        {
            Value = "initial"
        };

        args.Value = null;

        Assert.Null(args.Value);
    }

    [Fact]
    public void Value_CanBeSetToDifferentTypes()
    {
        var args = new DataExecutingEventArgs();

        args.Value = "string";
        Assert.Equal("string", args.Value);

        args.Value = 123;
        Assert.Equal(123, args.Value);

        args.Value = DateTime.Now;
        Assert.IsType<DateTime>(args.Value);

        args.Value = true;
        Assert.True((bool)args.Value!);
    }

    [Fact]
    public void Value_CanBeModifiedAfterConstruction()
    {
        var entity = new TestUser { Id = 1 };
        var entityInfo = EntityInfo.GetEntityInfo<TestUser>();
        var column = entityInfo.Columns.First(c => c.PropertyName == "Name");

        var args = new DataExecutingEventArgs(entity, column, "test_user", DataExecutingType.Insert, "Original");

        args.Value = "Modified";

        Assert.Equal("Modified", args.Value);
    }

    #endregion

    #region DataExecutingType Tests

    [Fact]
    public void DataExecutingType_Insert_HasCorrectValue()
    {
        Assert.Equal(0, (int)DataExecutingType.Insert);
    }

    [Fact]
    public void DataExecutingType_Update_HasCorrectValue()
    {
        Assert.Equal(1, (int)DataExecutingType.Update);
    }

    [Fact]
    public void DataExecutingType_Upsert_HasCorrectValue()
    {
        Assert.Equal(2, (int)DataExecutingType.Upsert);
    }

    [Fact]
    public void DataExecutingType_Delete_HasCorrectValue()
    {
        Assert.Equal(3, (int)DataExecutingType.Delete);
    }

    [Fact]
    public void Constructor_InsertType_SetsCorrectly()
    {
        var args = new DataExecutingEventArgs();
        args.Reset(new TestUser(), EntityInfo.GetEntityInfo<TestUser>().Columns[0], "table", DataExecutingType.Insert, null);

        Assert.Equal(DataExecutingType.Insert, args.DataExecutingType);
    }

    [Fact]
    public void Constructor_UpdateType_SetsCorrectly()
    {
        var args = new DataExecutingEventArgs();
        args.Reset(new TestUser(), EntityInfo.GetEntityInfo<TestUser>().Columns[0], "table", DataExecutingType.Update, null);

        Assert.Equal(DataExecutingType.Update, args.DataExecutingType);
    }

    [Fact]
    public void Constructor_UpsertType_SetsCorrectly()
    {
        var args = new DataExecutingEventArgs();
        args.Reset(new TestUser(), EntityInfo.GetEntityInfo<TestUser>().Columns[0], "table", DataExecutingType.Upsert, null);

        Assert.Equal(DataExecutingType.Upsert, args.DataExecutingType);
    }

    #endregion

    #region Entity Property Tests

    [Fact]
    public void Entity_CanBeAnyObjectType()
    {
        var entity = new TestOrder { OrderId = 1, ProductId = 2 };
        var entityInfo = EntityInfo.GetEntityInfo<TestOrder>();
        var column = entityInfo.Columns.First(c => c.PropertyName == "OrderName");

        var args = new DataExecutingEventArgs(entity, column, "test_order", DataExecutingType.Insert, "Order1");

        Assert.Same(entity, args.Entity);
        Assert.IsType<TestOrder>(args.Entity);
    }

    #endregion

    #region Column Property Tests

    [Fact]
    public void Column_ContainsCorrectMetadata()
    {
        var entity = new TestUser { Id = 1 };
        var entityInfo = EntityInfo.GetEntityInfo<TestUser>();
        var column = entityInfo.Columns.First(c => c.PropertyName == "Name");

        var args = new DataExecutingEventArgs(entity, column, "test_user", DataExecutingType.Insert, "Test");

        Assert.Equal("Name", args.Column.PropertyName);
        Assert.Equal("user_name", args.Column.ColumnName);
        Assert.False(args.Column.IsPrimaryKey);
        Assert.False(args.Column.IsIdentity);
    }

    [Fact]
    public void Column_PrimaryKey_HasCorrectMetadata()
    {
        var entity = new TestUser { Id = 1 };
        var entityInfo = EntityInfo.GetEntityInfo<TestUser>();
        var column = entityInfo.Columns.First(c => c.PropertyName == "Id");

        var args = new DataExecutingEventArgs(entity, column, "test_user", DataExecutingType.Insert, 1);

        Assert.True(args.Column.IsPrimaryKey);
        Assert.True(args.Column.IsIdentity);
    }

    #endregion

    #region TableName Property Tests

    [Fact]
    public void TableName_ReturnsCorrectValue()
    {
        var args = new DataExecutingEventArgs();
        args.Reset(new TestUser(), EntityInfo.GetEntityInfo<TestUser>().Columns[0], "custom_table", DataExecutingType.Insert, null);

        Assert.Equal("custom_table", args.TableName);
    }

    [Fact]
    public void TableName_CanBeEmpty()
    {
        var args = new DataExecutingEventArgs();
        args.Reset(new TestUser(), EntityInfo.GetEntityInfo<TestUser>().Columns[0], "", DataExecutingType.Insert, null);

        Assert.Equal("", args.TableName);
    }

    #endregion

    #region Integration with AopProvider

    [Fact]
    public void AopProvider_OnDataExecuting_CanModifyValue()
    {
        var entity = new TestUser { Id = 1, Name = "Original" };
        var entityInfo = EntityInfo.GetEntityInfo<TestUser>();
        var column = entityInfo.Columns.First(c => c.PropertyName == "Name");

        var args = new DataExecutingEventArgs(entity, column, "test_user", DataExecutingType.Insert, "Original");

        var handler = new Action<DataExecutingEventArgs>(a =>
        {
            if (a.Column.PropertyName == "Name")
            {
                a.Value = "Modified";
            }
        });

        handler(args);

        Assert.Equal("Modified", args.Value);
    }

    [Fact]
    public void AopProvider_OnDataExecuting_CanSetNull()
    {
        var entity = new TestUser { Id = 1, Name = "Original" };
        var entityInfo = EntityInfo.GetEntityInfo<TestUser>();
        var column = entityInfo.Columns.First(c => c.PropertyName == "Name");

        var args = new DataExecutingEventArgs(entity, column, "test_user", DataExecutingType.Insert, "Original");

        var handler = new Action<DataExecutingEventArgs>(a =>
        {
            a.Value = null;
        });

        handler(args);

        Assert.Null(args.Value);
    }

    [Fact]
    public void AopProvider_OnDataExecuting_CanCheckDataExecutingType()
    {
        var entity = new TestUser { Id = 1 };
        var entityInfo = EntityInfo.GetEntityInfo<TestUser>();
        var column = entityInfo.Columns.First(c => c.PropertyName == "CreateTime");

        var insertArgs = new DataExecutingEventArgs(entity, column, "test_user", DataExecutingType.Insert, null);
        var updateArgs = new DataExecutingEventArgs(entity, column, "test_user", DataExecutingType.Update, null);

        var handler = new Action<DataExecutingEventArgs>(a =>
        {
            if (a.DataExecutingType == DataExecutingType.Insert)
            {
                a.Value = DateTime.UtcNow;
            }
            else if (a.DataExecutingType == DataExecutingType.Update)
            {
                a.Value = DateTime.UtcNow.AddDays(1);
            }
        });

        handler(insertArgs);
        handler(updateArgs);

        Assert.NotEqual(insertArgs.Value, updateArgs.Value);
    }

    #endregion
}
