using Xunit;

using DatabaseType = TORM.DatabaseType;

namespace ThingsGatewayRuntime.Test.OrmTest;

public class CodeFirstTests : OrmTestBase
{
    #region Test Models

    [OrmTable(TableName = "cf_user")]
    public class CfUser
    {
        [OrmColumn(IsPrimaryKey = true, IsIdentity = true)]
        public long Id { get; set; }

        [OrmColumn(ColumnName = "user_name")]
        public string? Name { get; set; }

        public int Age { get; set; }

        public double Score { get; set; }

        public bool IsActive { get; set; }

        public DateTime CreateTime { get; set; }

        public int? NullableAge { get; set; }

        [OrmIgnore]
        public string? IgnoredField { get; set; }
    }

    [OrmTable(TableName = "cf_order")]
    public class CfOrder
    {
        [OrmColumn(IsPrimaryKey = true)]
        public int OrderId { get; set; }

        [OrmColumn(IsPrimaryKey = true)]
        public int ProductId { get; set; }

        public string? OrderName { get; set; }

        public decimal Amount { get; set; }
    }

    [OrmTable(TableName = "cf_user")]
    public class CfUserV2
    {
        [OrmColumn(IsPrimaryKey = true, IsIdentity = true)]
        public long Id { get; set; }

        [OrmColumn(ColumnName = "user_name")]
        public string? Name { get; set; }

        public int Age { get; set; }

        public double Score { get; set; }

        public bool IsActive { get; set; }

        public DateTime CreateTime { get; set; }

        public int? NullableAge { get; set; }

        public string? Email { get; set; }

        [OrmIgnore]
        public string? IgnoredField { get; set; }
    }

    [OrmTable(TableName = "cf_custom_type")]
    public class CfCustomType
    {
        [OrmColumn(IsPrimaryKey = true)]
        public int Id { get; set; }

        [OrmColumn(ColumnDataType = "TEXT")]
        public string? Remark { get; set; }
    }

    [OrmTable(TableName = "cf_string_length")]
    public class CfStringLengthTest
    {
        [OrmColumn(IsPrimaryKey = true)]
        public int Id { get; set; }

        [OrmColumn(Length = 50)]
        public string? ShortString { get; set; }

        [OrmColumn(Length = 200)]
        public string? MediumString { get; set; }

        [OrmColumn(Length = 1000)]
        public string? LongString { get; set; }

        public string? DefaultString { get; set; }
    }

    [OrmTable(TableName = "cf_ignore_test")]
    public class CfIgnoreTest
    {
        [OrmColumn(IsPrimaryKey = true, IsIdentity = true)]
        public int Id { get; set; }

        public string? Name { get; set; }

        [OrmColumn(IsOnlyIgnoreInsert = true, IsNullable = NullableState.Nullable)]
        public DateTime? CreateTime { get; set; }

        [OrmColumn(IsOnlyIgnoreUpdate = true, IsNullable = NullableState.Nullable)]
        public DateTime? UpdateTime { get; set; }

        public string? Description { get; set; }
    }

    [OrmTable(TableName = "cf_index_test")]
    [OrmIndex("IX_cf_index_test_Name", nameof(Name), OrderByType.Asc)]
    [OrmIndex("IX_cf_index_test_Code_Unique", nameof(Code), OrderByType.Asc, true)]
    [OrmIndex("IX_cf_index_test_Name_Description", nameof(Name), OrderByType.Asc, nameof(Description), OrderByType.Asc)]
    [OrmIndex("IX_cf_index_test_Code_Desc_Name_Asc", nameof(Code), OrderByType.Desc, nameof(Name), OrderByType.Asc)]
    [OrmIndex("IX_cf_index_test_Email_Unique", nameof(Email), OrderByType.Asc, true)]
    [OrmIndex("IX_cf_index_test_Phone_Desc", nameof(Phone), OrderByType.Desc)]
    public class CfIndexTest
    {
        [OrmColumn(IsPrimaryKey = true, IsIdentity = true)]
        public int Id { get; set; }

        [OrmColumn(Length = 100)]
        public string? Name { get; set; }

        [OrmColumn(Length = 100)]
        public string? Code { get; set; }

        [OrmColumn(Length = 200)]
        public string? Description { get; set; }

        [OrmColumn(Length = 100)]
        public string? Email { get; set; }

        [OrmColumn(Length = 50)]
        public string? Phone { get; set; }
    }

    #endregion

    #region InitDatabaseAsync

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task CodeFirst_InitDatabaseAsync_NoError(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitDatabaseAsync();
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    #endregion

    #region TableExistsAsync

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task CodeFirst_TableExistsAsync_BeforeInit_ReturnsFalse(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            var exists = await db.CodeFirst!.TableExistsAsync<CfUser>();
            Assert.False(exists);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task CodeFirst_TableExistsAsync_AfterInit_ReturnsTrue(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<CfUser>();
            var exists = await db.CodeFirst!.TableExistsAsync<CfUser>();
            Assert.True(exists);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    #endregion

    #region InitTableAsync - 建表

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task CodeFirst_InitTableAsync_CreatesTable(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<CfUser>();
            Assert.True(await db.CodeFirst!.TableExistsAsync<CfUser>());
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task CodeFirst_InitTableAsync_CompositePK_CreatesTable(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<CfOrder>();
            Assert.True(await db.CodeFirst!.TableExistsAsync<CfOrder>());
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task CodeFirst_InitTableAsync_CalledTwice_NoError(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<CfUser>();
            await db.CodeFirst!.InitTableAsync<CfUser>();
            Assert.True(await db.CodeFirst!.TableExistsAsync<CfUser>());
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task CodeFirst_InitTableAsync_CustomColumnDataType(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<CfCustomType>();
            Assert.True(await db.CodeFirst!.TableExistsAsync<CfCustomType>());

            var columns = await db.DbMaintenance!.GetColumnInfosAsync("cf_custom_type");
            var remarkCol = columns.FirstOrDefault(c => string.Equals(c.ColumnName, "Remark", StringComparison.OrdinalIgnoreCase));
            Assert.NotNull(remarkCol);
            Assert.Equal("TEXT", remarkCol.DbTypeName, ignoreCase: true);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task CodeFirst_InitTableAsync_StringLength(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.DbMaintenance.DropTableAsync<CfStringLengthTest>();
            await db.CodeFirst!.InitTableAsync<CfStringLengthTest>();
            Assert.True(await db.CodeFirst!.TableExistsAsync<CfStringLengthTest>());

            var testData = new CfStringLengthTest
            {
                ShortString = "Short",
                MediumString = "Medium length string for testing",
                LongString = new string('x', 500),
                DefaultString = "Default"
            };

            var rows = await db.Insertable(testData).ExecuteAsync();
            Assert.Equal(1, rows);

            var list = await db.Queryable<CfStringLengthTest>().ToListAsync();
            Assert.Single(list);
            var result = list[0];
            Assert.Equal("Short", result.ShortString);
            Assert.Equal("Medium length string for testing", result.MediumString);
            Assert.Equal(new string('x', 500), result.LongString);
            Assert.Equal("Default", result.DefaultString);

            var columns = await db.DbMaintenance!.GetColumnInfosAsync("cf_string_length");
            Assert.NotEmpty(columns);

            var entityInfo = EntityInfo.GetEntityInfo<CfStringLengthTest>();
            var shortStringEntityCol = entityInfo.Columns.First(c => c.ColumnName == "ShortString");
            var mediumStringEntityCol = entityInfo.Columns.First(c => c.ColumnName == "MediumString");
            var longStringEntityCol = entityInfo.Columns.First(c => c.ColumnName == "LongString");
            var defaultStringEntityCol = entityInfo.Columns.First(c => c.ColumnName == "DefaultString");

            Assert.Equal(50, shortStringEntityCol.Length);
            Assert.Equal(200, mediumStringEntityCol.Length);
            Assert.Equal(1000, longStringEntityCol.Length);
            Assert.Equal(0, defaultStringEntityCol.Length);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task CodeFirst_InitTableAsync_IgnoreInsertUpdate(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.DbMaintenance.DropTableAsync<CfIgnoreTest>();
            await db.CodeFirst!.InitTableAsync<CfIgnoreTest>();
            Assert.True(await db.CodeFirst!.TableExistsAsync<CfIgnoreTest>());

            var entityInfo = EntityInfo.GetEntityInfo<CfIgnoreTest>();
            var createTimeCol = entityInfo.Columns.First(c => c.ColumnName == "CreateTime");
            var updateTimeCol = entityInfo.Columns.First(c => c.ColumnName == "UpdateTime");
            var nameCol = entityInfo.Columns.First(c => c.ColumnName == "Name");

            Assert.True(createTimeCol.IsOnlyIgnoreInsert);
            Assert.False(createTimeCol.IsOnlyIgnoreUpdate);
            Assert.False(updateTimeCol.IsOnlyIgnoreInsert);
            Assert.True(updateTimeCol.IsOnlyIgnoreUpdate);
            Assert.False(nameCol.IsOnlyIgnoreInsert);
            Assert.False(nameCol.IsOnlyIgnoreUpdate);

            var insertTime = new DateTime(2024, 1, 1, 10, 0, 0);
            var entity = new CfIgnoreTest
            {
                Name = "Test",
                CreateTime = insertTime,
                UpdateTime = insertTime,
                Description = "Initial"
            };

            await db.Insertable(entity).ExecuteAsync();

            var insertedList = await db.Queryable<CfIgnoreTest>().ToListAsync();
            Assert.Single(insertedList);
            var inserted = insertedList[0];
            Assert.NotNull(inserted);
            Assert.Equal("Test", inserted.Name);
            Assert.Equal("Initial", inserted.Description);
            Assert.Null(inserted.CreateTime);
            Assert.Equal(insertTime, inserted.UpdateTime);

            var updateTime = new DateTime(2024, 6, 15, 12, 0, 0);
            inserted.Name = "Updated";
            inserted.UpdateTime = updateTime;
            inserted.Description = "UpdatedDesc";

            await db.Updatable(inserted).ExecuteAsync();

            var updatedList = await db.Queryable<CfIgnoreTest>().ToListAsync();
            Assert.Single(updatedList);
            var updated = updatedList[0];
            Assert.NotNull(updated);
            Assert.Equal("Updated", updated.Name);
            Assert.Equal("UpdatedDesc", updated.Description);
            Assert.Equal(insertTime, updated.UpdateTime);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task CodeFirst_InitTableAsync_CreateIndexes(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.DbMaintenance.DropTableAsync<CfIndexTest>();
            var entityInfo = EntityInfo.GetEntityInfo<CfIndexTest>();
            Assert.Equal(6, entityInfo.Indexes.Count);

            await db.CodeFirst!.InitTableAsync<CfIndexTest>();
            Assert.True(await db.CodeFirst!.TableExistsAsync<CfIndexTest>());

            var indexNames = entityInfo.Indexes.Select(i => i.Name).ToList();
            Assert.Contains("IX_cf_index_test_Name", indexNames);
            Assert.Contains("IX_cf_index_test_Code_Unique", indexNames);
            Assert.Contains("IX_cf_index_test_Name_Description", indexNames);
            Assert.Contains("IX_cf_index_test_Email_Unique", indexNames);
            Assert.Contains("IX_cf_index_test_Phone_Desc", indexNames);
            Assert.Contains("IX_cf_index_test_Code_Desc_Name_Asc", indexNames);

            var codeIndex = entityInfo.Indexes.First(i => i.Name == "IX_cf_index_test_Code_Unique");
            Assert.True(codeIndex.IsUnique);
            Assert.Single(codeIndex.Columns);
            Assert.Equal("Code", codeIndex.Columns[0]);

            var emailIndex = entityInfo.Indexes.First(i => i.Name == "IX_cf_index_test_Email_Unique");
            Assert.True(emailIndex.IsUnique);
            Assert.Single(emailIndex.Columns);
            Assert.Equal("Email", emailIndex.Columns[0]);

            var nameDescIndex = entityInfo.Indexes.First(i => i.Name == "IX_cf_index_test_Name_Description");
            Assert.False(nameDescIndex.IsUnique);
            Assert.Equal(2, nameDescIndex.Columns.Count);
            Assert.Equal("Name", nameDescIndex.Columns[0]);
            Assert.Equal("Description", nameDescIndex.Columns[1]);

            var codeDescNameAscIndex = entityInfo.Indexes.First(i => i.Name == "IX_cf_index_test_Code_Desc_Name_Asc");
            Assert.False(codeDescNameAscIndex.IsUnique);
            Assert.Equal(2, codeDescNameAscIndex.Columns.Count);
            Assert.Equal("Code", codeDescNameAscIndex.Columns[0]);
            Assert.Equal("Name", codeDescNameAscIndex.Columns[1]);
            Assert.Equal(OrderByType.Desc, codeDescNameAscIndex.OrderByTypes[0]);
            Assert.Equal(OrderByType.Asc, codeDescNameAscIndex.OrderByTypes[1]);

            var phoneIndex = entityInfo.Indexes.First(i => i.Name == "IX_cf_index_test_Phone_Desc");
            Assert.False(phoneIndex.IsUnique);
            Assert.Single(phoneIndex.Columns);
            Assert.Equal("Phone", phoneIndex.Columns[0]);
            Assert.Equal(OrderByType.Desc, phoneIndex.OrderByTypes[0]);

            const string tableName = "cf_index_test";
            Assert.True(await db.DbMaintenance!.IndexExistsAsync(tableName, "IX_cf_index_test_Name"), "Index IX_cf_index_test_Name not found");
            Assert.True(await db.DbMaintenance!.IndexExistsAsync(tableName, "IX_cf_index_test_Code_Unique"), "Index IX_cf_index_test_Code_Unique not found");
            Assert.True(await db.DbMaintenance!.IndexExistsAsync(tableName, "IX_cf_index_test_Name_Description"), "Index IX_cf_index_test_Name_Description not found");
            Assert.True(await db.DbMaintenance!.IndexExistsAsync(tableName, "IX_cf_index_test_Email_Unique"), "Index IX_cf_index_test_Email_Unique not found");
            Assert.True(await db.DbMaintenance!.IndexExistsAsync(tableName, "IX_cf_index_test_Phone_Desc"), "Index IX_cf_index_test_Phone_Desc not found");
            Assert.True(await db.DbMaintenance!.IndexExistsAsync(tableName, "IX_cf_index_test_Code_Desc_Name_Asc"), "Index IX_cf_index_test_Code_Desc_Name_Asc not found");
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    #endregion

    #region InitTableAsync - 更新表结构（加列）

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task CodeFirst_InitTableAsync_AddsNewColumns(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<CfUser>();

            var columnsBefore = await db.DbMaintenance!.GetColumnInfosAsync("cf_user");
            Assert.DoesNotContain(columnsBefore, c => string.Equals(c.ColumnName, "Email", StringComparison.OrdinalIgnoreCase));

            await db.CodeFirst!.InitTableAsync<CfUserV2>();

            var columnsAfter = await db.DbMaintenance!.GetColumnInfosAsync("cf_user");
            Assert.Contains(columnsAfter, c => string.Equals(c.ColumnName, "Email", StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    #endregion

    #region 建表后 Insert / Query

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task CodeFirst_InitTable_ThenInsert_ThenQuery(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<CfUser>();

            var user = new CfUser
            {
                Name = "Alice",
                Age = 25,
                Score = 90.5,
                IsActive = true,
                CreateTime = new DateTime(2024, 1, 1),
                NullableAge = 30,
            };
            var rows = await db.Insertable(user).ExecuteAsync();
            Assert.Equal(1, rows);

            var list = await db.Queryable<CfUser>().ToListAsync();
            Assert.Single(list);
            Assert.Equal("Alice", list[0].Name);
            Assert.Equal(25, list[0].Age);
            Assert.Equal(90.5, list[0].Score);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task CodeFirst_InitTable_InsertMultiple_Count(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<CfUser>();

            var users = new List<CfUser>
            {
                new() { Name = "Alice", Age = 25, Score = 90.5, IsActive = true, CreateTime = new DateTime(2024, 1, 1) },
                new() { Name = "Bob", Age = 30, Score = 80.0, IsActive = false, CreateTime = new DateTime(2024, 6, 15) },
                new() { Name = "Charlie", Age = 35, Score = 70.0, IsActive = true, CreateTime = new DateTime(2024, 12, 31) },
            };

            var rows = await db.InsertableRange(users).ExecuteAsync();
            Assert.Equal(3, rows);

            var count = await db.Queryable<CfUser>().CountAsync();
            Assert.Equal(3, count);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task CodeFirst_InitTable_Where_Query(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<CfUser>();

            var users = new List<CfUser>
            {
                new() { Name = "Alice", Age = 25, Score = 90.5, IsActive = true, CreateTime = new DateTime(2024, 1, 1) },
                new() { Name = "Bob", Age = 30, Score = 80.0, IsActive = false, CreateTime = new DateTime(2024, 6, 15) },
                new() { Name = "Charlie", Age = 35, Score = 70.0, IsActive = true, CreateTime = new DateTime(2024, 12, 31) },
            };
            await db.InsertableRange(users).ExecuteAsync();

            var result = await db.Queryable<CfUser>()
                .Where(x => x.Age > 28)
                .ToListAsync();
            Assert.Equal(2, result.Count);
            Assert.All(result, u => Assert.True(u.Age > 28));
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task CodeFirst_InitTable_OrderBy_Query(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<CfUser>();

            var users = new List<CfUser>
            {
                new() { Name = "Alice", Age = 25, Score = 90.5, IsActive = true, CreateTime = new DateTime(2024, 1, 1) },
                new() { Name = "Bob", Age = 30, Score = 80.0, IsActive = false, CreateTime = new DateTime(2024, 6, 15) },
                new() { Name = "Charlie", Age = 35, Score = 70.0, IsActive = true, CreateTime = new DateTime(2024, 12, 31) },
            };
            await db.InsertableRange(users).ExecuteAsync();

            var result = await db.Queryable<CfUser>()
                .OrderByDescending(x => x.Age)
                .ToListAsync();
            Assert.Equal(3, result.Count);
            Assert.Equal("Charlie", result[0].Name);
            Assert.Equal("Bob", result[1].Name);
            Assert.Equal("Alice", result[2].Name);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task CodeFirst_InitTable_Paging_Query(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<CfUser>();

            var users = new List<CfUser>
            {
                new() { Name = "A", Age = 1, Score = 0, IsActive = true, CreateTime = DateTime.UtcNow },
                new() { Name = "B", Age = 2, Score = 0, IsActive = true, CreateTime = DateTime.UtcNow },
                new() { Name = "C", Age = 3, Score = 0, IsActive = true, CreateTime = DateTime.UtcNow },
                new() { Name = "D", Age = 4, Score = 0, IsActive = true, CreateTime = DateTime.UtcNow },
                new() { Name = "E", Age = 5, Score = 0, IsActive = true, CreateTime = DateTime.UtcNow },
            };
            await db.InsertableRange(users).ExecuteAsync();

            var page1 = await db.Queryable<CfUser>()
                .OrderBy(x => x.Age)
                .Skip(0)
                .Take(2)
                .ToListAsync();
            Assert.Equal(2, page1.Count);
            Assert.Equal("A", page1[0].Name);
            Assert.Equal("B", page1[1].Name);

            var page2 = await db.Queryable<CfUser>()
                .OrderBy(x => x.Age)
                .Skip(2)
                .Take(2)
                .ToListAsync();
            Assert.Equal(2, page2.Count);
            Assert.Equal("C", page2[0].Name);
            Assert.Equal("D", page2[1].Name);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    #endregion
}
