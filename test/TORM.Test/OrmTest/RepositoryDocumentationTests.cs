using Xunit;

using System.Text.Json;

namespace ThingsGatewayRuntime.Test.OrmTest;

/// <summary>
/// 验证架构文档具备完整决策、实施和验收结构。
/// </summary>
public sealed class RepositoryDocumentationTests
{
    /// <summary>
    /// 验证Apache IoTDB接入方案包含能力矩阵、分阶段计划和真实数据库门禁。
    /// </summary>
    [Fact]
    public void ApacheIoTDbPlan_ShouldContainRequiredDecisionSections()
    {
        var documentPath = Path.Combine(AppContext.BaseDirectory, "Apache-IoTDB-接入方案.md");

        var content = File.ReadAllText(documentPath);

        Assert.Contains("## 结论", content, StringComparison.Ordinal);
        Assert.Contains("## 能力矩阵", content, StringComparison.Ordinal);
        Assert.Contains("## BulkCopy 实现要点", content, StringComparison.Ordinal);
        Assert.Contains("## 分阶段落地", content, StringComparison.Ordinal);
        Assert.Contains("## 验收清单", content, StringComparison.Ordinal);
        Assert.Contains("## 最终完成门禁：真实数据库实测（必须）", content, StringComparison.Ordinal);
        Assert.DoesNotContain("TODO", content, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// 验证Docker、环境文件和调试配置保存了同一组六库连接端口及凭据。
    /// </summary>
    [Fact]
    public void DockerIntegrationSettings_ShouldRemainReproducibleAndAligned()
    {
        var compose = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "docker-compose.yml"));
        var environment = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "docker-test.env"));
        var instructions = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "README.docker-tests.md"));
        using var launchDocument = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "launchSettings.json")));
        var launchVariables = launchDocument.RootElement.GetProperty("profiles").GetProperty("Tests").GetProperty("environmentVariables");

        Assert.Contains("3307:3306", compose, StringComparison.Ordinal);
        Assert.Contains("5434:5432", compose, StringComparison.Ordinal);
        Assert.Contains("14333:1433", compose, StringComparison.Ordinal);
        Assert.Contains("19000:9000", compose, StringComparison.Ordinal);
        Assert.Contains("16667:6667", compose, StringComparison.Ordinal);
        Assert.Contains("16041:6041", compose, StringComparison.Ordinal);
        Assert.Contains("apache/iotdb:2.0.8-standalone", compose, StringComparison.Ordinal);
        Assert.Contains("--local-infile=1", compose, StringComparison.Ordinal);
        Assert.Contains("AllowLoadLocalInfile=true", environment, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("docker compose -f test/TORM.Test/docker-compose.yml up -d", instructions, StringComparison.Ordinal);
        Assert.Contains("dotnet test test/TORM.Test/TORM.Test.csproj --configuration Release", instructions, StringComparison.Ordinal);
        Assert.Equal(launchVariables.GetProperty("ORM_TEST_MYSQL").GetString(), GetEnvironmentValue(environment, "ORM_TEST_MYSQL"));
        Assert.Equal(launchVariables.GetProperty("ORM_TEST_PGSQL").GetString(), GetEnvironmentValue(environment, "ORM_TEST_PGSQL"));
        Assert.Equal(launchVariables.GetProperty("ORM_TEST_SQLSERVER").GetString(), GetEnvironmentValue(environment, "ORM_TEST_SQLSERVER"));
        Assert.Equal(launchVariables.GetProperty("ORM_TEST_QUESTDB").GetString(), GetEnvironmentValue(environment, "ORM_TEST_QUESTDB"));
        Assert.Equal(launchVariables.GetProperty("ORM_TEST_IOTDB").GetString(), GetEnvironmentValue(environment, "ORM_TEST_IOTDB"));
        Assert.Equal(launchVariables.GetProperty("ORM_TEST_TDENGINE").GetString(), GetEnvironmentValue(environment, "ORM_TEST_TDENGINE"));
    }

    /// <summary>
    /// 验证测试矩阵不存在空覆盖项，并明确区分四库与QuestDB测试入口。
    /// </summary>
    [Fact]
    public void TestCoverageMatrix_ShouldMapEveryBehaviorToNamedTests()
    {
        var matrix = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "TEST_COVERAGE_MATRIX.md"));
        var changedProductionFiles = new[]
        {
            "src/TORM/Ado/DbProvider/IDbProvider.cs",
            "src/TORM/BulkCopy/BulkCopyProvider.cs",
            "src/TORM/CodeFirst/CodeFirstBase.cs",
            "src/TORM/DbMaintenance/DbMaintenanceBase.cs",
            "src/TORM/DbMaintenance/IDbMaintenance.cs",
            "src/TORM/Deletable/DeletableProvider.cs",
            "src/TORM/Insertable/InsertColumnResolver.cs",
            "src/TORM/Insertable/InsertableProvider.cs",
            "src/TORM/Queryable/OrmQueryableProvider.ProjectedQueryable.cs",
            "src/TORM/Queryable/OrmQueryableProvider.cs",
            "src/TORM/Savable/SavableProvider.cs",
            "src/TORM/SplitTable/SplitTableEntityRouter.cs",
            "src/TORM/Sql/ExpressionToSqlVisitor.cs",
            "src/TORM/Sql/ISqlBuilder.cs",
            "src/TORM/Sql/SqlBuilderBase.cs",
            "src/TORM/Updatable/UpdatableProvider.cs",
            "src/TORM.MySql/Ado/DbProvider/MySqlProvider.cs",
            "src/TORM.MySql/BulkCopy/MySqlBulkCopyProvider.cs",
            "src/TORM.MySql/DbMaintenance/MySqlDbMaintenance.cs",
            "src/TORM.MySql/Sql/MySqlSqlBuilder.cs",
            "src/TORM.PostgreSql/Ado/DbProvider/PostgreSqlProvider.cs",
            "src/TORM.PostgreSql/BulkCopy/PostgreSqlBulkCopyProvider.cs",
            "src/TORM.PostgreSql/DbMaintenance/PostgreSqlDbMaintenance.cs",
            "src/TORM.QuestDb/QuestDb/Driver/QuestDbClient.cs",
            "src/TORM.QuestDb/Schema/QuestDbSchema.cs",
            "src/TORM.QuestDb/Schema/QuestDbTableClient.cs",
            "src/TORM.QuestDb/Write/QuestDbCsvBulkWriter.cs",
            "src/TORM.SqlServer/Ado/DbProvider/SqlServerProvider.cs",
            "src/TORM.SqlServer/BulkCopy/SqlServerBulkCopyProvider.cs",
            "src/TORM.SqlServer/DbMaintenance/SqlServerDbMaintenance.cs",
            "src/TORM.Sqlite/DbMaintenance/SqliteDbMaintenance.cs",
            "src/TORM.Sqlite/Updatable/SqliteUpdatableProvider.cs",
            "src/TORM.IoTDB/Attributes/IoTdbColumnAttribute.cs",
            "src/TORM.IoTDB/Attributes/IoTdbDeviceAttribute.cs",
            "src/TORM.IoTDB/Attributes/IoTdbMeasurementAttribute.cs",
            "src/TORM.IoTDB/Attributes/IoTdbTableAttribute.cs",
            "src/TORM.IoTDB/Attributes/IoTdbTimestampAttribute.cs",
            "src/TORM.IoTDB/IoTdbClient.cs",
            "src/TORM.IoTDB/IoTdbColumnCategory.cs",
            "src/TORM.IoTDB/IoTdbConnectionOptions.cs",
            "src/TORM.IoTDB/IoTdbConnectionStringBuilder.cs",
            "src/TORM.IoTDB/IoTdbDataType.cs",
            "src/TORM.IoTDB/IoTdbIdentifier.cs",
            "src/TORM.IoTDB/IoTdbModel.cs",
            "src/TORM.IoTDB/IoTdbOperationException.cs",
            "src/TORM.IoTDB/IoTdbQueryClient.cs",
            "src/TORM.IoTDB/IoTdbQueryResult.cs",
            "src/TORM.IoTDB/IoTdbSqlLiteralEncoder.cs",
            "src/TORM.IoTDB/IoTdbTableClient.cs",
            "src/TORM.IoTDB/IoTdbTableCodeFirst.cs",
            "src/TORM.IoTDB/IoTdbTableSchema.cs",
            "src/TORM.IoTDB/IoTdbTableTabletWriter.cs",
            "src/TORM.IoTDB/IoTdbTreeClient.cs",
            "src/TORM.IoTDB/IoTdbTreeCodeFirst.cs",
            "src/TORM.IoTDB/IoTdbTreeSchema.cs",
            "src/TORM.IoTDB/IoTdbTreeTabletWriter.cs",
            "src/TORM.IoTDB/IoTdbValueConverter.cs",
            "src/TORM.TaosData/TdengineClient.cs",
            "src/TORM.TaosData/TdengineConnectionOptions.cs",
            "src/TORM.TaosData/TdengineProtocol.cs",
            "src/TORM.TaosData/TdengineRowReader.cs",
            "src/TORM.TaosData/TdengineSqlLiteralEncoder.cs",
            "src/TORM.TaosData/TdengineSchemaClient.cs",
            "src/TORM.TaosData/TdengineWriteResult.cs",
        };

        Assert.DoesNotContain("未覆盖", matrix, StringComparison.Ordinal);
        Assert.Contains("AllAvailableDbTypes", matrix, StringComparison.Ordinal);
        Assert.Contains("QuestDB", matrix, StringComparison.Ordinal);
        Assert.Contains("SavableFallback_ConcurrentInserts_KeepSingleUniqueRow", matrix, StringComparison.Ordinal);
        Assert.Contains("IndexPolicy_CodeFirst_RebuildsMismatchedDefinition", matrix, StringComparison.Ordinal);
        Assert.Contains("SplitQuery_AllProviders_UsesGlobalMergeSemantics", matrix, StringComparison.Ordinal);
        Assert.All(changedProductionFiles, file => Assert.Contains(file, matrix, StringComparison.Ordinal));
    }

    /// <summary>
    /// 验证 QuestDB 和 TDengine 包不再包含关系型 Provider、OrmClient 或 ADO reader/parameter 外壳。
    /// </summary>
    [Fact]
    public void NativeTimeSeriesPackages_ShouldNotContainRelationalProviderShells()
    {
        var root = FindRepositoryRoot();
        var removedFiles = new[]
        {
            "src/TORM.QuestDb/Ado/DbProvider/QuestDbProvider.cs",
            "src/TORM.QuestDb/DbBind/QuestDbDbBind.cs",
            "src/TORM.QuestDb/CodeFirst/QuestDbCodeFirst.cs",
            "src/TORM.QuestDb/BulkCopy/QuestDbBulkCopyProvider.cs",
            "src/TORM.TaosData/TaosData/TaosDataOrmClient.cs",
            "src/TORM.TaosData/TaosData/TaosDataAdo.cs",
            "src/TORM.TaosData/TaosData/Core/TDengineConnection.cs",
            "src/TORM.TaosData/TaosData/Core/TDengineCommand.cs",
            "src/TORM.TaosData/TaosData/Core/TDengineDataReader.cs",
            "src/TORM.TaosData/TaosData/Core/TdengineParameter.cs"
        };

        Assert.All(removedFiles, file => Assert.False(File.Exists(Path.Combine(root, file)), file));
        var coreDatabaseTypes = File.ReadAllText(Path.Combine(root, "src/TORM/Enums/DatabaseType.cs"));
        Assert.DoesNotContain("QuestDb", coreDatabaseTypes, StringComparison.Ordinal);
        var gatewayIndependentSources = Directory.EnumerateFiles(Path.Combine(root, "src/TORM.QuestDb"), "*.cs", SearchOption.AllDirectories)
            .Where(file => !file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase))
            .Select(File.ReadAllText)
            .ToArray();
        Assert.All(gatewayIndependentSources, source =>
        {
            Assert.DoesNotContain("OrmClient", source, StringComparison.Ordinal);
            Assert.DoesNotContain("IAdo", source, StringComparison.Ordinal);
            Assert.DoesNotContain("DbDataReader", source, StringComparison.Ordinal);
            Assert.DoesNotContain("DbParameter", source, StringComparison.Ordinal);
        });
    }

    /// <summary>
    /// 从测试输出目录向上定位包含 TORM.slnx 的仓库根目录。
    /// </summary>
    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "TORM.slnx"))) return directory.FullName;
            directory = directory.Parent;
        }
        throw new DirectoryNotFoundException("Unable to locate the TORM repository root.");
    }

    /// <summary>
    /// 从测试环境文件读取指定连接变量的完整值。
    /// </summary>
    private static string GetEnvironmentValue(string content, string name)
    {
        var prefix = name + "=";
        var line = content.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
            .Single(item => item.StartsWith(prefix, StringComparison.Ordinal));
        return line[prefix.Length..];
    }
}
