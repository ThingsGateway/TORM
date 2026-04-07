using Xunit;
using DatabaseType = TORM.DatabaseType;

namespace ThingsGatewayRuntime.Test.OrmTest;

public class SaveableTests : OrmTestBase
{
    #region End-to-End

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Saveable_EndToEnd_InsertNew(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestSaveableEntity>();

            var entity = new TestSaveableEntity { Id = 1, Name = "alice", Score = 90 };
            var affected = await db.Saveable(entity).ExecuteAsync();
            Assert.True(affected > 0);

            var result = await db.Queryable<TestSaveableEntity>().FirstAsync();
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
    public async Task Saveable_EndToEnd_UpdateExisting(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestSaveableEntity>();

            await db.Insertable(new TestSaveableEntity { Id = 1, Name = "alice", Score = 90 }).ExecuteAsync();

            var entity = new TestSaveableEntity { Id = 1, Name = "alice_updated", Score = 95 };
            var affected = await db.Saveable(entity).ExecuteAsync();
            Assert.True(affected > 0);

            var result = await db.Queryable<TestSaveableEntity>().FirstAsync();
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
    public async Task Saveable_EndToEnd_BulkUpsert(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestSaveableEntity>();

            await db.Insertable(new TestSaveableEntity { Id = 1, Name = "alice", Score = 90 }).ExecuteAsync();
            await db.Insertable(new TestSaveableEntity { Id = 2, Name = "bob", Score = 80 }).ExecuteAsync();

            var entities = new List<TestSaveableEntity>
            {
                new() { Id = 1, Name = "alice_v2", Score = 95 },
                new() { Id = 2, Name = "bob_v2", Score = 85 },
                new() { Id = 3, Name = "charlie", Score = 70 },
            };
            var affected = await db.Saveable(entities).ExecuteAsync();
            Assert.True(affected > 0);

            var results = await db.Queryable<TestSaveableEntity>().ToListAsync();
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
    public async Task Saveable_EndToEnd_WithUpdateColumns(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestSaveableEntity>();

            await db.Insertable(new TestSaveableEntity { Id = 1, Name = "alice", Score = 100 }).ExecuteAsync();

            var entity = new TestSaveableEntity { Id = 1, Name = "should_not_change", Score = 100 };
            await db.Saveable(entity).UpdateColumns("Score").ExecuteAsync();

            var result = await db.Queryable<TestSaveableEntity>().FirstAsync();
            Assert.NotNull(result);
            Assert.Equal("alice", result.Name);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    #endregion

    #region Saveable with IsJson

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Saveable_EndToEnd_WithJsonColumn(DatabaseType dbType, string connectionString)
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

            await db.Saveable(entity).ExecuteAsync();

            var result = await db.Queryable<TestJsonEntity>().FirstAsync();
            Assert.NotNull(result);
            Assert.Equal("k1", result.Payload!.Key);
            Assert.Equal([1, 2, 3], result.Tags);

            entity.Payload = new JsonPayload { Key = "k2", Value = 20 };
            entity.Tags = [4, 5];
            await db.Saveable(entity).ExecuteAsync();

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

    #region Saveable with WhereColumns

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Saveable_WhereColumns_MatchesByCustomColumn(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestSaveableUniqueEntity>();

            await db.Insertable(new TestSaveableUniqueEntity { Id = 1, Code = "CODE001", Name = "alice", Score = 90 }).ExecuteAsync();

            var entity = new TestSaveableUniqueEntity { Id = 99, Code = "CODE001", Name = "alice_updated", Score = 100 };
            var affected = await db.Saveable(entity).WhereColumns("Code").ExecuteAsync();
            Assert.True(affected > 0);

            var results = await db.Queryable<TestSaveableUniqueEntity>().ToListAsync();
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
    public async Task Saveable_WhereColumns_Lambda_MatchesByCustomColumn(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestSaveableUniqueEntity>();

            await db.Insertable(new TestSaveableUniqueEntity { Id = 1, Code = "CODE001", Name = "bob", Score = 80 }).ExecuteAsync();

            var entity = new TestSaveableUniqueEntity { Id = 99, Code = "CODE001", Name = "bob_updated", Score = 95 };
            var affected = await db.Saveable(entity).WhereColumns(e => new { e.Code }).ExecuteAsync();
            Assert.True(affected > 0);

            var results = await db.Queryable<TestSaveableUniqueEntity>().ToListAsync();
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

    #region Saveable - BatchSize

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Saveable_BatchSize_ProcessesInChunks(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestSaveableEntity>();

            var entities = new List<TestSaveableEntity>();
            for (int i = 1; i <= 5; i++)
            {
                entities.Add(new TestSaveableEntity { Id = i, Name = $"user_{i}", Score = i * 10 });
            }

            var affected = await db.Saveable(entities).BatchSize(2).ExecuteAsync();
            Assert.True(affected > 0);

            var results = await db.Queryable<TestSaveableEntity>().ToListAsync();
            Assert.Equal(5, results.Count);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Saveable_BatchSize_MixedInsertUpdate(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestSaveableEntity>();

            await db.Insertable(new TestSaveableEntity { Id = 1, Name = "existing", Score = 50 }).ExecuteAsync();

            var entities = new List<TestSaveableEntity>
            {
                new() { Id = 1, Name = "updated", Score = 100 },
                new() { Id = 2, Name = "new1", Score = 60 },
                new() { Id = 3, Name = "new2", Score = 70 },
            };

            var affected = await db.Saveable(entities).BatchSize(2).ExecuteAsync();
            Assert.True(affected > 0);

            var results = await db.Queryable<TestSaveableEntity>().ToListAsync();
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
    public async Task Saveable_BatchSize_LargerThanCount_NoSplit(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestSaveableEntity>();

            var entities = new List<TestSaveableEntity>
            {
                new() { Id = 1, Name = "user1", Score = 10 },
                new() { Id = 2, Name = "user2", Score = 20 },
            };

            var affected = await db.Saveable(entities).BatchSize(100).ExecuteAsync();
            Assert.True(affected > 0);

            var results = await db.Queryable<TestSaveableEntity>().ToListAsync();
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
    public async Task Saveable_NativeUpsert_InsertOnly(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestSaveableEntity>();

            var entities = new List<TestSaveableEntity>
            {
                new() { Id = 1, Name = "alice", Score = 90 },
                new() { Id = 2, Name = "bob", Score = 80 },
                new() { Id = 3, Name = "charlie", Score = 70 },
            };

            var affected = await db.Saveable(entities).ExecuteAsync();
            Assert.True(affected > 0);

            var results = await db.Queryable<TestSaveableEntity>().ToListAsync();
            Assert.Equal(3, results.Count);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Saveable_NativeUpsert_UpdateOnly(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestSaveableEntity>();

            await db.Insertable(new TestSaveableEntity { Id = 1, Name = "alice", Score = 90 }).ExecuteAsync();
            await db.Insertable(new TestSaveableEntity { Id = 2, Name = "bob", Score = 80 }).ExecuteAsync();

            var entities = new List<TestSaveableEntity>
            {
                new() { Id = 1, Name = "alice_updated", Score = 95 },
                new() { Id = 2, Name = "bob_updated", Score = 85 },
            };

            var affected = await db.Saveable(entities).ExecuteAsync();
            Assert.True(affected > 0);

            var results = await db.Queryable<TestSaveableEntity>().ToListAsync();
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
    public async Task Saveable_NativeUpsert_MixedInsertUpdate(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestSaveableEntity>();

            await db.Insertable(new TestSaveableEntity { Id = 1, Name = "alice", Score = 90 }).ExecuteAsync();

            var entities = new List<TestSaveableEntity>
            {
                new() { Id = 1, Name = "alice_updated", Score = 95 },
                new() { Id = 2, Name = "bob", Score = 80 },
                new() { Id = 3, Name = "charlie", Score = 70 },
            };

            var affected = await db.Saveable(entities).ExecuteAsync();
            Assert.True(affected > 0);

            var results = await db.Queryable<TestSaveableEntity>().OrderBy(e => e.Id).ToListAsync();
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
    public async Task Saveable_NativeUpsert_WithUpdateColumns(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestSaveableEntity>();

            await db.Insertable(new TestSaveableEntity { Id = 1, Name = "alice", Score = 90 }).ExecuteAsync();

            var entity = new TestSaveableEntity { Id = 1, Name = "should_not_change", Score = 100 };
            await db.Saveable(entity).UpdateColumns("Score").ExecuteAsync();

            var result = await db.Queryable<TestSaveableEntity>().FirstAsync();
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
    public async Task Saveable_NativeUpsert_WithIgnoreColumns(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestSaveableNullableEntity>();

            await db.Insertable(new TestSaveableNullableEntity { Id = 1, Name = "alice", Score = 90 }).ExecuteAsync();

            var entity = new TestSaveableNullableEntity { Id = 1, Name = "alice_updated", Score = 999 };
            await db.Saveable(entity).IgnoreColumns("Score").ExecuteAsync();

            var result = await db.Queryable<TestSaveableNullableEntity>().FirstAsync();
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
    public async Task Saveable_NativeUpsert_WithWhereColumns(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestSaveableUniqueEntity>();

            await db.Insertable(new TestSaveableUniqueEntity { Id = 1, Code = "CODE001", Name = "alice", Score = 90 }).ExecuteAsync();

            var entity = new TestSaveableUniqueEntity { Id = 99, Code = "CODE001", Name = "alice_updated", Score = 100 };
            await db.Saveable(entity).WhereColumns("Code").ExecuteAsync();

            var results = await db.Queryable<TestSaveableUniqueEntity>().ToListAsync();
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
    public async Task Saveable_NativeUpsert_LargeBatch(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestSaveableEntity>();

            var entities = new List<TestSaveableEntity>();
            for (int i = 1; i <= 100; i++)
            {
                entities.Add(new TestSaveableEntity { Id = i, Name = $"user_{i}", Score = i * 10 });
            }

            var affected = await db.Saveable(entities).BatchSize(20).ExecuteAsync();
            Assert.True(affected > 0);

            var count = await db.Queryable<TestSaveableEntity>().CountAsync();
            Assert.Equal(100, count);
        }
        finally
        {
            CleanupDbFile(connectionString);
        }
    }

    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task Saveable_NativeUpsert_WithIdentityInsert(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestSaveableIdentity>();

            var entity = new TestSaveableIdentity { Name = "alice", Score = 90 };
            await db.Saveable(entity).ExecuteAsync();

            var result = await db.Queryable<TestSaveableIdentity>().FirstAsync();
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
    public async Task Saveable_NativeUpsert_FallbackToOldBehavior_WhenNoUniqueConstraint(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestSaveableEntity>();

            await db.Insertable(new TestSaveableEntity { Id = 1, Name = "alice", Score = 90 }).ExecuteAsync();

            var entity = new TestSaveableEntity { Id = 2, Name = "bob", Score = 80 };
            await db.Saveable(entity).WhereColumns("Name").ExecuteAsync();

            var results = await db.Queryable<TestSaveableEntity>().ToListAsync();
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
    public async Task Saveable_UseLegacyMode_ForceUseOldBehavior(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.InitTableAsync<TestSaveableUniqueEntity>();

            await db.Insertable(new TestSaveableUniqueEntity { Id = 1, Code = "CODE001", Name = "alice", Score = 90 }).ExecuteAsync();

            var entity = new TestSaveableUniqueEntity { Id = 99, Code = "CODE001", Name = "alice_updated", Score = 100 };
            var affected = await db.Saveable(entity).WhereColumns("Code").UseLegacyMode().ExecuteAsync();
            Assert.True(affected > 0);

            var results = await db.Queryable<TestSaveableUniqueEntity>().ToListAsync();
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
    public async Task Saveable_NativeUpsert_NonUniqueColumn_ThrowsError_WithoutFallback()
    {
        var filePath = $"Data Source={Path.Combine(Path.GetTempPath(), $"test_{Guid.NewGuid():N}.db")}";
        using var db = new OrmClient(new ConnectionConfig
        {
            DatabaseType = DatabaseType.Sqlite,
            ConnectionString = filePath,
        });

        try
        {
            await db.CodeFirst!.InitTableAsync<TestSaveableEntity>();

            await db.Insertable(new TestSaveableEntity { Id = 1, Name = "alice", Score = 90 }).ExecuteAsync();

            var entityInfo = EntityInfo.GetEntityInfo<TestSaveableEntity>();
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
    public async Task Saveable_NativeUpsert_IgnoreNotNullColumn_ThrowsError_WithoutFallback()
    {
        var filePath = $"Data Source={Path.Combine(Path.GetTempPath(), $"test_{Guid.NewGuid():N}.db")}";
        using var db = new OrmClient(new ConnectionConfig
        {
            DatabaseType = DatabaseType.Sqlite,
            ConnectionString = filePath,
        });

        try
        {
            await db.CodeFirst!.InitTableAsync<TestSaveableEntity>();

            await db.Insertable(new TestSaveableEntity { Id = 1, Name = "alice", Score = 90 }).ExecuteAsync();

            var entityInfo = EntityInfo.GetEntityInfo<TestSaveableEntity>();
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
