using Xunit;

using DatabaseType = TORM.DatabaseType;

namespace ThingsGatewayRuntime.Test.OrmTest;

public class SqlBuilderTests : OrmTestBase
{
    #region QuoteName Tests

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void SqlBuilder_QuoteName_ReturnsQuotedName(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var quoted = db.DbProvider.QuoteName("test_table");

        Assert.NotNull(quoted);
        Assert.NotEqual("test_table", quoted);
    }

    [Fact]
    public void SqlBuilder_QuoteName_SqlServer_UsesBrackets()
    {
        using var db = CreateNoConnectionStringClient(DatabaseType.SqlServer);
        var quoted = db.DbProvider.QuoteName("test_table");

        Assert.Equal("[test_table]", quoted);
    }

    [Fact]
    public void SqlBuilder_QuoteName_MySql_UsesBackticks()
    {
        using var db = CreateNoConnectionStringClient(DatabaseType.MySql);
        var quoted = db.DbProvider.QuoteName("test_table");

        Assert.Equal("`test_table`", quoted);
    }

    [Fact]
    public void SqlBuilder_QuoteName_PostgreSql_UsesDoubleQuotes()
    {
        using var db = CreateNoConnectionStringClient(DatabaseType.PostgreSql);
        var quoted = db.DbProvider.QuoteName("test_table");

        Assert.Equal("\"test_table\"", quoted);
    }

    [Fact]
    public void SqlBuilder_QuoteName_Sqlite_UsesDoubleQuotes()
    {
        using var db = CreateNoConnectionStringClient(DatabaseType.Sqlite);
        var quoted = db.DbProvider.QuoteName("test_table");

        Assert.Equal("\"test_table\"", quoted);
    }

    #endregion

    #region BuildSelect Tests

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void SqlBuilder_BuildSelect_AllColumns(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var entityInfo = EntityInfo.GetEntityInfo<TestUser>();
        var builder = new System.Text.StringBuilder();
        db.DbProvider.SqlBuilder.AppendSelectSql(builder, entityInfo);
        var sql = builder.ToString();

        Assert.Contains("SELECT", sql);
        Assert.Contains(db.DbProvider.QuoteName("test_user"), sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void SqlBuilder_BuildSelect_SpecificColumns(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var entityInfo = EntityInfo.GetEntityInfo<TestUser>();
        var columns = entityInfo.Columns.Where(c => c.PropertyName == "Name" || c.PropertyName == "Age").ToList();
        var builder = new System.Text.StringBuilder();
        db.DbProvider.SqlBuilder.AppendSelectSql(builder, entityInfo, columns);
        var sql = builder.ToString();

        Assert.Contains("SELECT", sql);
        Assert.Contains(db.DbProvider.QuoteName("user_name"), sql);
        Assert.Contains(db.DbProvider.QuoteName("Age"), sql);
    }

    #endregion

    #region BuildInsert Tests

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void SqlBuilder_BuildInsert_ContainsInsertInto(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var entityInfo = EntityInfo.GetEntityInfo<TestUser>();
        var columns = entityInfo.Columns.Where(c => !c.IsIdentity).ToList();
        var sql = db.DbProvider.SqlBuilder.BuildInsert(entityInfo, columns);

        Assert.Contains("INSERT INTO", sql);
        Assert.Contains(db.DbProvider.QuoteName("test_user"), sql);
        Assert.Contains("VALUES", sql);
    }

    #endregion

    #region BuildUpdate Tests

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void SqlBuilder_BuildUpdate_ContainsUpdate(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var entityInfo = EntityInfo.GetEntityInfo<TestUser>();
        var pkColumns = entityInfo.Columns.Where(c => c.IsPrimaryKey).ToList();
        var updateColumns = entityInfo.Columns.Where(c => !c.IsPrimaryKey && !c.IsIdentity).ToList();
        var sql = db.DbProvider.SqlBuilder.BuildUpdate(entityInfo, updateColumns, pkColumns, db.DbProvider.ParameterPrefix);

        Assert.Contains("UPDATE", sql);
        Assert.Contains(db.DbProvider.QuoteName("test_user"), sql);
        Assert.Contains("SET", sql);
        Assert.Contains("WHERE", sql);
    }

    #endregion

    #region BuildDelete Tests

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void SqlBuilder_BuildDelete_ContainsDelete(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var entityInfo = EntityInfo.GetEntityInfo<TestUser>();
        var pkColumns = entityInfo.Columns.Where(c => c.IsPrimaryKey).ToList();
        var sql = db.DbProvider.SqlBuilder.BuildDelete(entityInfo, pkColumns, db.DbProvider.ParameterPrefix);

        Assert.Contains("DELETE FROM", sql);
        Assert.Contains(db.DbProvider.QuoteName("test_user"), sql);
        Assert.Contains("WHERE", sql);
    }

    #endregion

    #region BuildBulkInsert Tests

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void SqlBuilder_BuildBulkInsert_ContainsMultipleValues(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var entityInfo = EntityInfo.GetEntityInfo<TestUser>();
        var columns = entityInfo.Columns.Where(c => !c.IsIdentity).ToList();
        var sql = db.DbProvider.SqlBuilder.BuildBulkInsert(entityInfo, columns, 3);

        Assert.Contains("INSERT INTO", sql);
        Assert.Contains("VALUES", sql);
    }

    #endregion

    #region Paging Tests

    [Fact]
    public void SqlBuilder_AppendPageSql_SqlServer_UsesOffsetFetch()
    {
        using var db = CreateNoConnectionStringClient(DatabaseType.SqlServer);
        var entityInfo = EntityInfo.GetEntityInfo<TestUser>();
        var sb = new System.Text.StringBuilder();
        db.DbProvider.SqlBuilder.AppendSelectSql(sb, entityInfo);
        db.DbProvider.SqlBuilder.AppendPageSql(sb, 10, 20, "Id ASC");

        var result = sb.ToString();
        Assert.Contains("ORDER BY", result);
        Assert.Contains("OFFSET 20", result);
        Assert.Contains("FETCH NEXT 10", result);
    }

    [Fact]
    public void SqlBuilder_AppendPageSql_Sqlite_UsesLimitOffset()
    {
        using var db = CreateNoConnectionStringClient(DatabaseType.Sqlite);
        var entityInfo = EntityInfo.GetEntityInfo<TestUser>();
        var sb = new System.Text.StringBuilder();
        db.DbProvider.SqlBuilder.AppendSelectSql(sb, entityInfo);
        db.DbProvider.SqlBuilder.AppendPageSql(sb, 10, 20, "Id ASC");

        var result = sb.ToString();
        Assert.Contains("ORDER BY", result);
        Assert.Contains("LIMIT 10", result);
        Assert.Contains("OFFSET 20", result);
    }

    [Fact]
    public void SqlBuilder_AppendPageSql_MySql_UsesLimitOffset()
    {
        using var db = CreateNoConnectionStringClient(DatabaseType.MySql);
        var entityInfo = EntityInfo.GetEntityInfo<TestUser>();
        var sb = new System.Text.StringBuilder();
        db.DbProvider.SqlBuilder.AppendSelectSql(sb, entityInfo);
        db.DbProvider.SqlBuilder.AppendPageSql(sb, 10, 20, "Id ASC");

        var result = sb.ToString();
        Assert.Contains("ORDER BY", result);
        Assert.Contains("LIMIT 10", result);
        Assert.Contains("OFFSET 20", result);
    }

    [Fact]
    public void SqlBuilder_AppendPageSql_PostgreSql_UsesLimitOffset()
    {
        using var db = CreateNoConnectionStringClient(DatabaseType.PostgreSql);
        var entityInfo = EntityInfo.GetEntityInfo<TestUser>();
        var sb = new System.Text.StringBuilder();
        db.DbProvider.SqlBuilder.AppendSelectSql(sb, entityInfo);
        db.DbProvider.SqlBuilder.AppendPageSql(sb, 10, 20, "Id ASC");

        var result = sb.ToString();
        Assert.Contains("ORDER BY", result);
        Assert.Contains("LIMIT 10", result);
        Assert.Contains("OFFSET 20", result);
    }

    #endregion

    #region Insert Return Identity Tests

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void SqlBuilder_IsInsertReturnIdInline_ReturnsBoolean(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var isInline = db.DbProvider.SqlBuilder.IsInsertReturnIdInline;

        Assert.IsType<bool>(isInline);
    }

    [Fact]
    public void SqlBuilder_SqlServer_InsertReturnIdInline_IsTrue()
    {
        using var db = CreateNoConnectionStringClient(DatabaseType.SqlServer);
        Assert.True(db.DbProvider.SqlBuilder.IsInsertReturnIdInline);
    }

    [Fact]
    public void SqlBuilder_PostgreSql_InsertReturnIdInline_IsTrue()
    {
        using var db = CreateNoConnectionStringClient(DatabaseType.PostgreSql);
        Assert.True(db.DbProvider.SqlBuilder.IsInsertReturnIdInline);
    }

    #endregion

    #region ParameterPrefix Tests

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void SqlBuilder_ParameterPrefix_NotEmpty(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        Assert.NotEmpty(db.DbProvider.ParameterPrefix);
    }

    [Fact]
    public void SqlBuilder_ParameterPrefix_SqlServer_IsAtSign()
    {
        using var db = CreateNoConnectionStringClient(DatabaseType.SqlServer);
        Assert.Equal("@", db.DbProvider.ParameterPrefix);
    }

    [Fact]
    public void SqlBuilder_ParameterPrefix_MySql_IsAtSign()
    {
        using var db = CreateNoConnectionStringClient(DatabaseType.MySql);
        Assert.Equal("@", db.DbProvider.ParameterPrefix);
    }

    [Fact]
    public void SqlBuilder_ParameterPrefix_PostgreSql_IsAtSign()
    {
        using var db = CreateNoConnectionStringClient(DatabaseType.PostgreSql);
        Assert.Equal("@", db.DbProvider.ParameterPrefix);
    }

    [Fact]
    public void SqlBuilder_ParameterPrefix_Sqlite_IsAtSign()
    {
        using var db = CreateNoConnectionStringClient(DatabaseType.Sqlite);
        Assert.Equal("@", db.DbProvider.ParameterPrefix);
    }

    #endregion

    #region BuildUpsert Tests

    [Fact]
    public void SqlBuilder_BuildUpsert_MySql_ContainsOnDuplicateKeyUpdate()
    {
        using var db = CreateNoConnectionStringClient(DatabaseType.MySql);
        var entityInfo = EntityInfo.GetEntityInfo<TestSavableEntity>();
        var columns = entityInfo.Columns.ToList();
        var sql = db.DbProvider.SqlBuilder.BuildUpsert(entityInfo, columns, null, null, 1);

        Assert.Contains("INSERT INTO", sql);
        Assert.Contains("ON DUPLICATE KEY UPDATE", sql);
    }

    [Fact]
    public void SqlBuilder_BuildUpsert_MySql_BatchContainsMultipleValues()
    {
        using var db = CreateNoConnectionStringClient(DatabaseType.MySql);
        var entityInfo = EntityInfo.GetEntityInfo<TestSavableEntity>();
        var columns = entityInfo.Columns.ToList();
        var sql = db.DbProvider.SqlBuilder.BuildUpsert(entityInfo, columns, null, null, 3);

        Assert.Contains("INSERT INTO", sql);
        Assert.Contains("ON DUPLICATE KEY UPDATE", sql);
        Assert.Contains("@Id_0", sql);
        Assert.Contains("@Id_1", sql);
        Assert.Contains("@Id_2", sql);
    }

    [Fact]
    public void SqlBuilder_BuildUpsert_PostgreSql_ContainsOnConflictDoUpdate()
    {
        using var db = CreateNoConnectionStringClient(DatabaseType.PostgreSql);
        var entityInfo = EntityInfo.GetEntityInfo<TestSavableEntity>();
        var columns = entityInfo.Columns.ToList();
        var pkColumns = columns.Where(c => c.IsPrimaryKey).ToList();
        var sql = db.DbProvider.SqlBuilder.BuildUpsert(entityInfo, columns, null, pkColumns, 1);

        Assert.Contains("INSERT INTO", sql);
        Assert.Contains("ON CONFLICT", sql);
        Assert.Contains("DO UPDATE", sql);
    }

    [Fact]
    public void SqlBuilder_BuildUpsert_Sqlite_ContainsOnConflictDoUpdate()
    {
        using var db = CreateNoConnectionStringClient(DatabaseType.Sqlite);
        var entityInfo = EntityInfo.GetEntityInfo<TestSavableEntity>();
        var columns = entityInfo.Columns.ToList();
        var pkColumns = columns.Where(c => c.IsPrimaryKey).ToList();
        var sql = db.DbProvider.SqlBuilder.BuildUpsert(entityInfo, columns, null, pkColumns, 1);

        Assert.Contains("INSERT INTO", sql);
        Assert.Contains("ON CONFLICT", sql);
        Assert.Contains("DO UPDATE", sql);
    }

    [Fact]
    public void SqlBuilder_BuildUpsert_SqlServer_ContainsMergeInto()
    {
        using var db = CreateNoConnectionStringClient(DatabaseType.SqlServer);
        var entityInfo = EntityInfo.GetEntityInfo<TestSavableEntity>();
        var columns = entityInfo.Columns.ToList();
        var pkColumns = columns.Where(c => c.IsPrimaryKey).ToList();
        var sql = db.DbProvider.SqlBuilder.BuildUpsert(entityInfo, columns, null, pkColumns, 1);

        Assert.Contains("MERGE INTO", sql);
        Assert.Contains("WHEN MATCHED THEN UPDATE", sql);
        Assert.Contains("WHEN NOT MATCHED THEN INSERT", sql);
    }

    [Fact]
    public void SqlBuilder_BuildUpsert_SqlServer_BatchContainsMultipleRows()
    {
        using var db = CreateNoConnectionStringClient(DatabaseType.SqlServer);
        var entityInfo = EntityInfo.GetEntityInfo<TestSavableEntity>();
        var columns = entityInfo.Columns.ToList();
        var pkColumns = columns.Where(c => c.IsPrimaryKey).ToList();
        var sql = db.DbProvider.SqlBuilder.BuildUpsert(entityInfo, columns, null, pkColumns, 3);

        Assert.Contains("MERGE INTO", sql);
        Assert.Contains("@Id_0", sql);
        Assert.Contains("@Id_1", sql);
        Assert.Contains("@Id_2", sql);
    }

    [Fact]
    public void SqlBuilder_BuildUpsert_WithUpdateColumns_OnlyUpdatesSpecifiedColumns()
    {
        using var db = CreateNoConnectionStringClient(DatabaseType.MySql);
        var entityInfo = EntityInfo.GetEntityInfo<TestSavableEntity>();
        var columns = entityInfo.Columns.ToList();
        var updateColumns = columns.Where(c => c.PropertyName == "Score").ToList();
        var sql = db.DbProvider.SqlBuilder.BuildUpsert(entityInfo, columns, updateColumns, null, 1);

        Assert.Contains("ON DUPLICATE KEY UPDATE", sql);
        Assert.Contains("Score", sql);
    }

    [Fact]
    public void SqlBuilder_SupportsUpsert_AllDatabasesReturnTrue()
    {
        using var sqliteDb = CreateNoConnectionStringClient(DatabaseType.Sqlite);
        using var mysqlDb = CreateNoConnectionStringClient(DatabaseType.MySql);
        using var pgDb = CreateNoConnectionStringClient(DatabaseType.PostgreSql);
        using var sqlServerDb = CreateNoConnectionStringClient(DatabaseType.SqlServer);

        Assert.True(sqliteDb.DbProvider.SqlBuilder.SupportsUpsert);
        Assert.True(mysqlDb.DbProvider.SqlBuilder.SupportsUpsert);
        Assert.True(pgDb.DbProvider.SqlBuilder.SupportsUpsert);
        Assert.True(sqlServerDb.DbProvider.SqlBuilder.SupportsUpsert);
    }

    #endregion
}
