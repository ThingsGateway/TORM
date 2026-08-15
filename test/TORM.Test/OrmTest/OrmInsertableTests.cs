using Xunit;

using DatabaseType = TORM.DatabaseType;

namespace ThingsGatewayRuntime.Test.OrmTest;

public class OrmInsertableTests : OrmTestBase
{
    #region Insertable - ToSql

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Insertable_ToSqlString_Single(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var user = CreateTestUser();
        var (sql, parameters) = db.Insertable(user).ToSql();
        Assert.Contains("INSERT INTO", sql);
        Assert.Contains(db.DbProvider.QuoteName("test_user"), sql);
        Assert.Contains(db.DbProvider.QuoteName("user_name"), sql);
        Assert.Contains(db.DbProvider.QuoteName("Age"), sql);
        Assert.DoesNotContain("@Id", sql);
        Assert.NotEmpty(parameters);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Insertable_ToSqlString_IgnoresIdentityColumn(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var user = CreateTestUser();
        var (sql, _) = db.Insertable(user).ToSql();
        var insertPart = sql.Contains("RETURNING") ? sql.Substring(0, sql.IndexOf("RETURNING")) : sql;
        Assert.DoesNotContain(db.DbProvider.QuoteName("Id"), insertPart);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Insertable_ToSqlString_IgnoresOrmIgnoreField(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var user = CreateTestUser();
        var (sql, _) = db.Insertable(user).ToSql();
        Assert.DoesNotContain("IgnoredField", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Insertable_InsertColumns(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var user = CreateTestUser();
        var (sql, parameters) = db.Insertable(user)
            .InsertColumns("Name", "Age")
            .ToSql();
        Assert.Contains(db.DbProvider.QuoteName("user_name"), sql);
        Assert.Contains(db.DbProvider.QuoteName("Age"), sql);
        Assert.DoesNotContain(db.DbProvider.QuoteName("Score"), sql);
        Assert.Equal(2, parameters.Count);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Insertable_IgnoreColumns(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var user = CreateTestUser();
        var (sql, _) = db.Insertable(user)
            .IgnoreColumns("Score", "IsActive")
            .ToSql();
        Assert.DoesNotContain(db.DbProvider.QuoteName("Score"), sql);
        Assert.DoesNotContain(db.DbProvider.QuoteName("IsActive"), sql);
        Assert.Contains(db.DbProvider.QuoteName("user_name"), sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Insertable_ToSqlString_MultipleEntities_ShowsFirstEntityParams(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var users = CreateTestUsers();
        var (sql, parameters) = db.InsertableRange(users).ToSql();
        Assert.Contains("INSERT INTO", sql);
        Assert.NotEmpty(parameters);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Insertable_ToSqlString_ParameterValues(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var user = CreateTestUser();
        var (_, parameters) = db.Insertable(user).ToSql();
        var nameParam = parameters.FirstOrDefault(p => p.Key.Contains("user_name"));
        Assert.Equal("Alice", nameParam.Value);
        var ageParam = parameters.FirstOrDefault(p => p.Key.Contains("Age"));
        Assert.Equal(25, ageParam.Value);
    }

    #endregion

    #region Insertable - BatchSize

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Insertable_BatchSize_SplitsIntoChunks(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var users = CreateTestUsers();
        var list = db.InsertableRange(users)
        .BatchSize(2)
        .ToSqlList();
        var (sql, parameters) = list.First();

        Assert.Contains("INSERT INTO", sql);
        Assert.Equal(2, list.Count);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Insertable_BatchSize_GeneratesUniqueParameters(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var users = new List<TestUser>
        {
            new() { Id = 1, Name = "Alice", Age = 25, Score = 90, IsActive = true, CreateTime = DateTime.UtcNow },
            new() { Id = 2, Name = "Bob", Age = 30, Score = 80, IsActive = false, CreateTime = DateTime.UtcNow },
            new() { Id = 3, Name = "Charlie", Age = 35, Score = 70, IsActive = true, CreateTime = DateTime.UtcNow },
        };

        var (sql, parameters) = db.InsertableRange(users)
            .BatchSize(2)
            .ToSql();

        Assert.True(parameters.Count > 0);
        var paramNames = parameters.Keys.ToList();
        Assert.Equal(paramNames.Count, paramNames.Distinct().Count());
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Insertable_BatchSize_LargerThanCount_NoSplit(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var users = CreateTestUsers();
        var (sql, _) = db.InsertableRange(users)
            .BatchSize(100)
            .ToSql();

        Assert.Contains("INSERT INTO", sql);
        var insertCount = sql.Split(["INSERT INTO"], StringSplitOptions.None).Length - 1;
        Assert.Equal(1, insertCount);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Insertable_BatchSize_ZeroOrNegative_IgnoresBatch(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var users = CreateTestUsers();
        var (sql0, _) = db.InsertableRange(users).BatchSize(0).ToSql();
        var (sqlNeg, _) = db.InsertableRange(users).BatchSize(-1).ToSql();

        var insertCount0 = sql0.Split(["INSERT INTO"], StringSplitOptions.None).Length - 1;
        var insertCountNeg = sqlNeg.Split(["INSERT INTO"], StringSplitOptions.None).Length - 1;

        Assert.Equal(1, insertCount0);
        Assert.Equal(1, insertCountNeg);
    }

    #endregion

    #region Insertable - SetUseParameterized

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Insertable_UseParameterizedCommand_True_GeneratesParameters(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var user = CreateTestUser();
        var insertable = db.Insertable(user);
        insertable.SetUseParameterized(true);

        var (sql, parameters) = insertable.ToSql();

        Assert.Contains("INSERT INTO", sql);
        Assert.NotEmpty(parameters);
        Assert.All(parameters, p => Assert.NotNull(p.Key));
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Insertable_UseParameterizedCommand_False_InlineValues(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var user = CreateTestUser();
        user.Name = "TestName";
        var insertable = db.Insertable(user);
        insertable.SetUseParameterized(false);
        var data = insertable.ToSql();
        var (sql, parameters) = insertable.ToSqlString(data.Sql, data.Parameters);

        Assert.Contains("INSERT INTO", sql);
        Assert.Contains("'TestName'", sql);
        Assert.Empty(parameters);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Insertable_UseParameterizedCommand_Default_IsTrue(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var user = CreateTestUser();
        var insertable = db.Insertable(user);

        var (sql, parameters) = insertable.ToSql();

        Assert.NotEmpty(parameters);
    }

    #endregion

    #region Insertable - ToSqlList

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Insertable_ToSqlList_SingleEntity_ReturnsOneItem(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var user = CreateTestUser();
        var list = db.Insertable(user).ToSqlList();

        Assert.Single(list);
        var (sql, parameters) = list[0];
        Assert.Contains("INSERT INTO", sql);
        Assert.NotEmpty(parameters);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Insertable_ToSqlList_EmptyList_ReturnsEmpty(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var list = db.InsertableRange(Array.Empty<TestUser>()).ToSqlList();

        Assert.Empty(list);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Insertable_ToSqlList_MultipleEntities_NoBatch_ReturnsOneItem(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var users = CreateTestUsers();
        var list = db.InsertableRange(users).ToSqlList();

        Assert.Single(list);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Insertable_ToSqlList_BatchSize_CorrectSplit(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var users = new List<TestUser>
        {
            new() { Id = 1, Name = "User1", Age = 20, Score = 80, IsActive = true, CreateTime = DateTime.UtcNow },
            new() { Id = 2, Name = "User2", Age = 21, Score = 81, IsActive = true, CreateTime = DateTime.UtcNow },
            new() { Id = 3, Name = "User3", Age = 22, Score = 82, IsActive = true, CreateTime = DateTime.UtcNow },
            new() { Id = 4, Name = "User4", Age = 23, Score = 83, IsActive = true, CreateTime = DateTime.UtcNow },
            new() { Id = 5, Name = "User5", Age = 24, Score = 84, IsActive = true, CreateTime = DateTime.UtcNow },
        };

        var list = db.InsertableRange(users).BatchSize(2).ToSqlList();

        Assert.Equal(3, list.Count);
        Assert.True(list[0].Parameters.Count > 0);
        Assert.True(list[1].Parameters.Count > 0);
        Assert.True(list[2].Parameters.Count > 0);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Insertable_ToSqlList_LastBatch_HasCorrectCount(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var users = new List<TestUser>
        {
            new() { Id = 1, Name = "User1", Age = 20, Score = 80, IsActive = true, CreateTime = DateTime.UtcNow },
            new() { Id = 2, Name = "User2", Age = 21, Score = 81, IsActive = true, CreateTime = DateTime.UtcNow },
            new() { Id = 3, Name = "User3", Age = 22, Score = 82, IsActive = true, CreateTime = DateTime.UtcNow },
        };

        var list = db.InsertableRange(users).BatchSize(2).ToSqlList();

        Assert.Equal(2, list.Count);
        Assert.Equal(2, list[0].Parameters.Count(p => p.Key.Contains("user_name")));
        Assert.Single(list[1].Parameters, p => p.Key.Contains("user_name"));
    }

    #endregion

    #region Insertable - Edge Cases

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Insertable_NullStringValue_HandledCorrectly(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var user = CreateTestUser();
        user.Name = null;
        var (sql, parameters) = db.Insertable(user).ToSql();

        Assert.Contains("INSERT INTO", sql);
        var nameParam = parameters.FirstOrDefault(p => p.Key.Contains("user_name"));
        Assert.True(nameParam.Value is null or DBNull);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Insertable_NullNullableField_HandledCorrectly(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var user = CreateTestUser();
        user.NullableAge = null;
        var (sql, parameters) = db.Insertable(user).ToSql();

        Assert.Contains("INSERT INTO", sql);
        var nullableParam = parameters.FirstOrDefault(p => p.Key.Contains("NullableAge"));
        Assert.True(nullableParam.Value is null or DBNull);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Insertable_WithAs_UsesCustomTableName(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var user = CreateTestUser();
        var (sql, _) = db.Insertable(user).As("custom_table").ToSql();

        Assert.Contains(db.DbProvider.QuoteName("custom_table"), sql);
        Assert.DoesNotContain(db.DbProvider.QuoteName("test_user"), sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Insertable_InsertColumns_EmptyArray_NoColumnsInserted(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var user = CreateTestUser();
        var (sql, parameters) = db.Insertable(user).InsertColumns().ToSql();

        Assert.Contains("INSERT INTO", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Insertable_IgnoreColumns_AllColumns_IgnoresAll(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var user = CreateTestUser();
        var (sql, _) = db.Insertable(user)
            .IgnoreColumns("Name", "Age", "Score", "IsActive", "CreateTime", "NullableAge", "Status")
            .ToSql();

        Assert.Contains("INSERT INTO", sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Insertable_SpecialCharactersInValue_EscapedCorrectly(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var user = CreateTestUser();
        user.Name = "Test'Name\"With\\Special";
        var insertable = db.Insertable(user);
        insertable.SetUseParameterized(true);

        var (sql, parameters) = insertable.ToSql();

        Assert.Contains("INSERT INTO", sql);
        var nameParam = parameters.FirstOrDefault(p => p.Key.Contains("user_name"));
        Assert.Equal("Test'Name\"With\\Special", nameParam.Value);
    }

    #endregion

    #region Insertable - ExecuteReturnIdentityAsync Edge Cases

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Insertable_ExecuteReturnIdentityAsync_SingleEntity_ToSql(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var user = CreateTestUser();
        var insertable = db.Insertable(user);
        var sqlList = insertable.ToSqlList();

        Assert.Single(sqlList);
        var (sql, _) = sqlList[0];
        Assert.Contains("INSERT INTO", sql);
    }

    #endregion

    #region Insertable - Composite Primary Key

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Insertable_CompositePK_IncludesAllPKColumns(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var order = new TestOrder { OrderId = 1, ProductId = 100, OrderName = "Test", Amount = 9.99m };
        var (sql, parameters) = db.Insertable(order).ToSql();

        Assert.Contains(db.DbProvider.QuoteName("OrderId"), sql);
        Assert.Contains(db.DbProvider.QuoteName("ProductId"), sql);
        Assert.Contains(db.DbProvider.QuoteName("OrderName"), sql);
        Assert.Contains(db.DbProvider.QuoteName("Amount"), sql);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Insertable_CompositePK_NoIdentity(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var order = new TestOrder { OrderId = 1, ProductId = 100, OrderName = "Test", Amount = 9.99m };
        var (sql, _) = db.Insertable(order).ToSql();

        var valuesPart = sql.Substring(sql.IndexOf("VALUES"));
        Assert.Contains(db.DbProvider.ParameterPrefix + "OrderId", valuesPart);
        Assert.Contains(db.DbProvider.ParameterPrefix + "ProductId", valuesPart);
    }

    #endregion

    #region Insertable - DateTime Handling

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Insertable_DateTimeValue_HandledCorrectly(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var user = CreateTestUser();
        user.CreateTime = new DateTime(2024, 6, 15, 10, 30, 45);
        var (sql, parameters) = db.Insertable(user).ToSql();

        Assert.Contains("INSERT INTO", sql);
        var createTimeParam = parameters.FirstOrDefault(p => p.Key.Contains("CreateTime"));
        Assert.NotNull(createTimeParam.Value);
    }

    #endregion

    #region Insertable - Enum Handling

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Insertable_EnumValue_EnumAsStringFalse_StoresInt(DatabaseType dbType)
    {
        using var db = new OrmClient(new ConnectionConfig { DatabaseType = dbType, EnumAsString = false });
        var user = CreateTestUser();
        user.Status = TestStatus.Deleted;
        var result = db.Insertable(user).ToSql();
        var statusParam = result.Parameters.FirstOrDefault(p => p.Key.Contains("Status"));
        Assert.Equal(2, statusParam.Value);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Insertable_EnumValue_EnumAsStringTrue_StoresString(DatabaseType dbType)
    {
        using var db = new OrmClient(new ConnectionConfig { DatabaseType = dbType, EnumAsString = true });
        var user = CreateTestUser();
        user.Status = TestStatus.Deleted;
        var result = db.Insertable(user).ToSql();
        var statusParam = result.Parameters.FirstOrDefault(p => p.Key.Contains("Status"));
        Assert.Equal("Deleted", statusParam.Value);
    }

    #endregion

    #region Insertable - Large Batch

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Insertable_LargeBatch_GeneratesCorrectSql(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var users = new List<TestUser>();
        for (int i = 0; i < 100; i++)
        {
            users.Add(new TestUser
            {
                Id = i + 1,
                Name = $"User{i}",
                Age = 20 + i,
                Score = 80 + i,
                IsActive = true,
                CreateTime = DateTime.UtcNow,
                Status = TestStatus.Active
            });
        }

        var list = db.InsertableRange(users).BatchSize(30).ToSqlList();

        Assert.Equal(4, list.Count);
    }

    #endregion
}
