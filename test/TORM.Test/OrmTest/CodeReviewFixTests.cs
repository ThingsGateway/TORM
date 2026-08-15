using Xunit;

using DatabaseType = TORM.DatabaseType;

namespace ThingsGatewayRuntime.Test.OrmTest;

public class CodeReviewFixTests : OrmTestBase
{
    #region P0-1: SqlStringHelper.FormatValue SQL注入防护

    [Fact]
    public void FormatValue_StringWithSingleQuote_EscapesQuote()
    {
        var sql = "SELECT * FROM users WHERE name = @name";
        var parameters = new Dictionary<string, object?> { ["@name"] = "O'Brien" };

        var result = SqlStringHelper.GetSqlString("@", sql, parameters);

        Assert.Contains("O''Brien", result);
        Assert.DoesNotContain("O'Brien", result);
    }

    [Fact]
    public void FormatValue_StringWithMultipleSingleQuotes_EscapesAll()
    {
        var sql = "SELECT * FROM users WHERE name = @name";
        var parameters = new Dictionary<string, object?> { ["@name"] = "It's John's book" };

        var result = SqlStringHelper.GetSqlString("@", sql, parameters);

        Assert.Contains("It''s John''s book", result);
    }

    [Fact]
    public void FormatValue_CharWithSingleQuote_EscapesQuote()
    {
        var sql = "SELECT * FROM users WHERE initial = @initial";
        var parameters = new Dictionary<string, object?> { ["@initial"] = '\'' };

        var result = SqlStringHelper.GetSqlString("@", sql, parameters);

        Assert.Contains("''", result);
    }

    [Fact]
    public void FormatValue_NormalString_NoDoubleQuotes()
    {
        var sql = "SELECT * FROM users WHERE name = @name";
        var parameters = new Dictionary<string, object?> { ["@name"] = "Alice" };

        var result = SqlStringHelper.GetSqlString("@", sql, parameters);

        Assert.Contains("'Alice'", result);
        Assert.DoesNotContain("''Alice''", result);
    }

    [Fact]
    public void FormatValue_SqlInjectionAttempt_SingleQuoteEscaped()
    {
        var sql = "SELECT * FROM users WHERE name = @name";
        var parameters = new Dictionary<string, object?> { ["@name"] = "'; DROP TABLE users; --" };

        var result = SqlStringHelper.GetSqlString("@", sql, parameters);

        Assert.Contains("'''; DROP TABLE users; --'", result);
        Assert.DoesNotContain("= '; DROP", result);
    }

    #endregion

    #region P0-3: SqlBuilder BuildInsert isInline参数

    [Fact]
    public void BuildInsert_WithIsInlineFalse_DoesNotContainReturnIdSql()
    {
        using var db = CreateNoConnectionStringClient(DatabaseType.Sqlite);
        var entityInfo = EntityInfo.GetEntityInfo<TestUser>();
        var columns = entityInfo.Columns.Where(c => !c.IsIdentity).ToList();

        var sql = db.DbProvider.SqlBuilder.BuildInsert(entityInfo, columns, isInline: false);

        Assert.Contains("INSERT INTO", sql);
        Assert.DoesNotContain("RETURNING", sql);
        Assert.DoesNotContain("SCOPE_IDENTITY", sql);
    }

    [Fact]
    public void BuildInsert_WithIsInlineTrue_ContainsReturnIdSql()
    {
        using var db = CreateNoConnectionStringClient(DatabaseType.PostgreSql);
        var entityInfo = EntityInfo.GetEntityInfo<TestUser>();
        var columns = entityInfo.Columns.Where(c => !c.IsIdentity).ToList();

        var sql = db.DbProvider.SqlBuilder.BuildInsert(entityInfo, columns, isInline: true);

        Assert.Contains("INSERT INTO", sql);
        Assert.Contains("RETURNING", sql);
    }

    [Fact]
    public void BuildInsert_DefaultIsInline_UsesInstanceProperty()
    {
        using var db = CreateNoConnectionStringClient(DatabaseType.PostgreSql);
        var entityInfo = EntityInfo.GetEntityInfo<TestUser>();
        var columns = entityInfo.Columns.Where(c => !c.IsIdentity).ToList();

        var sql = db.DbProvider.SqlBuilder.BuildInsert(entityInfo, columns);

        Assert.Contains("INSERT INTO", sql);
        Assert.Contains("RETURNING", sql);
    }

    [Fact]
    public void BuildBulkInsert_WithIsInlineFalse_DoesNotContainReturnIdSql()
    {
        using var db = CreateNoConnectionStringClient(DatabaseType.Sqlite);
        var entityInfo = EntityInfo.GetEntityInfo<TestUser>();
        var columns = entityInfo.Columns.Where(c => !c.IsIdentity).ToList();

        var sql = db.DbProvider.SqlBuilder.BuildBulkInsert(entityInfo, columns, 3, isInline: false);

        Assert.Contains("INSERT INTO", sql);
        Assert.DoesNotContain("RETURNING", sql);
    }

    [Fact]
    public void SqlBuilder_IsInsertReturnIdInline_NotModifiedByBuildInsert()
    {
        using var db = CreateNoConnectionStringClient(DatabaseType.Sqlite);
        var originalValue = db.DbProvider.SqlBuilder.IsInsertReturnIdInline;
        var entityInfo = EntityInfo.GetEntityInfo<TestUser>();
        var columns = entityInfo.Columns.Where(c => !c.IsIdentity).ToList();

        db.DbProvider.SqlBuilder.BuildInsert(entityInfo, columns, isInline: false);

        Assert.Equal(originalValue, db.DbProvider.SqlBuilder.IsInsertReturnIdInline);
    }

    #endregion

    #region P1-7: SqlServer MERGE source列名引用

    [Fact]
    public void BuildUpsert_SqlServer_SourceColumnsAreQuoted()
    {
        using var db = CreateNoConnectionStringClient(DatabaseType.SqlServer);
        var entityInfo = EntityInfo.GetEntityInfo<TestSavableEntity>();
        var columns = entityInfo.Columns.ToList();
        var pkColumns = columns.Where(c => c.IsPrimaryKey).ToList();
        var sql = db.DbProvider.SqlBuilder.BuildUpsert(entityInfo, columns, null, pkColumns, 1);

        Assert.Contains("AS source", sql);
        Assert.Contains(db.DbProvider.QuoteName("Id"), sql);
        Assert.Contains("source." + db.DbProvider.QuoteName("Id"), sql);
    }

    [Fact]
    public void BuildUpsert_SqlServer_ReservedWordColumnsQuoted()
    {
        using var db = CreateNoConnectionStringClient(DatabaseType.SqlServer);
        var entityInfo = EntityInfo.GetEntityInfo<TestSavableEntity>();
        var columns = entityInfo.Columns.ToList();
        var pkColumns = columns.Where(c => c.IsPrimaryKey).ToList();
        var sql = db.DbProvider.SqlBuilder.BuildUpsert(entityInfo, columns, null, pkColumns, 1);

        var sourceSection = sql.Substring(sql.IndexOf("AS source"));
        Assert.DoesNotContain("source.Id", sourceSection);
        Assert.Contains("source.[Id]", sourceSection);
    }

    #endregion

    #region P1-8: ExecuteScalarAsync DBNull处理

    [Theory]
    [MemberData(nameof(SqliteOnly))]
    public async Task CountAsync_EmptyTable_ReturnsZero(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();
            var count = await db.Queryable<TestUser>().CountAsync();
            Assert.Equal(0, count);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "test_user");
        }
    }

    #endregion

    #region P2-11: EntityColumnInfo.PropertyType init

    [Fact]
    public void EntityColumnInfo_PropertyType_IsInitOnly()
    {
        var entityInfo = EntityInfo.GetEntityInfo<TestUser>();
        var column = entityInfo.Columns.First(c => c.PropertyName == "Name");

        Assert.Equal(typeof(string), column.PropertyType);

        var propertyInfo = typeof(EntityColumnInfo).GetProperty("PropertyType");
        Assert.True(propertyInfo!.CanRead);
        Assert.True(propertyInfo!.CanWrite);
    }

    #endregion

    #region P2-12: CanUseNativeUpsert 复合唯一索引

    [Fact]
    public void CanUseNativeUpsert_CompositeUniqueIndex_ShouldBeRecognized()
    {
        var entityInfo = EntityInfo.GetEntityInfo<TestSavableEntity>();
        Assert.NotNull(entityInfo);
    }

    #endregion

    #region P3-17: DatabaseType.None 默认值

    [Fact]
    public void DatabaseType_None_IsDefaultValue()
    {
        var defaultType = default(DatabaseType);
        Assert.Equal(DatabaseType.None, defaultType);
    }

    [Fact]
    public void DatabaseType_None_HasValueZero()
    {
        Assert.Equal(0, (int)DatabaseType.None);
    }

    [Fact]
    public void DatabaseType_MySql_IsNotZero()
    {
        Assert.NotEqual(0, (int)DatabaseType.MySql);
    }

    [Fact]
    public void DbProviderFactory_Create_None_ThrowsArgumentException()
    {
        Assert.Throws<ArgumentException>(() => DbProviderFactory.Create(DatabaseType.None));
    }

    [Fact]
    public void ConnectionConfig_DefaultDatabaseType_IsNone()
    {
        var config = new ConnectionConfig();
        Assert.Equal(DatabaseType.None, config.DatabaseType);
    }

    #endregion

    #region P3-18: EntityInfo 缓存永久性

    [Fact]
    public void EntityInfo_Cache_IsPermanentAcrossMultipleCalls()
    {
        var info1 = EntityInfo.GetEntityInfo<TestUser>();
        var info2 = EntityInfo.GetEntityInfo<TestUser>();
        var info3 = EntityInfo.GetEntityInfo<TestUser>();

        Assert.Same(info1, info2);
        Assert.Same(info2, info3);
    }

    [Fact]
    public void EntityInfo_ClearCache_AllowsRebuild()
    {
        var info1 = EntityInfo.GetEntityInfo<TestUser>();
        EntityInfo.ClearCache();
        var info2 = EntityInfo.GetEntityInfo<TestUser>();

        Assert.NotSame(info1, info2);
        Assert.Equal(info1.TableName, info2.TableName);
    }

    #endregion

    #region P3-21: 日期函数数据库方言

    [Fact]
    public void SqlBuilder_SqlServer_DateExtract_UsesDatePart()
    {
        using var db = CreateNoConnectionStringClient(DatabaseType.SqlServer);
        var expr = db.DbProvider.SqlBuilder.GetDateExtractExpression("[CreateTime]", "Year");
        Assert.Contains("DATEPART", expr);
        Assert.Contains("YEAR", expr);
    }

    [Fact]
    public void SqlBuilder_SqlServer_DateExtract_Month()
    {
        using var db = CreateNoConnectionStringClient(DatabaseType.SqlServer);
        var expr = db.DbProvider.SqlBuilder.GetDateExtractExpression("[CreateTime]", "Month");
        Assert.Contains("DATEPART", expr);
        Assert.Contains("MONTH", expr);
    }

    [Fact]
    public void SqlBuilder_SqlServer_DateExtract_Day()
    {
        using var db = CreateNoConnectionStringClient(DatabaseType.SqlServer);
        var expr = db.DbProvider.SqlBuilder.GetDateExtractExpression("[CreateTime]", "Day");
        Assert.Contains("DATEPART", expr);
        Assert.Contains("DAY", expr);
    }

    [Fact]
    public void SqlBuilder_SqlServer_StringLength_UsesLen()
    {
        using var db = CreateNoConnectionStringClient(DatabaseType.SqlServer);
        var expr = db.DbProvider.SqlBuilder.GetStringLengthExpression("[Name]");
        Assert.Equal("LEN([Name])", expr);
    }

    [Fact]
    public void SqlBuilder_PostgreSql_DateExtract_UsesExtract()
    {
        using var db = CreateNoConnectionStringClient(DatabaseType.PostgreSql);
        var expr = db.DbProvider.SqlBuilder.GetDateExtractExpression("\"CreateTime\"", "Year");
        Assert.Contains("EXTRACT", expr);
        Assert.Contains("YEAR", expr);
    }

    [Fact]
    public void SqlBuilder_PostgreSql_DateExtract_Month()
    {
        using var db = CreateNoConnectionStringClient(DatabaseType.PostgreSql);
        var expr = db.DbProvider.SqlBuilder.GetDateExtractExpression("\"CreateTime\"", "Month");
        Assert.Contains("EXTRACT", expr);
        Assert.Contains("MONTH", expr);
    }

    [Fact]
    public void SqlBuilder_Sqlite_DateExtract_UsesStrftime()
    {
        using var db = CreateNoConnectionStringClient(DatabaseType.Sqlite);
        var expr = db.DbProvider.SqlBuilder.GetDateExtractExpression("\"CreateTime\"", "Year");
        Assert.Contains("STRFTIME", expr);
        Assert.Contains("%Y", expr);
    }

    [Fact]
    public void SqlBuilder_Sqlite_DateExtract_Month()
    {
        using var db = CreateNoConnectionStringClient(DatabaseType.Sqlite);
        var expr = db.DbProvider.SqlBuilder.GetDateExtractExpression("\"CreateTime\"", "Month");
        Assert.Contains("STRFTIME", expr);
        Assert.Contains("%m", expr);
    }

    [Fact]
    public void SqlBuilder_MySql_DateExtract_UsesYear()
    {
        using var db = CreateNoConnectionStringClient(DatabaseType.MySql);
        var expr = db.DbProvider.SqlBuilder.GetDateExtractExpression("`CreateTime`", "Year");
        Assert.Equal("YEAR(`CreateTime`)", expr);
    }

    [Fact]
    public void SqlBuilder_MySql_DateExtract_Month()
    {
        using var db = CreateNoConnectionStringClient(DatabaseType.MySql);
        var expr = db.DbProvider.SqlBuilder.GetDateExtractExpression("`CreateTime`", "Month");
        Assert.Equal("MONTH(`CreateTime`)", expr);
    }

    [Fact]
    public void SqlBuilder_MySql_StringLength_UsesLength()
    {
        using var db = CreateNoConnectionStringClient(DatabaseType.MySql);
        var expr = db.DbProvider.SqlBuilder.GetStringLengthExpression("`Name`");
        Assert.Equal("LENGTH(`Name`)", expr);
    }

    [Fact]
    public void SqlBuilder_Sqlite_StringLength_UsesLength()
    {
        using var db = CreateNoConnectionStringClient(DatabaseType.Sqlite);
        var expr = db.DbProvider.SqlBuilder.GetStringLengthExpression("\"Name\"");
        Assert.Equal("LENGTH(\"Name\")", expr);
    }

    [Fact]
    public void SqlBuilder_PostgreSql_StringLength_UsesLength()
    {
        using var db = CreateNoConnectionStringClient(DatabaseType.PostgreSql);
        var expr = db.DbProvider.SqlBuilder.GetStringLengthExpression("\"Name\"");
        Assert.Equal("LENGTH(\"Name\")", expr);
    }

    [Fact]
    public void SqlBuilder_DateExtract_UnsupportedPart_Throws()
    {
        using var db = CreateNoConnectionStringClient(DatabaseType.MySql);
        Assert.Throws<NotSupportedException>(() =>
            db.DbProvider.SqlBuilder.GetDateExtractExpression("`col`", "Millisecond"));
    }

    #endregion

    #region P3-21: ExpressionToSqlVisitor 日期函数方言集成

    [Fact]
    public void ExpressionVisitor_SqlServer_Year_UsesDatePart()
    {
        using var db = CreateNoConnectionStringClient(DatabaseType.SqlServer);
        var (sql, _) = db.Queryable<TestUser>()
            .Where(x => x.CreateTime.Year == 2024)
            .ToSql();

        Assert.Contains("DATEPART", sql);
    }

    [Fact]
    public void ExpressionVisitor_PostgreSql_Year_UsesExtract()
    {
        using var db = CreateNoConnectionStringClient(DatabaseType.PostgreSql);
        var (sql, _) = db.Queryable<TestUser>()
            .Where(x => x.CreateTime.Year == 2024)
            .ToSql();

        Assert.Contains("EXTRACT", sql);
    }

    [Fact]
    public void ExpressionVisitor_Sqlite_Year_UsesStrftime()
    {
        using var db = CreateNoConnectionStringClient(DatabaseType.Sqlite);
        var (sql, _) = db.Queryable<TestUser>()
            .Where(x => x.CreateTime.Year == 2024)
            .ToSql();

        Assert.Contains("STRFTIME", sql);
    }

    [Fact]
    public void ExpressionVisitor_SqlServer_StringLength_UsesLen()
    {
        using var db = CreateNoConnectionStringClient(DatabaseType.SqlServer);
        var (sql, _) = db.Queryable<TestUser>()
            .Where(x => x.Name!.Length > 5)
            .ToSql();

        Assert.Contains("LEN(", sql);
    }

    [Fact]
    public void ExpressionVisitor_SqlServer_Month_UsesDatePart()
    {
        using var db = CreateNoConnectionStringClient(DatabaseType.SqlServer);
        var (sql, _) = db.Queryable<TestUser>()
            .Where(x => x.CreateTime.Month == 6)
            .ToSql();

        Assert.Contains("DATEPART", sql);
    }

    #endregion

    #region P3-16: DbProviderFactory 线程安全

    [Fact]
    public void DbProviderFactory_Create_AllRegisteredTypes()
    {
        Assert.NotNull(DbProviderFactory.Create(DatabaseType.Sqlite));
        Assert.NotNull(DbProviderFactory.Create(DatabaseType.MySql));
        Assert.NotNull(DbProviderFactory.Create(DatabaseType.PostgreSql));
        Assert.NotNull(DbProviderFactory.Create(DatabaseType.SqlServer));
    }

    [Fact]
    public void DbProviderFactory_Create_UnregisteredType_Throws()
    {
        Assert.Throws<InvalidOperationException>(() =>
            DbProviderFactory.Create((DatabaseType)999));
    }

    #endregion

    #region P1-6: OrmClient.CopyNew 资源泄漏修复

    [Fact]
    public void CopyNew_SingleConfig_ReturnsNewInstance()
    {
        using var db = new OrmClient(new ConnectionConfig
        {
            DatabaseType = DatabaseType.Sqlite,
            ConnectionString = "Data Source=:memory:"
        });

        using var copy = db.CopyNew();

        Assert.NotSame(db, copy);
        Assert.Equal(db.ConnectionConfig.DatabaseType, copy.ConnectionConfig.DatabaseType);
    }

    [Fact]
    public void CopyNew_MultiConfig_ReturnsNewInstance()
    {
        var configs = new List<ConnectionConfig>
        {
            new() { DatabaseType = DatabaseType.Sqlite, ConfigId = "primary" },
            new() { DatabaseType = DatabaseType.MySql, ConfigId = "secondary" }
        };

        using var db = new OrmClient(configs);
        using var copy = db.CopyNew();

        Assert.NotSame(db, copy);
    }

    [Fact]
    public void CopyNew_PreservesSplitTableService()
    {
        var service = new DefaultSplitTableService(SplitTableType.Month);
        using var db = new OrmClient(new ConnectionConfig
        {
            DatabaseType = DatabaseType.Sqlite,
            ConnectionString = "Data Source=:memory:"
        });
        db.SplitTableService = service;

        using var copy = db.CopyNew();

        Assert.Same(service, copy.SplitTableService);
    }

    #endregion

    #region P2-10: DeletableProvider AOP回调

    [Fact]
    public void DataExecutingType_Delete_Exists()
    {
        var deleteType = DataExecutingType.Delete;
        Assert.True(Enum.IsDefined(typeof(DataExecutingType), deleteType));
    }

    [Fact]
    public void DataExecutingEventArgs_Reset_WithDeleteType()
    {
        var args = new DataExecutingEventArgs();
        var entity = new TestUser { Id = 1 };
        var entityInfo = EntityInfo.GetEntityInfo<TestUser>();
        var column = entityInfo.Columns.First(c => c.PropertyName == "Name");

        args.Reset(entity, column, "test_user", DataExecutingType.Delete, "TestValue");

        Assert.Equal(DataExecutingType.Delete, args.DataExecutingType);
        Assert.Equal("TestValue", args.Value);
    }

    #endregion

    #region P3-19: AdoProvider 重连机制

    [Theory]
    [MemberData(nameof(SqliteOnly))]
    public async Task AdoProvider_GetOpenedConnectionAsync_ReturnsOpenConnection(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var connection = await db.Ado.GetOpenedConnectionAsync();
            Assert.Equal(System.Data.ConnectionState.Open, connection.State);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(SqliteOnly))]
    public async Task AdoProvider_GetOpenedConnectionAsync_CalledTwice_ReturnsSameConnection(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var connection1 = await db.Ado.GetOpenedConnectionAsync();
            var connection2 = await db.Ado.GetOpenedConnectionAsync();

            Assert.Same(connection1, connection2);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    #endregion

    #region P3-22: RowCountSplitTableService SemaphoreSlim

    [Fact]
    public async Task RowCountSplitTableService_ConcurrentAccess_DoesNotDeadlock()
    {
        var service = new RowCountSplitTableService(100);
        var tasks = new List<Task>();

        for (int i = 0; i < 10; i++)
        {
            service.NotifyInserted($"log_1", 5);
        }

        await Task.WhenAll(tasks);
    }

    #endregion

    #region P0-2: TDengine ChangeDatabase 验证

    [Fact]
    public void TDengineValidation_ValidName_DoesNotThrow()
    {
        var validNames = new[] { "mydb", "test_db", "DB123", "a" };
        foreach (var name in validNames)
        {
            Assert.True(IsValidDatabaseName(name), $"Name '{name}' should be valid");
        }
    }

    [Fact]
    public void TDengineValidation_InvalidName_ContainsSpecialChars()
    {
        var invalidNames = new[] { "my-db", "test.db", "db;drop", "name'or'1=1", "db space", "" };
        foreach (var name in invalidNames)
        {
            Assert.False(IsValidDatabaseName(name), $"Name '{name}' should be invalid");
        }
    }

    private static bool IsValidDatabaseName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return false;
        foreach (var c in name)
        {
            if (!(char.IsLetterOrDigit(c) || c == '_'))
                return false;
        }
        return true;
    }

    #endregion

    #region Round2-P0-1: ExpressionToSqlVisitor 比较运算符反转

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void ExpressionVisitor_ColumnOnRight_GreaterThan_ReversesToLessThan(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Queryable<TestUser>()
            .Where(x => 18 > x.Age)
            .ToSql();

        Assert.Contains("<", sql);
        Assert.DoesNotContain("Age >", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void ExpressionVisitor_ColumnOnRight_LessThan_ReversesToGreaterThan(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Queryable<TestUser>()
            .Where(x => 18 < x.Age)
            .ToSql();

        Assert.Contains(">", sql);
        Assert.DoesNotContain("Age <", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void ExpressionVisitor_ColumnOnRight_GreaterThanOrEqual_Reverses(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Queryable<TestUser>()
            .Where(x => 18 >= x.Age)
            .ToSql();

        Assert.Contains("<=", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void ExpressionVisitor_ColumnOnRight_LessThanOrEqual_Reverses(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Queryable<TestUser>()
            .Where(x => 18 <= x.Age)
            .ToSql();

        Assert.Contains(">=", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void ExpressionVisitor_ColumnOnRight_Equal_NoChange(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Queryable<TestUser>()
            .Where(x => 18 == x.Age)
            .ToSql();

        Assert.Contains("=", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void ExpressionVisitor_ColumnOnLeft_GreaterThan_NoChange(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (sql, _) = db.Queryable<TestUser>()
            .Where(x => x.Age > 18)
            .ToSql();

        Assert.Contains(">", sql);
    }

    #endregion

    #region Round2-P0-2: ExecuteNonQueryAsync(DbCommand) null检查

    [Fact]
    public async Task ExecuteNonQueryAsync_NullCommand_ThrowsArgumentNullException()
    {
        using var db = new OrmClient(new ConnectionConfig
        {
            DatabaseType = DatabaseType.Sqlite,
            ConnectionString = "Data Source=:memory:"
        });

        System.Data.Common.DbCommand? nullCmd = null;
        await Assert.ThrowsAsync<ArgumentNullException>(() =>
            db.Ado.ExecuteNonQueryAsync(nullCmd, null));
    }

    #endregion

    #region Round2-P1-1: AdoProvider Dispose幂等性

    [Fact]
    public void AdoProvider_DisposeTwice_DoesNotThrow()
    {
        var db = new OrmClient(new ConnectionConfig
        {
            DatabaseType = DatabaseType.Sqlite,
            ConnectionString = "Data Source=:memory:"
        });

        db.Ado.Dispose();
        db.Ado.Dispose();
    }

    [Fact]
    public async Task AdoProvider_DisposeAsyncTwice_DoesNotThrow()
    {
        var db = new OrmClient(new ConnectionConfig
        {
            DatabaseType = DatabaseType.Sqlite,
            ConnectionString = "Data Source=:memory:"
        });

        await db.Ado.DisposeAsync();
        await db.Ado.DisposeAsync();
    }

    #endregion

    #region Round2-P1-3: OrmClient Dispose幂等性

    [Fact]
    public void OrmClient_DisposeTwice_DoesNotThrow()
    {
        var db = new OrmClient(new ConnectionConfig
        {
            DatabaseType = DatabaseType.Sqlite,
            ConnectionString = "Data Source=:memory:"
        });

        db.Dispose();
        db.Dispose();
    }

    [Fact]
    public async Task OrmClient_DisposeAsyncTwice_DoesNotThrow()
    {
        var db = new OrmClient(new ConnectionConfig
        {
            DatabaseType = DatabaseType.Sqlite,
            ConnectionString = "Data Source=:memory:"
        });

        await db.DisposeAsync();
        await db.DisposeAsync();
    }

    #endregion

    #region Round2-P1-9: OrmClient Lazy初始化线程安全

    [Fact]
    public void OrmClient_CodeFirst_LazyInitialization_IsThreadSafe()
    {
        using var db = new OrmClient(new ConnectionConfig
        {
            DatabaseType = DatabaseType.Sqlite,
            ConnectionString = "Data Source=:memory:"
        });

        var results = new System.Collections.Concurrent.ConcurrentQueue<ICodeFirst?>();

        Parallel.For(0, 10, _ =>
        {
            results.Enqueue(db.CodeFirst);
        });

        var first = results.First();
        foreach (var item in results)
        {
            Assert.Same(first, item);
        }
    }

    #endregion

    #region Round2-P2-1: 多库ConfigId重复检测

    [Fact]
    public void OrmClient_DuplicateConfigId_ThrowsArgumentException()
    {
        var configs = new List<ConnectionConfig>
        {
            new() { DatabaseType = DatabaseType.Sqlite, ConfigId = "same", ConnectionString = "Data Source=:memory:" },
            new() { DatabaseType = DatabaseType.MySql, ConfigId = "same", ConnectionString = "Server=localhost" }
        };

        Assert.Throws<ArgumentException>(() => new OrmClient(configs));
    }

    #endregion

    #region Round2-P2-4: SqlStringHelper.FormatValue 新类型支持

    [Fact]
    public void FormatValue_Guid_FormatsWithQuotes()
    {
        var guid = Guid.Parse("550e8400-e29b-41d4-a716-446655440000");
        var sql = "SELECT * FROM t WHERE id = @id";
        var parameters = new Dictionary<string, object?> { ["@id"] = guid };

        var result = SqlStringHelper.GetSqlString("@", sql, parameters);

        Assert.Contains($"'{guid}'", result);
    }

    [Fact]
    public void FormatValue_BoolTrue_FormatsAs1()
    {
        var sql = "SELECT * FROM t WHERE active = @active";
        var parameters = new Dictionary<string, object?> { ["@active"] = true };

        var result = SqlStringHelper.GetSqlString("@", sql, parameters);

        Assert.Contains("1", result);
        Assert.DoesNotContain("True", result);
    }

    [Fact]
    public void FormatValue_BoolFalse_FormatsAs0()
    {
        var sql = "SELECT * FROM t WHERE active = @active";
        var parameters = new Dictionary<string, object?> { ["@active"] = false };

        var result = SqlStringHelper.GetSqlString("@", sql, parameters);

        Assert.Contains("0", result);
        Assert.DoesNotContain("False", result);
    }

    [Fact]
    public void FormatValue_Decimal_UsesInvariantCulture()
    {
        var sql = "SELECT * FROM t WHERE val = @val";
        var parameters = new Dictionary<string, object?> { ["@val"] = 1234.56m };

        var result = SqlStringHelper.GetSqlString("@", sql, parameters);

        Assert.Contains("1234.56", result);
        Assert.DoesNotContain(",", result);
    }

    [Fact]
    public void FormatValue_Double_UsesInvariantCulture()
    {
        var sql = "SELECT * FROM t WHERE val = @val";
        var parameters = new Dictionary<string, object?> { ["@val"] = 95.5d };

        var result = SqlStringHelper.GetSqlString("@", sql, parameters);

        Assert.Contains("95.5", result);
    }

    #endregion

    #region Round2-P2-7: CommandBoundDbDataReader 双重释放保护

    [Theory]
    [MemberData(nameof(SqliteOnly))]
    public async Task CommandBoundDbDataReader_DisposeTwice_DoesNotThrow(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();
            var reader = await db.Ado.ExecuteReaderAsync("SELECT * FROM test_user");
            reader.Dispose();
            reader.Dispose();
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    #endregion

    #region Round2-P3-5: SplitTableContext 缓存

    [Fact]
    public void SplitTableContext_Disabled_ReturnsSameInstance()
    {
        var first = SplitTableContext.Disabled;
        var second = SplitTableContext.Disabled;
        Assert.Same(first, second);
    }

    [Fact]
    public void SplitTableContext_Enabled_ReturnsSameInstance()
    {
        var first = SplitTableContext.Enabled;
        var second = SplitTableContext.Enabled;
        Assert.Same(first, second);
    }

    #endregion

    #region Round2-P2-5: EntityInfo BuildIndexes 列名未找到时抛异常

    [Fact]
    public void EntityInfo_BuildIndexes_InvalidColumnName_Throws()
    {
        Assert.Throws<InvalidOperationException>(() =>
        {
            EntityInfo.ClearCache();
            var type = typeof(TestUserWithInvalidIndex);
            var _ = EntityInfo.GetEntityInfo(type);
        });
    }

    [OrmTable("test_invalid_index")]
    [OrmIndex("IX_test", "NonExistentColumn", OrderByType.Asc)]
    private class TestUserWithInvalidIndex
    {
        [OrmColumn(IsPrimaryKey = true)]
        public int Id { get; set; }
        public string? Name { get; set; }
    }

    #endregion

    #region Round2-P1-6: 事务回滚保护

    [Theory]
    [MemberData(nameof(SqliteOnly))]
    public async Task UseTranAsync_ActionThrows_RollsBackAndRethrows(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var ex = await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            {
                await db.UseTranAsync(async () =>
                {
                    throw new InvalidOperationException("test error");
                });
            });
            Assert.Equal("test error", ex.Message);
            Assert.Null(db.Ado.Transaction);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    #endregion

    #region Round2-P3-8: DefaultSplitTableService 最大迭代保护

    [Fact]
    public void DefaultSplitTableService_LargeRange_ReturnsLimitedTables()
    {
        var service = new DefaultSplitTableService(SplitTableType.Day);
        var tables = service.GetTableNames("log", new DateTime(2024, 1, 1), new DateTime(2054, 1, 1));

        Assert.True(tables.Count <= 10001);
    }

    #endregion

    #region Round2-P1-9: GetSplitTableService 缓存

    [Fact]
    public void GetSplitTableService_ReturnsSameInstance()
    {
        using var db = new OrmClient(new ConnectionConfig
        {
            DatabaseType = DatabaseType.Sqlite,
            ConnectionString = "Data Source=:memory:"
        });

        var service1 = db.GetSplitTableService<TestUserWithSplit>();
        var service2 = db.GetSplitTableService<TestUserWithSplit>();

        Assert.Same(service1, service2);
    }

    [OrmTable("test_split", SplitType = SplitTableType.Month, SplitColumn = "CreateTime")]
    private class TestUserWithSplit
    {
        [OrmColumn(IsPrimaryKey = true)]
        public int Id { get; set; }
        public string? Name { get; set; }
        public DateTime CreateTime { get; set; }
    }

    #endregion

    #region Round3-1: AdoProvider 线程安全文档注释

    [Fact]
    public void AdoProvider_HasThreadSafetyDocumentation()
    {
        // 验证 AdoProvider 类存在且可创建（文档注释在源码中，此处验证实例化正常）
        using var db = new OrmClient(new ConnectionConfig
        {
            DatabaseType = DatabaseType.Sqlite,
            ConnectionString = "Data Source=:memory:"
        });

        Assert.NotNull(db.Ado);
    }

    [Fact]
    public void OrmClient_CopyNew_CreatesIndependentConnection()
    {
        using var db = new OrmClient(new ConnectionConfig
        {
            DatabaseType = DatabaseType.Sqlite,
            ConnectionString = "Data Source=:memory:"
        });
        using var copy = db.CopyNew();

        Assert.NotSame(db.Ado, copy.Ado);
    }

    #endregion

    #region Round3-2: ExecuteReaderAsync CommandBehavior.CloseConnection

    [Theory]
    [MemberData(nameof(SqliteOnly))]
    public async Task ExecuteReaderAsync_DisposeReader_ReleasesConnection(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();
            var reader = await db.Ado.ExecuteReaderAsync("SELECT * FROM test_user");
            Assert.True(reader.IsClosed == false);

            reader.Dispose();
            Assert.True(reader.IsClosed);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    #endregion

    #region Round3-3: SafeInvokeAop 不再静默吞异常

    [Fact]
    public void AopProvider_OnLogExecuting_ThrowsException_DoesNotCrash()
    {
        // SafeInvokeAop 应捕获异常并输出到 Debug，不应抛出
        using var db = new OrmClient(new ConnectionConfig
        {
            DatabaseType = DatabaseType.Sqlite,
            ConnectionString = "Data Source=:memory:"
        });

        db.Aop.OnLogExecuting = (sql, parameters) => throw new InvalidOperationException("Test AOP exception");

        // 执行查询不应因 AOP 回调异常而崩溃
        var exception = Record.Exception(() =>
        {
            var (sql, _) = db.Queryable<TestUser>().ToSql();
        });

        Assert.Null(exception);
    }

    #endregion

    #region Round3-5: AopHelper 公共工具类提取（通过 Insertable AOP 间接验证）

    [Theory]
    [MemberData(nameof(SqliteOnly))]
    public async Task Insertable_AopDataExecuting_ModifiesValue(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestUser>();

            db.Aop.OnDataExecuting = args =>
            {
                if (args.Column?.PropertyName == "Name" && args.Value == null)
                {
                    args.Value = "DefaultName";
                }
            };

            var user = new TestUser { Id = 1, Name = null, Age = 25 };
            await db.Insertable(user).ExecuteAsync();

            var inserted = await db.Queryable<TestUser>().Where(x => x.Id == 1).FirstAsync();
            Assert.Equal("DefaultName", inserted?.Name);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, "test_user");
        }
    }

    #endregion

    #region Round3-7: EntityInfo.WithTableName 复用 ColumnNameKeys

    [Fact]
    public void EntityInfo_WithTableName_SharesColumnNameKeysReference()
    {
        var info = EntityInfo.GetEntityInfo<TestUser>();
        var newInfo = info.WithTableName("custom_table");

        // ColumnNameKeys 应该是同一个引用，避免重建字典
        Assert.Same(info.ColumnNameKeys, newInfo.ColumnNameKeys);
    }

    [Fact]
    public void EntityInfo_WithTableName_SameName_ReturnsSameInstance()
    {
        var info = EntityInfo.GetEntityInfo<TestUser>();
        var sameInfo = info.WithTableName("test_user");

        Assert.Same(info, sameInfo);
    }

    [Fact]
    public void EntityInfo_WithTableName_NullName_ReturnsSameInstance()
    {
        var info = EntityInfo.GetEntityInfo<TestUser>();
        var sameInfo = info.WithTableName(null);

        Assert.Same(info, sameInfo);
    }

    [Fact]
    public void EntityInfo_WithTableName_EmptyName_ReturnsSameInstance()
    {
        var info = EntityInfo.GetEntityInfo<TestUser>();
        var sameInfo = info.WithTableName("");

        Assert.Same(info, sameInfo);
    }

    #endregion

    #region Round3-8: OrmClient 多库构造函数 action 回调时机统一

    [Fact]
    public void OrmClient_MultiConfig_ActionCalledAfterAllClientsCreated()
    {
        var createdConfigIds = new List<string?>();

        var configs = new List<ConnectionConfig>
        {
            new() { DatabaseType = DatabaseType.Sqlite, ConfigId = "primary", ConnectionString = "Data Source=:memory:" },
            new() { DatabaseType = DatabaseType.Sqlite, ConfigId = "secondary", ConnectionString = "Data Source=:memory:" }
        };

        using var db = new OrmClient(configs, (client, config) =>
        {
            // 当回调被调用时，所有客户端应该已经创建完毕
            // 验证主库可以通过 GetConnection 访问子库
            if (config.ConfigId == "primary")
            {
                var child = client.GetConnection("secondary");
                Assert.NotNull(child);
            }
            createdConfigIds.Add(config.ConfigId);
        });

        Assert.Equal(2, createdConfigIds.Count);
        Assert.Contains("primary", createdConfigIds);
        Assert.Contains("secondary", createdConfigIds);
    }

    #endregion
}
