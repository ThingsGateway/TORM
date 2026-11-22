using TUtility;

using Xunit;

namespace TGateway.Test.OrmTest;

/// <summary>保证写入性能分支保留动态回调、类型转换与删除取值合同。</summary>
public sealed class WriteValueContractTests : OrmTestBase
{
    /// <summary>未订阅数据回调时，插入和更新只读取属性，不再次调用实体 setter。</summary>
    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void UnsubscribedWritesOnlyReadEntityValues(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var entity = new WriteValueProbe { Id = 1, Name = "original", Age = null };
        var initialCalls = entity.SetterCalls;
        var insert = db.Insertable(entity).ToSql();
        var update = db.Updatable(entity).ToSql();
        Assert.Equal(initialCalls, entity.SetterCalls);
        Assert.Contains("original", insert.Parameters.Values);
        Assert.Contains("original", update.Parameters.Values);
    }

    /// <summary>回调可逐次订阅与取消，名称、非同型数值和空值仍写回源对象并用于参数。</summary>
    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void DataCallbacksRetainWriteBackAndCanBeChanged(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var entity = new WriteValueProbe { Id = 1, Name = "original", Age = 1 };
        db.Aop.OnDataExecuting = args =>
        {
            if (args.Column.PropertyName == nameof(WriteValueProbe.Name)) args.Value = "inserted";
            if (args.Column.PropertyName == nameof(WriteValueProbe.Age)) args.Value = 17L;
        };
        var insert = db.Insertable(entity).ToSql();
        Assert.Equal("inserted", entity.Name);
        Assert.Equal(17, entity.Age);
        Assert.Contains("inserted", insert.Parameters.Values);
        var setterCalls = entity.SetterCalls;
        db.Aop.OnDataExecuting = null;
        _ = db.Updatable(entity).ToSql();
        Assert.Equal(setterCalls, entity.SetterCalls);
        db.Aop.OnDataExecuting = args =>
        {
            if (args.Column.PropertyName == nameof(WriteValueProbe.Name) || args.Column.PropertyName == nameof(WriteValueProbe.Age)) args.Value = null;
        };
        var update = db.Updatable(entity).ToSql();
        Assert.Null(entity.Name);
        Assert.Null(entity.Age);
        Assert.Contains(DBNull.Value, update.Parameters.Values);
    }

    /// <summary>删除回调可替换条件值，但不能把条件覆盖写回实体主键。</summary>
    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void DeleteCallbacksOnlyChangeConditionValues(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var entity = new WriteValueProbe { Id = 1, Name = "original" };
        db.Aop.OnDataExecuting = args => args.Value = 42;
        var command = db.Deletable(entity).ToSql();
        Assert.Equal(1, entity.Id);
        Assert.Equal(42, Assert.Single(command.Parameters).Value);
    }

    /// <summary>显式覆盖值在没有回调时仍写回实体；只读调用方可以明确禁止写回。</summary>
    [Fact]
    public void ExplicitCurrentValueRetainsWriteBackContract()
    {
        var entity = new WriteValueProbe { Id = 1, Name = "original" };
        var column = EntityInfo.GetEntityInfo<WriteValueProbe>().Columns.Single(item => item.PropertyName == nameof(WriteValueProbe.Name));
        var aop = new AopProvider();
        var pool = new ObjectPool<DataExecutingEventArgs>();
        Assert.Equal("override", AopHelper.GetAopValue(entity, column, "write_value_probe", DataExecutingType.Update, "override", aop, pool));
        Assert.Equal("override", entity.Name);
        var setterCalls = entity.SetterCalls;
        Assert.Equal("condition", AopHelper.GetAopValue(entity, column, "write_value_probe", DataExecutingType.Delete, "condition", aop, pool, writeBackToEntity: false));
        Assert.Equal("override", entity.Name);
        Assert.Equal(setterCalls, entity.SetterCalls);
    }
}
