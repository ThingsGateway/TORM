using Xunit;

using DatabaseType = TORM.DatabaseType;

namespace TGateway.Test.OrmTest;

public class OrmClientTests : OrmTestBase
{
    #region OrmClient - GetConnection

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void OrmClient_GetConnection_SameConfigId_ReturnsSelf(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var result = db.GetConnection("default");
        Assert.Same(db, result);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void OrmClient_GetConnection_MultiConfig_ReturnsCorrectClient(DatabaseType dbType)
    {
        var configs = new List<ConnectionConfig>
        {
            new() { DatabaseType = dbType, ConfigId = "default" },
            new() { DatabaseType = dbType, ConfigId = "second" }
        };

        using var db = new OrmClient(configs);
        var result = db.GetConnection("second");

        Assert.NotNull(result);
        Assert.Equal("second", result.ConnectionConfig.ConfigId);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void OrmClient_GetConnection_InvalidConfigId_ReturnsSelf(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);

        var result = db.GetConnection("invalid_config");
        Assert.Same(db, result);
    }

    #endregion

    #region OrmClient - GetClientForEntity

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void OrmClient_GetClientForEntity_DefaultConfig_ReturnsSelf(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var result = db.GetClientForEntity<TestUser>();

        Assert.Same(db, result);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void OrmClient_GetClientForEntity_MultiConfig_WithConfigId_ReturnsCorrectClient(DatabaseType dbType)
    {
        var configs = new List<ConnectionConfig>
        {
            new() { DatabaseType = dbType, ConfigId = "default" },
            new() { DatabaseType = dbType, ConfigId = "test_entity" }
        };

        using var db = new OrmClient(configs);

        // 使用默认配置
        var result = db.GetClientForEntity<TestUser>();

        Assert.NotNull(result);
        Assert.Equal("default", result.ConnectionConfig.ConfigId);
    }

    #endregion

    #region OrmClient - CopyNew

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void OrmClient_CopyNew_SingleConfig_CreatesNewInstance(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var copy = db.CopyNew();

        Assert.NotNull(copy);
        Assert.NotSame(db, copy);
        Assert.Equal(db.ConnectionConfig.ConfigId, copy.ConnectionConfig.ConfigId);
        Assert.Equal(db.ConnectionConfig.DatabaseType, copy.ConnectionConfig.DatabaseType);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void OrmClient_CopyNew_MultiConfig_CreatesNewInstanceWithAllConfigs(DatabaseType dbType)
    {
        var configs = new List<ConnectionConfig>
        {
            new() { DatabaseType = dbType, ConfigId = "default" },
            new() { DatabaseType = dbType, ConfigId = "second" }
        };

        using var db = new OrmClient(configs);
        var copy = db.CopyNew();

        Assert.NotNull(copy);
        Assert.NotSame(db, copy);
        Assert.Equal("default", copy.ConnectionConfig.ConfigId);

        // 验证复制的客户端也能获取到第二个配置
        var secondClient = copy.GetConnection("second");
        Assert.NotNull(secondClient);
        Assert.Equal("second", secondClient.ConnectionConfig.ConfigId);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void OrmClient_CopyNew_CopiesSplitTableService(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var splitTableService = new DefaultSplitTableService(SplitTableType.Month);
        db.SplitTableService = splitTableService;

        var copy = db.CopyNew();

        Assert.Same(splitTableService, copy.SplitTableService);
    }

    #endregion

    #region OrmClient - Properties

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void OrmClient_Properties_NotNull(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);

        Assert.NotNull(db.ConnectionConfig);
        Assert.NotNull(db.DbProvider);
        Assert.NotNull(db.Ado);
        Assert.NotNull(db.Aop);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void OrmClient_CodeFirst_NotNullForSupportedDatabases(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);

        // 所有数据库都应该支持CodeFirst
        Assert.NotNull(db.CodeFirst);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void OrmClient_DbMaintenance_NotNullForSupportedDatabases(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);

        // 所有数据库都应该支持DbMaintenance
        Assert.NotNull(db.DbMaintenance);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void OrmClient_DbBind_NotNull(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);

        Assert.NotNull(db.DbBind);
    }

    #endregion

    #region OrmClient - Dispose

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void OrmClient_Dispose_DoesNotThrow(DatabaseType dbType)
    {
        var db = CreateNoConnectionStringClient(dbType);
        db.Dispose();
        // 如果没有抛出异常，测试通过
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public async Task OrmClient_DisposeAsync_DoesNotThrow(DatabaseType dbType)
    {
        var db = CreateNoConnectionStringClient(dbType);
        await db.DisposeAsync();
        // 如果没有抛出异常，测试通过
    }

    /// <summary>
    /// 释放同库的另一个 SQLite 客户端时，不得让仍在使用的连接句柄失效。
    /// </summary>
    [Fact]
    public async Task OrmClient_DisposeSqlitePeer_DoesNotInvalidateOpenConnection()
    {
        var filePath = Path.Combine(Path.GetTempPath(), $"torm_sqlite_concurrency_{Guid.NewGuid():N}.db");
        var connectionString = $"Data Source={filePath}";
        try
        {
            await using (var activeClient = new OrmClient(new ConnectionConfig
            {
                DatabaseType = DatabaseType.Sqlite,
                ConnectionString = connectionString
            }))
            {
                await activeClient.CodeFirst!.InitTableAsync<TestUser>();
                await activeClient.Insertable(CreateTestUser()).ExecuteAsync();
                await activeClient.Ado.GetOpenedConnectionAsync();
                await Task.WhenAll(
                    QuerySqliteRepeatedlyAsync(activeClient, 200),
                    DisposeSqlitePeersRepeatedlyAsync(connectionString, 200));
            }

            File.Delete(filePath);
            Assert.False(File.Exists(filePath));
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    /// <summary>捕获的退出任务覆盖未打开的借用客户端；同连接串新建连接池不能延长已经完成的旧任务。</summary>
    [Fact]
    public async Task SqliteProvider_WaitForPoolRelease_TracksLazyPeersAndPoolGeneration()
    {
        var filePath = Path.Combine(Path.GetTempPath(), $"torm_sqlite_generation_{Guid.NewGuid():N}.db");
        var connectionString = $"Data Source={filePath};journal mode=WAL";
        var config = new ConnectionConfig { DatabaseType = DatabaseType.Sqlite, ConnectionString = connectionString };
        using var budget = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        OrmClient? owner = null;
        OrmClient? borrower = null;
        OrmClient? replacement = null;
        try
        {
            owner = new OrmClient(config);
            await owner.CodeFirst!.InitDatabaseAsync(budget.Token);
            borrower = owner.CopyCurrentConnection();
            var released = SqliteProvider.WaitForPoolReleaseAsync(connectionString);
            Assert.False(released.IsCompleted);

            await owner.DisposeAsync();
            owner = null;
            Assert.False(released.IsCompleted);
            Assert.Equal(1L, await borrower.Ado.ExecuteScalarAsync("SELECT 1;", cancellationToken: budget.Token));
            await borrower.DisposeAsync();
            borrower = null;
            await released.WaitAsync(budget.Token);

            replacement = new OrmClient(config);
            var replacementReleased = SqliteProvider.WaitForPoolReleaseAsync(connectionString);
            Assert.False(replacementReleased.IsCompleted);
            Assert.True(released.IsCompletedSuccessfully);
            Assert.Equal(1L, await replacement.Ado.ExecuteScalarAsync("SELECT 1;", cancellationToken: budget.Token));
            await replacement.DisposeAsync();
            replacement = null;
            await replacementReleased.WaitAsync(budget.Token);
            File.Delete(filePath);
            Assert.False(File.Exists(filePath));
        }
        finally
        {
            replacement?.Dispose();
            borrower?.Dispose();
            owner?.Dispose();
            CleanupDbFile(connectionString);
        }
    }

    /// <summary>
    /// SQLite 文件生命周期等待必须持续到同连接串的最后一个客户端完成连接池清理。
    /// </summary>
    [Fact]
    public async Task SqliteProvider_WaitForPoolRelease_WaitsForLastClient()
    {
        var filePath = Path.Combine(Path.GetTempPath(), $"torm_sqlite_release_{Guid.NewGuid():N}.db");
        var connectionString = $"Data Source={filePath};journal mode=WAL";
        OrmClient? firstClient = null;
        OrmClient? secondClient = null;
        try
        {
            firstClient = new OrmClient(new ConnectionConfig
            {
                DatabaseType = DatabaseType.Sqlite,
                ConnectionString = connectionString
            });
            secondClient = new OrmClient(new ConnectionConfig
            {
                DatabaseType = DatabaseType.Sqlite,
                ConnectionString = connectionString
            });
            await firstClient.Ado.GetOpenedConnectionAsync();

            var releaseTask = SqliteProvider.WaitForPoolReleaseAsync(connectionString);
            Assert.False(releaseTask.IsCompleted);

            await firstClient.DisposeAsync();
            firstClient = null;
            Assert.False(releaseTask.IsCompleted);

            await secondClient.DisposeAsync();
            secondClient = null;
            await releaseTask.WaitAsync(TimeSpan.FromSeconds(5));

            File.Delete(filePath);
            Assert.False(File.Exists(filePath));
        }
        finally
        {
            if (firstClient != null)
                await firstClient.DisposeAsync();
            if (secondClient != null)
                await secondClient.DisposeAsync();
            CleanupDbFile(connectionString);
        }
    }

    /// <summary>
    /// 在固定客户端上连续查询，放大连接池被并发清理时的竞态窗口。
    /// </summary>
    private static async Task QuerySqliteRepeatedlyAsync(OrmClient client, int count)
    {
        for (var index = 0; index < count; index++)
        {
            var user = await client.Queryable<TestUser>().FirstAsync();
            Assert.NotNull(user);
            Assert.Equal("Alice", user.Name);
        }
    }

    /// <summary>
    /// 反复创建和释放同连接串客户端，模拟多个历史请求交错结束的场景。
    /// </summary>
    private static async Task DisposeSqlitePeersRepeatedlyAsync(string connectionString, int count)
    {
        for (var index = 0; index < count; index++)
        {
            await using var peerClient = new OrmClient(new ConnectionConfig
            {
                DatabaseType = DatabaseType.Sqlite,
                ConnectionString = connectionString
            });
            await peerClient.Ado.GetOpenedConnectionAsync();
        }
    }

    #endregion

    #region OrmClient - Transaction

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task OrmClient_Transaction_Commit_SavesChanges(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            await db.Ado.BeginTransactionAsync();
            try
            {
                var user = CreateTestUser();
                await db.Insertable(user).ExecuteAsync();

                await db.Ado.CommitTransactionAsync();

                var count = await db.Queryable<TestUser>().CountAsync();
                Assert.Equal(1, count);
            }
            catch
            {
                await db.Ado.RollbackTransactionAsync();
                throw;
            }
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task OrmClient_Transaction_Rollback_DoesNotSaveChanges(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            await db.Ado.BeginTransactionAsync();
            try
            {
                var user = CreateTestUser();
                await db.Insertable(user).ExecuteAsync();

                await db.Ado.RollbackTransactionAsync();

                var count = await db.Queryable<TestUser>().CountAsync();
                Assert.Equal(0, count);
            }
            catch
            {
                await db.Ado.RollbackTransactionAsync();
                throw;
            }
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    #endregion

    #region OrmClient - Aop

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task OrmClient_Aop_OnLogExecuting_CapturesSql(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            string? capturedSql = null;
            db.Aop.OnLogExecuting += (sql, parameters) =>
            {
                capturedSql = sql;
            };

            var user = CreateTestUser();
            await db.Insertable(user).ExecuteAsync();

            Assert.NotNull(capturedSql);
            Assert.Contains("INSERT", capturedSql);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task OrmClient_Aop_OnLogExecuted_CapturesExecution(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            string? capturedSql = null;
            db.Aop.OnLogExecuted += (sql, parameters, elapsedMs) =>
            {
                capturedSql = sql;
            };

            var user = CreateTestUser();
            await db.Insertable(user).ExecuteAsync();

            Assert.NotNull(capturedSql);
            Assert.Contains("INSERT", capturedSql);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task OrmClient_Aop_DataExecuting_BeforeInsert(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            db.Aop.OnDataExecuting += (args) =>
            {
                if (args.Column.ColumnName == "CreateTime")
                {
                    args.Value = new DateTime(2024, 12, 25);
                }
            };

            var user = CreateTestUser();
            user.CreateTime = DateTime.UtcNow;
            await db.Insertable(user).ExecuteAsync();

            var result = await db.Queryable<TestUser>().FirstAsync();
            Assert.NotNull(result);
            Assert.Equal(new DateTime(2024, 12, 25), result.CreateTime);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    #endregion

    #region OrmClient - Multiple Operations

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task OrmClient_MultipleOperations_InsertQueryUpdateDelete(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            // Insert
            var user = CreateTestUser();
            await db.Insertable(user).ExecuteAsync();

            // Query
            var result = await db.Queryable<TestUser>().FirstAsync();
            Assert.NotNull(result);
            Assert.Equal("Alice", result.Name);

            // Update
            result.Name = "UpdatedAlice";
            await db.Updatable(result).ExecuteAsync();

            // Verify Update
            var updated = await db.Queryable<TestUser>().FirstAsync();
            Assert.NotNull(updated);
            Assert.Equal("UpdatedAlice", updated.Name);

            // Delete
            await db.Deletable(updated).ExecuteAsync();

            // Verify Delete
            var count = await db.Queryable<TestUser>().CountAsync();
            Assert.Equal(0, count);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    #endregion

    #region OrmClient - ConnectionConfig Options

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void OrmClient_ConnectionConfig_EnumAsString_True(DatabaseType dbType)
    {
        var config = new ConnectionConfig
        {
            DatabaseType = dbType,
            EnumAsString = true
        };

        using var db = new OrmClient(config);
        Assert.True(db.ConnectionConfig.EnumAsString);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void OrmClient_ConnectionConfig_EnumAsString_False(DatabaseType dbType)
    {
        var config = new ConnectionConfig
        {
            DatabaseType = dbType,
            EnumAsString = false
        };

        using var db = new OrmClient(config);
        Assert.False(db.ConnectionConfig.EnumAsString);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void OrmClient_ConnectionConfig_ConfigId_Default(DatabaseType dbType)
    {
        var config = new ConnectionConfig
        {
            DatabaseType = dbType
        };

        using var db = new OrmClient(config);
        Assert.Equal("default", db.ConnectionConfig.ConfigId);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void OrmClient_ConnectionConfig_ConfigId_Custom(DatabaseType dbType)
    {
        var config = new ConnectionConfig
        {
            DatabaseType = dbType,
            ConfigId = "custom_config"
        };

        using var db = new OrmClient(config);
        Assert.Equal("custom_config", db.ConnectionConfig.ConfigId);
    }

    #endregion

    #region OrmClient - SplitTable

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void OrmClient_SplitTableService_CanBeSet(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var splitTableService = new DefaultSplitTableService(SplitTableType.Month);

        db.SplitTableService = splitTableService;

        Assert.Same(splitTableService, db.SplitTableService);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void OrmClient_SplitTableService_DefaultIsNull(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);

        Assert.Null(db.SplitTableService);
    }

    #endregion

    #region OrmClient - DbProvider

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void OrmClient_DbProvider_QuoteName_CorrectFormat(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);

        var quoted = db.DbProvider.QuoteName("test_column");

        Assert.NotNull(quoted);
        Assert.NotEqual("test_column", quoted);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void OrmClient_DbProvider_ParameterPrefix_Correct(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);

        var prefix = db.DbProvider.ParameterPrefix;

        Assert.NotNull(prefix);
        Assert.NotEmpty(prefix);
    }

    #endregion
}
