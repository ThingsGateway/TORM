using Xunit;

using DatabaseType = TORM.DatabaseType;

namespace ThingsGatewayRuntime.Test.OrmTest;

public class SavableTests : OrmTestBase
{
    #region End-to-End

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Savable_EndToEnd_InsertNew(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestSavableEntity>();

            var entity = new TestSavableEntity { Id = 1, Name = "alice", Score = 90 };
            var affected = await db.Savable(entity).ExecuteAsync();
            Assert.True(affected > 0);

            var result = await db.Queryable<TestSavableEntity>().FirstAsync();
            Assert.NotNull(result);
            Assert.Equal(1, result.Id);
            Assert.Equal("alice", result.Name);
            Assert.Equal(90, result.Score);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Savable_EndToEnd_UpdateExisting(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestSavableEntity>();

            await db.Insertable(new TestSavableEntity { Id = 1, Name = "alice", Score = 90 }).ExecuteAsync();

            var entity = new TestSavableEntity { Id = 1, Name = "alice_updated", Score = 95 };
            var affected = await db.Savable(entity).ExecuteAsync();
            Assert.True(affected > 0);

            var result = await db.Queryable<TestSavableEntity>().FirstAsync();
            Assert.NotNull(result);
            Assert.Equal("alice_updated", result.Name);
            Assert.Equal(95, result.Score);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Savable_EndToEnd_BulkUpsert(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestSavableEntity>();

            await db.Insertable(new TestSavableEntity { Id = 1, Name = "alice", Score = 90 }).ExecuteAsync();
            await db.Insertable(new TestSavableEntity { Id = 2, Name = "bob", Score = 80 }).ExecuteAsync();

            var entities = new List<TestSavableEntity>
            {
                new() { Id = 1, Name = "alice_v2", Score = 95 },
                new() { Id = 2, Name = "bob_v2", Score = 85 },
                new() { Id = 3, Name = "charlie", Score = 70 },
            };
            var affected = await db.Savable(entities).ExecuteAsync();
            Assert.True(affected > 0);

            var results = await db.Queryable<TestSavableEntity>().ToListAsync();
            Assert.Equal(3, results.Count);
            Assert.Equal("alice_v2", results.First(r => r.Id == 1).Name);
            Assert.Equal("bob_v2", results.First(r => r.Id == 2).Name);
            Assert.Equal("charlie", results.First(r => r.Id == 3).Name);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Savable_EndToEnd_WithUpdateColumns(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestSavableEntity>();

            await db.Insertable(new TestSavableEntity { Id = 1, Name = "alice", Score = 100 }).ExecuteAsync();

            var entity = new TestSavableEntity { Id = 1, Name = "should_not_change", Score = 100 };
            await db.Savable(entity).UpdateColumns("Score").ExecuteAsync();

            var result = await db.Queryable<TestSavableEntity>().FirstAsync();
            Assert.NotNull(result);
            Assert.Equal("alice", result.Name);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    #endregion

    #region Savable with IsJson

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Savable_EndToEnd_WithJsonColumn(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestJsonEntity>();

            var entity = new TestJsonEntity
            {
                Id = 1,
                Name = "json_test",
                Payload = new JsonPayload { Key = "k1", Value = 10 },
                Tags = [1, 2, 3]
            };

            await db.Savable(entity).ExecuteAsync();

            var result = await db.Queryable<TestJsonEntity>().FirstAsync();
            Assert.NotNull(result);
            Assert.Equal("k1", result.Payload!.Key);
            Assert.Equal([1, 2, 3], result.Tags);

            entity.Payload = new JsonPayload { Key = "k2", Value = 20 };
            entity.Tags = [4, 5];
            await db.Savable(entity).ExecuteAsync();

            result = await db.Queryable<TestJsonEntity>().FirstAsync();
            Assert.Equal("k2", result!.Payload!.Key);
            Assert.Equal([4, 5], result.Tags);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    #endregion

    #region Savable with WhereColumns

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Savable_WhereColumns_MatchesByCustomColumn(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestSavableUniqueEntity>();

            await db.Insertable(new TestSavableUniqueEntity { Id = 1, Code = "CODE001", Name = "alice", Score = 90 }).ExecuteAsync();

            var entity = new TestSavableUniqueEntity { Id = 99, Code = "CODE001", Name = "alice_updated", Score = 100 };
            var affected = await db.Savable(entity).WhereColumns("Code").ExecuteAsync();
            Assert.True(affected > 0);

            var results = await db.Queryable<TestSavableUniqueEntity>().ToListAsync();
            Assert.Single(results);
            Assert.Equal(100, results[0].Score);
            Assert.Equal("alice_updated", results[0].Name);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Savable_WhereColumns_Lambda_MatchesByCustomColumn(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestSavableUniqueEntity>();

            await db.Insertable(new TestSavableUniqueEntity { Id = 1, Code = "CODE001", Name = "bob", Score = 80 }).ExecuteAsync();

            var entity = new TestSavableUniqueEntity { Id = 99, Code = "CODE001", Name = "bob_updated", Score = 95 };
            var affected = await db.Savable(entity).WhereColumns(e => new { e.Code }).ExecuteAsync();
            Assert.True(affected > 0);

            var results = await db.Queryable<TestSavableUniqueEntity>().ToListAsync();
            Assert.Single(results);
            Assert.Equal(95, results[0].Score);
            Assert.Equal("bob_updated", results[0].Name);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    #endregion

    #region Savable - BatchSize

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Savable_BatchSize_ProcessesInChunks(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestSavableEntity>();

            var entities = new List<TestSavableEntity>();
            for (int i = 1; i <= 5; i++)
            {
                entities.Add(new TestSavableEntity { Id = i, Name = $"user_{i}", Score = i * 10 });
            }

            var affected = await db.Savable(entities).BatchSize(2).ExecuteAsync();
            Assert.True(affected > 0);

            var results = await db.Queryable<TestSavableEntity>().ToListAsync();
            Assert.Equal(5, results.Count);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Savable_BatchSize_MixedInsertUpdate(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestSavableEntity>();

            await db.Insertable(new TestSavableEntity { Id = 1, Name = "existing", Score = 50 }).ExecuteAsync();

            var entities = new List<TestSavableEntity>
            {
                new() { Id = 1, Name = "updated", Score = 100 },
                new() { Id = 2, Name = "new1", Score = 60 },
                new() { Id = 3, Name = "new2", Score = 70 },
            };

            var affected = await db.Savable(entities).BatchSize(2).ExecuteAsync();
            Assert.True(affected > 0);

            var results = await db.Queryable<TestSavableEntity>().ToListAsync();
            Assert.Equal(3, results.Count);

            var updated = results.First(r => r.Id == 1);
            Assert.Equal("updated", updated.Name);
            Assert.Equal(100, updated.Score);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Savable_BatchSize_LargerThanCount_NoSplit(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestSavableEntity>();

            var entities = new List<TestSavableEntity>
            {
                new() { Id = 1, Name = "user1", Score = 10 },
                new() { Id = 2, Name = "user2", Score = 20 },
            };

            var affected = await db.Savable(entities).BatchSize(100).ExecuteAsync();
            Assert.True(affected > 0);

            var results = await db.Queryable<TestSavableEntity>().ToListAsync();
            Assert.Equal(2, results.Count);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    #endregion

    #region Native UPSERT Tests

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Savable_NativeUpsert_InsertOnly(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestSavableEntity>();

            var entities = new List<TestSavableEntity>
            {
                new() { Id = 1, Name = "alice", Score = 90 },
                new() { Id = 2, Name = "bob", Score = 80 },
                new() { Id = 3, Name = "charlie", Score = 70 },
            };

            var affected = await db.Savable(entities).ExecuteAsync();
            Assert.True(affected > 0);

            var results = await db.Queryable<TestSavableEntity>().ToListAsync();
            Assert.Equal(3, results.Count);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Savable_NativeUpsert_UpdateOnly(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestSavableEntity>();

            await db.Insertable(new TestSavableEntity { Id = 1, Name = "alice", Score = 90 }).ExecuteAsync();
            await db.Insertable(new TestSavableEntity { Id = 2, Name = "bob", Score = 80 }).ExecuteAsync();

            var entities = new List<TestSavableEntity>
            {
                new() { Id = 1, Name = "alice_updated", Score = 95 },
                new() { Id = 2, Name = "bob_updated", Score = 85 },
            };

            var affected = await db.Savable(entities).ExecuteAsync();
            Assert.True(affected > 0);

            var results = await db.Queryable<TestSavableEntity>().ToListAsync();
            Assert.Equal(2, results.Count);
            Assert.Equal("alice_updated", results.First(r => r.Id == 1).Name);
            Assert.Equal("bob_updated", results.First(r => r.Id == 2).Name);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Savable_NativeUpsert_MixedInsertUpdate(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestSavableEntity>();

            await db.Insertable(new TestSavableEntity { Id = 1, Name = "alice", Score = 90 }).ExecuteAsync();

            var entities = new List<TestSavableEntity>
            {
                new() { Id = 1, Name = "alice_updated", Score = 95 },
                new() { Id = 2, Name = "bob", Score = 80 },
                new() { Id = 3, Name = "charlie", Score = 70 },
            };

            var affected = await db.Savable(entities).ExecuteAsync();
            Assert.True(affected > 0);

            var results = await db.Queryable<TestSavableEntity>().OrderBy(e => e.Id).ToListAsync();
            Assert.Equal(3, results.Count);
            Assert.Equal("alice_updated", results[0].Name);
            Assert.Equal("bob", results[1].Name);
            Assert.Equal("charlie", results[2].Name);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Savable_NativeUpsert_WithUpdateColumns(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestSavableEntity>();

            await db.Insertable(new TestSavableEntity { Id = 1, Name = "alice", Score = 90 }).ExecuteAsync();

            var entity = new TestSavableEntity { Id = 1, Name = "should_not_change", Score = 100 };
            await db.Savable(entity).UpdateColumns("Score").ExecuteAsync();

            var result = await db.Queryable<TestSavableEntity>().FirstAsync();
            Assert.NotNull(result);
            Assert.Equal("alice", result.Name);
            Assert.Equal(100, result.Score);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Savable_NativeUpsert_WithIgnoreColumns(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestSavableNullableEntity>();

            await db.Insertable(new TestSavableNullableEntity { Id = 1, Name = "alice", Score = 90 }).ExecuteAsync();

            var entity = new TestSavableNullableEntity { Id = 1, Name = "alice_updated", Score = 999 };
            await db.Savable(entity).IgnoreColumns("Score").ExecuteAsync();

            var result = await db.Queryable<TestSavableNullableEntity>().FirstAsync();
            Assert.NotNull(result);
            Assert.Equal("alice_updated", result.Name);
            Assert.Equal(90, result.Score);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Savable_NativeUpsert_WithWhereColumns(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestSavableUniqueEntity>();

            await db.Insertable(new TestSavableUniqueEntity { Id = 1, Code = "CODE001", Name = "alice", Score = 90 }).ExecuteAsync();

            var entity = new TestSavableUniqueEntity { Id = 99, Code = "CODE001", Name = "alice_updated", Score = 100 };
            await db.Savable(entity).WhereColumns("Code").ExecuteAsync();

            var results = await db.Queryable<TestSavableUniqueEntity>().ToListAsync();
            Assert.Single(results);
            Assert.Equal(100, results[0].Score);
            Assert.Equal("alice_updated", results[0].Name);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Savable_NativeUpsert_LargeBatch(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestSavableEntity>();

            var entities = new List<TestSavableEntity>();
            for (int i = 1; i <= 100; i++)
            {
                entities.Add(new TestSavableEntity { Id = i, Name = $"user_{i}", Score = i * 10 });
            }

            var affected = await db.Savable(entities).BatchSize(20).ExecuteAsync();
            Assert.True(affected > 0);

            var count = await db.Queryable<TestSavableEntity>().CountAsync();
            Assert.Equal(100, count);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Savable_NativeUpsert_WithIdentityInsert(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestSavableIdentity>();

            var entity = new TestSavableIdentity { Name = "alice", Score = 90 };
            await db.Savable(entity).ExecuteAsync();

            var result = await db.Queryable<TestSavableIdentity>().FirstAsync();
            Assert.NotNull(result);
            Assert.True(result.Id > 0);
            Assert.Equal("alice", result.Name);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Savable_NativeUpsert_FallbackToOldBehavior_WhenNoUniqueConstraint(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestSavableEntity>();

            await db.Insertable(new TestSavableEntity { Id = 1, Name = "alice", Score = 90 }).ExecuteAsync();

            var entity = new TestSavableEntity { Id = 2, Name = "bob", Score = 80 };
            await db.Savable(entity).WhereColumns("Name").ExecuteAsync();

            var results = await db.Queryable<TestSavableEntity>().ToListAsync();
            Assert.Equal(2, results.Count);
            Assert.Equal("alice", results.First(r => r.Id == 1).Name);
            Assert.Equal("bob", results.First(r => r.Id == 2).Name);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Savable_UseLegacyMode_ForceUseOldBehavior(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestSavableUniqueEntity>();

            await db.Insertable(new TestSavableUniqueEntity { Id = 1, Code = "CODE001", Name = "alice", Score = 90 }).ExecuteAsync();

            var entity = new TestSavableUniqueEntity { Id = 99, Code = "CODE001", Name = "alice_updated", Score = 100 };
            var affected = await db.Savable(entity).WhereColumns("Code").UseLegacyMode().ExecuteAsync();
            Assert.True(affected > 0);

            var results = await db.Queryable<TestSavableUniqueEntity>().ToListAsync();
            Assert.Single(results);
            Assert.Equal(100, results[0].Score);
            Assert.Equal("alice_updated", results[0].Name);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Fact]
    public async Task Savable_NativeUpsert_NonUniqueColumn_ThrowsError_WithoutFallback()
    {
        var filePath = $"Data Source={Path.Combine(Path.GetTempPath(), $"test_{Guid.NewGuid():N}.db")}";
        using var db = new OrmClient(new ConnectionConfig
        {
            DatabaseType = DatabaseType.Sqlite,
            ConnectionString = filePath,
        });

        try
        {
            await db.CodeFirst!.InitTableAsync<TestSavableEntity>();

            await db.Insertable(new TestSavableEntity { Id = 1, Name = "alice", Score = 90 }).ExecuteAsync();

            var entityInfo = EntityInfo.GetEntityInfo<TestSavableEntity>();
            var columns = entityInfo.Columns.ToList();
            var nonUniqueColumn = columns.First(c => c.PropertyName == "Name");
            var pkColumns = columns.Where(c => c.IsPrimaryKey).ToList();

            var sql = db.DbProvider.SqlBuilder.BuildUpsert(entityInfo, columns, null, new[] { nonUniqueColumn }, 1);

            var ex = await Assert.ThrowsAsync<Microsoft.Data.Sqlite.SqliteException>(() =>
                db.Ado.ExecuteNonQueryAsync(sql, []));
            Assert.Contains("ON CONFLICT clause does not match any PRIMARY KEY or UNIQUE constraint", ex.Message);
        }
        finally
        {
            CleanupDbFile(filePath);
        }
    }

    [Fact]
    public async Task Savable_NativeUpsert_IgnoreNotNullColumn_ThrowsError_WithoutFallback()
    {
        var filePath = $"Data Source={Path.Combine(Path.GetTempPath(), $"test_{Guid.NewGuid():N}.db")}";
        using var db = new OrmClient(new ConnectionConfig
        {
            DatabaseType = DatabaseType.Sqlite,
            ConnectionString = filePath,
        });

        try
        {
            await db.CodeFirst!.InitTableAsync<TestSavableEntity>();

            await db.Insertable(new TestSavableEntity { Id = 1, Name = "alice", Score = 90 }).ExecuteAsync();

            var entityInfo = EntityInfo.GetEntityInfo<TestSavableEntity>();
            var allColumns = entityInfo.Columns.ToList();
            var insertColumns = allColumns.Where(c => c.PropertyName != "Score").ToList();
            var pkColumns = allColumns.Where(c => c.IsPrimaryKey).ToList();

            var sql = db.DbProvider.SqlBuilder.BuildUpsert(entityInfo, insertColumns, null, pkColumns, 1);

            var parameters = new[]
            {
                db.Ado.CreateParameter("@Id_0", 2),
                db.Ado.CreateParameter("@Name_0", "bob")
            };

            var ex = await Assert.ThrowsAsync<Microsoft.Data.Sqlite.SqliteException>(() =>
                db.Ado.ExecuteNonQueryAsync(sql, parameters));
            Assert.Contains("NOT NULL constraint failed", ex.Message);
        }
        finally
        {
            CleanupDbFile(filePath);
        }
    }

    #endregion
}
