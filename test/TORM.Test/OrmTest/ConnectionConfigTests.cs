using Xunit;

using DatabaseType = TORM.DatabaseType;

namespace ThingsGatewayRuntime.Test.OrmTest;

public class ConnectionConfigTests
{
    #region Default Values Tests

    [Fact]
    public void ConnectionConfig_DefaultValues()
    {
        var config = new ConnectionConfig();

        Assert.Null(config.ConfigId);
        Assert.Equal(DatabaseType.None, config.DatabaseType);
        Assert.Equal(string.Empty, config.ConnectionString);
        Assert.False(config.EnumAsString);
        Assert.Equal(30, config.CommandTimeout);
        Assert.Null(config.SplitTableService);
        Assert.Null(config.RowCountSplitTableService);
    }

    #endregion

    #region ConfigId Tests

    [Fact]
    public void ConnectionConfig_ConfigId_CanBeSet()
    {
        var config = new ConnectionConfig { ConfigId = "my_config" };

        Assert.Equal("my_config", config.ConfigId);
    }

    [Fact]
    public void ConnectionConfig_ConfigId_CanBeNull()
    {
        var config = new ConnectionConfig { ConfigId = null };

        Assert.Null(config.ConfigId);
    }

    #endregion

    #region DatabaseType Tests

    [Theory]
    [InlineData(DatabaseType.MySql)]
    [InlineData(DatabaseType.SqlServer)]
    [InlineData(DatabaseType.Sqlite)]
    [InlineData(DatabaseType.PostgreSql)]
    public void ConnectionConfig_DatabaseType_CanBeSet(DatabaseType dbType)
    {
        var config = new ConnectionConfig { DatabaseType = dbType };

        Assert.Equal(dbType, config.DatabaseType);
    }

    #endregion

    #region ConnectionString Tests

    [Fact]
    public void ConnectionConfig_ConnectionString_CanBeSet()
    {
        var config = new ConnectionConfig { ConnectionString = "Server=localhost;Database=test;" };

        Assert.Equal("Server=localhost;Database=test;", config.ConnectionString);
    }

    [Fact]
    public void ConnectionConfig_ConnectionString_CanBeEmpty()
    {
        var config = new ConnectionConfig { ConnectionString = "" };

        Assert.Equal("", config.ConnectionString);
    }

    #endregion

    #region EnumAsString Tests

    [Fact]
    public void ConnectionConfig_EnumAsString_DefaultFalse()
    {
        var config = new ConnectionConfig();

        Assert.False(config.EnumAsString);
    }

    [Fact]
    public void ConnectionConfig_EnumAsString_CanBeSetTrue()
    {
        var config = new ConnectionConfig { EnumAsString = true };

        Assert.True(config.EnumAsString);
    }

    #endregion

    #region CommandTimeout Tests

    [Fact]
    public void ConnectionConfig_CommandTimeout_Default30()
    {
        var config = new ConnectionConfig();

        Assert.Equal(30, config.CommandTimeout);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(60)]
    [InlineData(300)]
    public void ConnectionConfig_CommandTimeout_CanBeSet(int timeout)
    {
        var config = new ConnectionConfig { CommandTimeout = timeout };

        Assert.Equal(timeout, config.CommandTimeout);
    }

    #endregion

    #region SplitTableService Tests

    [Fact]
    public void ConnectionConfig_SplitTableService_DefaultNull()
    {
        var config = new ConnectionConfig();

        Assert.Null(config.SplitTableService);
    }

    [Fact]
    public void ConnectionConfig_SplitTableService_CanBeSet()
    {
        var service = new DefaultSplitTableService(SplitTableType.Month);
        var config = new ConnectionConfig { SplitTableService = service };

        Assert.Same(service, config.SplitTableService);
    }

    #endregion

    #region RowCountSplitTableService Tests

    [Fact]
    public void ConnectionConfig_RowCountSplitTableService_DefaultNull()
    {
        var config = new ConnectionConfig();

        Assert.Null(config.RowCountSplitTableService);
    }

    [Fact]
    public void ConnectionConfig_RowCountSplitTableService_CanBeSet()
    {
        var service = new RowCountSplitTableService(1000);
        var config = new ConnectionConfig { RowCountSplitTableService = service };

        Assert.Same(service, config.RowCountSplitTableService);
    }

    #endregion

    #region Integration with OrmClient Tests

    [Fact]
    public void OrmClient_WithConnectionConfig_UsesProvidedSettings()
    {
        var config = new ConnectionConfig
        {
            DatabaseType = DatabaseType.Sqlite,
            ConnectionString = "Data Source=:memory:",
            ConfigId = "test_config",
            EnumAsString = true,
            CommandTimeout = 60
        };

        using var db = new OrmClient(config);

        Assert.Equal("test_config", db.ConnectionConfig.ConfigId);
        Assert.Equal(DatabaseType.Sqlite, db.ConnectionConfig.DatabaseType);
        Assert.True(db.ConnectionConfig.EnumAsString);
        Assert.Equal(60, db.ConnectionConfig.CommandTimeout);
    }

    [Fact]
    public void OrmClient_MultipleConfigs_EachHasOwnSettings()
    {
        var configs = new List<ConnectionConfig>
        {
            new() { DatabaseType = DatabaseType.Sqlite, ConfigId = "primary", CommandTimeout = 30 },
            new() { DatabaseType = DatabaseType.MySql, ConfigId = "secondary", CommandTimeout = 60 }
        };

        using var db = new OrmClient(configs);

        Assert.Equal("primary", db.ConnectionConfig.ConfigId);
        Assert.Equal(30, db.ConnectionConfig.CommandTimeout);

        var secondary = db.GetConnection("secondary");
        Assert.Equal("secondary", secondary.ConnectionConfig.ConfigId);
        Assert.Equal(60, secondary.ConnectionConfig.CommandTimeout);
    }

    [Fact]
    public void OrmClient_WithSplitTableService_UsesProvidedService()
    {
        var service = new DefaultSplitTableService(SplitTableType.Week);
        var config = new ConnectionConfig
        {
            DatabaseType = DatabaseType.Sqlite,
            SplitTableService = service
        };

        using var db = new OrmClient(config);

        Assert.Same(service, db.ConnectionConfig.SplitTableService);
    }

    #endregion
}
