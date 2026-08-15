using Xunit;

using DatabaseType = TORM.DatabaseType;

namespace ThingsGatewayRuntime.Test.OrmTest;

public class MultiDatabaseTests : OrmTestBase
{
    #region Multi-Config Constructor Tests

    [Fact]
    public void OrmClient_MultiConfig_CreatesSuccessfully()
    {
        var configs = new List<ConnectionConfig>
        {
            new() { DatabaseType = DatabaseType.Sqlite, ConfigId = "primary", ConnectionString = "Data Source=:memory:" },
            new() { DatabaseType = DatabaseType.Sqlite, ConfigId = "secondary", ConnectionString = "Data Source=:memory:" }
        };

        using var db = new OrmClient(configs);

        Assert.Equal("primary", db.ConnectionConfig.ConfigId);
    }

    [Fact]
    public void OrmClient_MultiConfig_GetConnection_ReturnsCorrectClient()
    {
        var configs = new List<ConnectionConfig>
        {
            new() { DatabaseType = DatabaseType.Sqlite, ConfigId = "primary", ConnectionString = "Data Source=:memory:" },
            new() { DatabaseType = DatabaseType.Sqlite, ConfigId = "secondary", ConnectionString = "Data Source=:memory:" }
        };

        using var db = new OrmClient(configs);

        var primary = db.GetConnection("primary");
        var secondary = db.GetConnection("secondary");

        Assert.Same(db, primary);
        Assert.Equal("secondary", secondary.ConnectionConfig.ConfigId);
    }

    [Fact]
    public void OrmClient_MultiConfig_GetConnection_InvalidId_ReturnsSelf()
    {
        var configs = new List<ConnectionConfig>
        {
            new() { DatabaseType = DatabaseType.Sqlite, ConfigId = "primary", ConnectionString = "Data Source=:memory:" }
        };

        using var db = new OrmClient(configs);

        var result = db.GetConnection("invalid");
        Assert.Same(db, result);
    }

    [Fact]
    public void OrmClient_MultiConfig_MissingConfigId_Throws()
    {
        var configs = new List<ConnectionConfig>
        {
            new() { DatabaseType = DatabaseType.Sqlite, ConfigId = "primary", ConnectionString = "Data Source=:memory:" },
            new() { DatabaseType = DatabaseType.Sqlite, ConfigId = null, ConnectionString = "Data Source=:memory:" }
        };

        Assert.Throws<ArgumentException>(() => new OrmClient(configs));
    }

    [Fact]
    public void OrmClient_MultiConfig_EmptyConfigs_Throws()
    {
        Assert.Throws<ArgumentException>(() => new OrmClient([]));
        Assert.Throws<ArgumentException>(() => new OrmClient((List<ConnectionConfig>)null!));
    }

    #endregion

    #region GetClientForEntity Tests

    [Fact]
    public void OrmClient_GetClientForEntity_DefaultConfig_ReturnsSelf()
    {
        using var db = CreateNoConnectionStringClient(DatabaseType.Sqlite);
        var result = db.GetClientForEntity<TestUser>();

        Assert.Same(db, result);
    }

    [Fact]
    public void OrmClient_GetClientForEntity_WithConfigId_ReturnsCorrectClient()
    {
        var configs = new List<ConnectionConfig>
        {
            new() { DatabaseType = DatabaseType.Sqlite, ConfigId = "default", ConnectionString = "Data Source=:memory:" },
            new() { DatabaseType = DatabaseType.Sqlite, ConfigId = "db_a", ConnectionString = "Data Source=:memory:" }
        };

        using var db = new OrmClient(configs);

        var result = db.GetClientForEntity<ConfigEntityA>();

        Assert.Equal("db_a", result.ConnectionConfig.ConfigId);
    }

    #endregion

    #region CopyNew Multi-Config Tests

    [Fact]
    public void OrmClient_CopyNew_MultiConfig_PreservesAllConfigs()
    {
        var configs = new List<ConnectionConfig>
        {
            new() { DatabaseType = DatabaseType.Sqlite, ConfigId = "primary", ConnectionString = "Data Source=:memory:" },
            new() { DatabaseType = DatabaseType.Sqlite, ConfigId = "secondary", ConnectionString = "Data Source=:memory:" }
        };

        using var db = new OrmClient(configs);
        using var copy = db.CopyNew();

        Assert.NotSame(db, copy);
        Assert.Equal("primary", copy.ConnectionConfig.ConfigId);

        var secondary = copy.GetConnection("secondary");
        Assert.NotNull(secondary);
        Assert.Equal("secondary", secondary.ConnectionConfig.ConfigId);
    }

    [Fact]
    public void OrmClient_CopyNew_MultiConfig_PreservesAop()
    {
        var configs = new List<ConnectionConfig>
        {
            new() { DatabaseType = DatabaseType.Sqlite, ConfigId = "primary", ConnectionString = "Data Source=:memory:" },
            new() { DatabaseType = DatabaseType.Sqlite, ConfigId = "secondary", ConnectionString = "Data Source=:memory:" }
        };

        using var db = new OrmClient(configs);
        db.Aop.OnLogExecuting = (_, _) => { };

        using var copy = db.CopyNew();

        Assert.NotNull(copy.Aop.OnLogExecuting);
    }

    #endregion

    #region Dispose Tests

    [Fact]
    public void OrmClient_MultiConfig_Dispose_DisposesAllClients()
    {
        var configs = new List<ConnectionConfig>
        {
            new() { DatabaseType = DatabaseType.Sqlite, ConfigId = "primary", ConnectionString = "Data Source=:memory:" },
            new() { DatabaseType = DatabaseType.Sqlite, ConfigId = "secondary", ConnectionString = "Data Source=:memory:" }
        };

        var db = new OrmClient(configs);
        db.Dispose();

        // Should not throw
    }

    [Fact]
    public async Task OrmClient_MultiConfig_DisposeAsync_DisposesAllClients()
    {
        var configs = new List<ConnectionConfig>
        {
            new() { DatabaseType = DatabaseType.Sqlite, ConfigId = "primary", ConnectionString = "Data Source=:memory:" },
            new() { DatabaseType = DatabaseType.Sqlite, ConfigId = "secondary", ConnectionString = "Data Source=:memory:" }
        };

        var db = new OrmClient(configs);
        await db.DisposeAsync();

        // Should not throw
    }

    #endregion

    #region Test Models

    [OrmTable(TableName = "config_entity_a", ConfigId = "db_a")]
    public class ConfigEntityA
    {
        [OrmColumn(IsPrimaryKey = true)]
        public int Id { get; set; }
        public string? Name { get; set; }
    }

    #endregion
}
