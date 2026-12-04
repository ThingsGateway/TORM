using System.Data.Common;

using QuestDbDriver;

using TORM.IoTDB;
using TORM.TaosData;

using Xunit;

namespace TGateway.Test.OrmTest;

/// <summary>校验原有驱动配置入口迁移后的地址边界和选项保留行为。</summary>
public sealed class ConnectionValidationTests
{
    /// <summary>七类驱动均在无网络校验时拒绝无效地址、未知键和不合法标量。</summary>
    [Theory]
    [InlineData("Sqlite", "Data Source=:memory:;Journal Mode=WAL;Synchronous=NORMAL", true)]
    [InlineData("Sqlite", "Data Source=file://remote/db", false)]
    [InlineData("Sqlite", "Data Source=", false)]
    [InlineData("MySql", "Server=localhost,127.0.0.1;Port=3306;Database=test", true)]
    [InlineData("MySql", "Server=https://host;Port=3306", false)]
    [InlineData("PostgreSql", "Host=localhost,127.0.0.1;Port=5432;Database=test", true)]
    [InlineData("PostgreSql", "Host=host/path;Port=5432", false)]
    [InlineData("SqlServer", "Server=tcp:[::1],1433;Database=test;TrustServerCertificate=True", true)]
    [InlineData("SqlServer", "Server=localhost\\instance;Database=test", true)]
    [InlineData("SqlServer", "Server=np:remote;Database=test", false)]
    [InlineData("SqlServer", "Server=localhost,70000;Database=test", false)]
    [InlineData("QuestDb", "Server=[::1];Port=9000;Ssl=false;Timeout=3", true)]
    [InlineData("QuestDb", "Host=localhost;Server=another", false)]
    [InlineData("QuestDb", "Host=localhost;ReadTimeout=no", false)]
    [InlineData("QuestDb", "Host=localhost;Unsupported=1", false)]
    [InlineData("Tdengine", "Host=localhost;Protocol=WebSocket;Port=6041;Username=root;Password=test", true)]
    [InlineData("Tdengine", "Host=host/path;Protocol=WebSocket", false)]
    [InlineData("Tdengine", "Host=localhost;Protocol=WebSocket;Unsupported=1", false)]
    [InlineData("IoTdb", "DataSource=localhost;Model=Tree;RootPath=root.demo", true)]
    [InlineData("IoTdb", "DataSource=host/path;Model=Tree;RootPath=root.demo", false)]
    [InlineData("IoTdb", "DataSource=localhost;Model=Table", false)]
    public void DriversValidateWithoutOpeningConnection(string driver, string connection, bool valid)
    {
        var error = Record.Exception(() => Validate(driver, connection));
        if (valid) Assert.Null(error);
        else Assert.NotNull(error);
    }

    /// <summary>替换库名通过各自现有驱动 builder，转义密码和连接超时不能丢失。</summary>
    [Theory]
    [InlineData(DatabaseType.MySql, "Server=localhost;Database=old;Password=\"p;a\";Connection Timeout=7")]
    [InlineData(DatabaseType.PostgreSql, "Host=localhost;Database=old;Password=\"p;a\";Timeout=7")]
    [InlineData(DatabaseType.SqlServer, "Server=localhost;Initial Catalog=old;Password=\"p;a\";Connect Timeout=7")]
    public void DatabaseRewritePreservesDriverOptions(DatabaseType type, string connection)
    {
        using var provider = TORM.DbProviderFactory.Create(type);
        var rewritten = provider.WithDatabase(connection, "new_db");
        using var parsed = provider.CreateConnection(rewritten);
        Assert.Equal("new_db", parsed.Database);
        var options = new DbConnectionStringBuilder { ConnectionString = rewritten };
        Assert.Equal("p;a", options["Password"]);
        Assert.Equal(7, parsed.ConnectionTimeout);
    }

    /// <summary>统一调用现有驱动配置类，测试中不制造额外适配层或网络连接。</summary>
    private static void Validate(string driver, string connection)
    {
        if (driver == "QuestDb") ConnectionStringBuilder.ValidateConnectionString(connection);
        else if (driver == "Tdengine") TdengineConnectionOptions.ValidateConnectionString(connection);
        else if (driver == "IoTdb") IoTdbConnectionOptions.ValidateConnectionString(connection);
        else
        {
            using var provider = TORM.DbProviderFactory.Create(Enum.Parse<DatabaseType>(driver));
            provider.ValidateConnectionString(connection);
        }
    }
}
