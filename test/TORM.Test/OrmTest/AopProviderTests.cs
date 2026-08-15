using Xunit;

using DatabaseType = TORM.DatabaseType;

namespace ThingsGatewayRuntime.Test.OrmTest;

public class AopProviderTests
{
    #region Property Default Values Tests

    [Fact]
    public void AopProvider_DefaultValues_AllNull()
    {
        var aop = new AopProvider();

        Assert.Null(aop.OnLogExecuting);
        Assert.Null(aop.OnDataExecuting);
        Assert.Null(aop.OnLogExecuted);
        Assert.Null(aop.OnError);
    }

    #endregion

    #region OnLogExecuting Tests

    [Fact]
    public void AopProvider_OnLogExecuting_CanBeSet()
    {
        var aop = new AopProvider();
        Action<string, System.Data.Common.DbParameter[]?> handler = (sql, parameters) => { };

        aop.OnLogExecuting = handler;

        Assert.Same(handler, aop.OnLogExecuting);
    }

    [Fact]
    public void AopProvider_OnLogExecuting_CanBeSetToNull()
    {
        var aop = new AopProvider();
        aop.OnLogExecuting = (sql, parameters) => { };

        aop.OnLogExecuting = null;

        Assert.Null(aop.OnLogExecuting);
    }

    #endregion

    #region OnDataExecuting Tests

    [Fact]
    public void AopProvider_OnDataExecuting_CanBeSet()
    {
        var aop = new AopProvider();
        Action<DataExecutingEventArgs> handler = args => { };

        aop.OnDataExecuting = handler;

        Assert.Same(handler, aop.OnDataExecuting);
    }

    [Fact]
    public void AopProvider_OnDataExecuting_CanBeSetToNull()
    {
        var aop = new AopProvider();
        aop.OnDataExecuting = args => { };

        aop.OnDataExecuting = null;

        Assert.Null(aop.OnDataExecuting);
    }

    #endregion

    #region OnLogExecuted Tests

    [Fact]
    public void AopProvider_OnLogExecuted_CanBeSet()
    {
        var aop = new AopProvider();
        Action<string, System.Data.Common.DbParameter[]?, TimeSpan> handler = (sql, parameters, elapsed) => { };

        aop.OnLogExecuted = handler;

        Assert.Same(handler, aop.OnLogExecuted);
    }

    [Fact]
    public void AopProvider_OnLogExecuted_CanBeSetToNull()
    {
        var aop = new AopProvider();
        aop.OnLogExecuted = (sql, parameters, elapsed) => { };

        aop.OnLogExecuted = null;

        Assert.Null(aop.OnLogExecuted);
    }

    #endregion

    #region OnError Tests

    [Fact]
    public void AopProvider_OnError_CanBeSet()
    {
        var aop = new AopProvider();
        Action<string, System.Data.Common.DbParameter[]?, Exception> handler = (sql, parameters, ex) => { };

        aop.OnError = handler;

        Assert.Same(handler, aop.OnError);
    }

    [Fact]
    public void AopProvider_OnError_CanBeSetToNull()
    {
        var aop = new AopProvider();
        aop.OnError = (sql, parameters, ex) => { };

        aop.OnError = null;

        Assert.Null(aop.OnError);
    }

    #endregion

    #region Integration with OrmClient Tests

    [Fact]
    public void OrmClient_Aop_IsNotNull()
    {
        using var db = new OrmClient(new ConnectionConfig { DatabaseType = DatabaseType.Sqlite });

        Assert.NotNull(db.Aop);
    }

    [Fact]
    public void OrmClient_Ado_Aop_IsSameAsClientAop()
    {
        using var db = new OrmClient(new ConnectionConfig { DatabaseType = DatabaseType.Sqlite });

        Assert.Same(db.Aop, db.Ado.Aop);
    }

    [Fact]
    public void OrmClient_CopyNew_PreservesAopHandlers()
    {
        using var db = new OrmClient(new ConnectionConfig { DatabaseType = DatabaseType.Sqlite });

        Action<string, System.Data.Common.DbParameter[]?> logExecutingHandler = (sql, parameters) => { };
        Action<DataExecutingEventArgs> dataExecutingHandler = args => { };

        db.Aop.OnLogExecuting = logExecutingHandler;
        db.Aop.OnDataExecuting = dataExecutingHandler;

        using var copy = db.CopyNew();

        Assert.Same(logExecutingHandler, copy.Aop.OnLogExecuting);
        Assert.Same(dataExecutingHandler, copy.Aop.OnDataExecuting);
    }

    [Fact]
    public void OrmClient_MultiConfig_ChildClientHasOwnAop()
    {
        var configs = new List<ConnectionConfig>
        {
            new() { DatabaseType = DatabaseType.Sqlite, ConfigId = "primary" },
            new() { DatabaseType = DatabaseType.MySql, ConfigId = "secondary" }
        };

        using var db = new OrmClient(configs);

        db.Aop.OnLogExecuting = (sql, parameters) => { };

        var child = db.GetConnection("secondary");

        Assert.NotNull(child.Aop);
        Assert.NotSame(db.Aop, child.Aop);
    }

    #endregion

    #region Handler Invocation Tests

    [Fact]
    public void AopProvider_OnLogExecuting_CanBeInvoked()
    {
        var aop = new AopProvider();
        string? capturedSql = null;

        aop.OnLogExecuting = (sql, parameters) => capturedSql = sql;

        aop.OnLogExecuting?.Invoke("SELECT * FROM test", null);

        Assert.Equal("SELECT * FROM test", capturedSql);
    }

    [Fact]
    public void AopProvider_OnDataExecuting_CanBeInvoked()
    {
        var aop = new AopProvider();
        object? capturedValue = null;

        aop.OnDataExecuting = args => capturedValue = args.Value;

        var entity = new TestUser { Id = 1 };
        var entityInfo = EntityInfo.GetEntityInfo<TestUser>();
        var column = entityInfo.Columns.First(c => c.PropertyName == "Name");
        var eventArgs = new DataExecutingEventArgs(entity, column, "test_user", DataExecutingType.Insert, "TestName");

        aop.OnDataExecuting?.Invoke(eventArgs);

        Assert.Equal("TestName", capturedValue);
    }

    [Fact]
    public void AopProvider_OnLogExecuted_CanBeInvoked()
    {
        var aop = new AopProvider();
        TimeSpan capturedElapsed = TimeSpan.Zero;

        aop.OnLogExecuted = (sql, parameters, elapsed) => capturedElapsed = elapsed;

        var testElapsed = TimeSpan.FromMilliseconds(100);
        aop.OnLogExecuted?.Invoke("SELECT * FROM test", null, testElapsed);

        Assert.Equal(testElapsed, capturedElapsed);
    }

    [Fact]
    public void AopProvider_OnError_CanBeInvoked()
    {
        var aop = new AopProvider();
        Exception? capturedException = null;

        aop.OnError = (sql, parameters, ex) => capturedException = ex;

        var testException = new InvalidOperationException("Test error");
        aop.OnError?.Invoke("SELECT * FROM test", null, testException);

        Assert.Same(testException, capturedException);
    }

    #endregion
}
