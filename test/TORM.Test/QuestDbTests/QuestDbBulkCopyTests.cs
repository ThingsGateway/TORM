using Xunit;

namespace ThingsGatewayRuntime.Test.QuestDbTests;

public class QuestDbBulkCopyTests
{
    #region 测试实体

    [QuestDbTable("bulk_test_simple")]
    private class SimpleBulkEntity
    {
        [OrmColumn(IsPrimaryKey = true)]
        public int Id { get; set; }

        public string? Name { get; set; }

        public double Value { get; set; }

        [QuestDbColumn(IsTimestamp = true)]
        public DateTime TimeData { get; set; }
    }

    [QuestDbTable("bulk_test_symbol")]
    private class SymbolBulkEntity
    {
        [OrmColumn(IsPrimaryKey = true)]
        public int Id { get; set; }

        [QuestDbColumn(IsSymbol = true)]
        public string? Tag { get; set; }

        [QuestDbColumn(IsSymbol = true)]
        public string? Category { get; set; }

        public double Value { get; set; }

        [QuestDbColumn(IsTimestamp = true)]
        public DateTime Timestamp { get; set; }
    }

    [QuestDbTable("bulk_test_nullable")]
    private class NullableBulkEntity
    {
        [OrmColumn(IsPrimaryKey = true)]
        public int Id { get; set; }

        public string? Name { get; set; }

        public int? Age { get; set; }

        public double? Score { get; set; }

        public bool? IsActive { get; set; }

        [QuestDbColumn(IsTimestamp = true)]
        public DateTime? Timestamp { get; set; }
    }

    [QuestDbTable("bulk_test_json")]
    private class JsonBulkEntity
    {
        [OrmColumn(IsPrimaryKey = true)]
        public int Id { get; set; }

        [OrmColumn(IsJson = true)]
        public Dictionary<string, object>? Data { get; set; }

        [OrmColumn(IsJson = true)]
        public List<int>? Tags { get; set; }

        [QuestDbColumn(IsTimestamp = true)]
        public DateTime Timestamp { get; set; }
    }

    #endregion

    #region 辅助方法

    public static IEnumerable<object[]> GetQuestDbConnectionStrings()
    {
        var questDbConn = Environment.GetEnvironmentVariable("ORM_TEST_QUESTDB");
        if (string.IsNullOrEmpty(questDbConn))
            yield break;
        yield return [questDbConn];
    }

    private static async Task<OrmClient> CreateClient(string connectionString)
    {
        var db = new OrmClient(new ConnectionConfig
        {
            DatabaseType = DatabaseType.QuestDb,
            ConnectionString = connectionString,
        });
        return db;
    }

    #endregion

    #region BulkInsertAsync 测试

    [Theory]
    [MemberData(nameof(GetQuestDbConnectionStrings))]
    public async Task BulkInsertAsync_SimpleEntities_ShouldSucceed(string connectionString)
    {
        if (string.IsNullOrEmpty(connectionString))
            return;

        using var db = await CreateClient(connectionString);
        await db.CodeFirst!.InitTableAsync<SimpleBulkEntity>();

        var entities = new List<SimpleBulkEntity>();
        var baseTime = DateTime.UtcNow.AddHours(-1);
        for (int i = 1; i <= 100; i++)
        {
            entities.Add(new SimpleBulkEntity
            {
                Id = i,
                Name = $"test_{i}",
                Value = i * 1.5,
                TimeData = baseTime.AddSeconds(i)
            });
        }

        var result = await db.BulkCopy<SimpleBulkEntity>().BulkInsertAsync(entities);

        Assert.True(result >= 0);
    }

    [Theory]
    [MemberData(nameof(GetQuestDbConnectionStrings))]
    public async Task BulkInsertAsync_WithSymbolColumns_ShouldSucceed(string connectionString)
    {
        if (string.IsNullOrEmpty(connectionString))
            return;

        using var db = await CreateClient(connectionString);
        await db.CodeFirst!.InitTableAsync<SymbolBulkEntity>();

        var entities = new List<SymbolBulkEntity>();
        var baseTime = DateTime.UtcNow.AddHours(-1);
        for (int i = 1; i <= 50; i++)
        {
            entities.Add(new SymbolBulkEntity
            {
                Id = i,
                Tag = $"tag_{i % 5}",
                Category = $"category_{i % 3}",
                Value = i * 2.0,
                Timestamp = baseTime.AddSeconds(i)
            });
        }

        var result = await db.BulkCopy<SymbolBulkEntity>().BulkInsertAsync(entities);

        Assert.True(result >= 0);
    }

    [Theory]
    [MemberData(nameof(GetQuestDbConnectionStrings))]
    public async Task BulkInsertAsync_WithNullableValues_ShouldSucceed(string connectionString)
    {
        if (string.IsNullOrEmpty(connectionString))
            return;

        using var db = await CreateClient(connectionString);
        await db.CodeFirst!.InitTableAsync<NullableBulkEntity>();

        var entities = new List<NullableBulkEntity>
        {
            new() { Id = 1, Name = "full", Age = 25, Score = 95.5, IsActive = true, Timestamp = DateTime.UtcNow },
            new() { Id = 2, Name = null, Age = null, Score = null, IsActive = null, Timestamp = null },
            new() { Id = 3, Name = "partial", Age = 30, Score = null, IsActive = false, Timestamp = DateTime.UtcNow },
        };

        var result = await db.BulkCopy<NullableBulkEntity>().BulkInsertAsync(entities);

        Assert.True(result >= 0);
    }

    [Theory]
    [MemberData(nameof(GetQuestDbConnectionStrings))]
    public async Task BulkInsertAsync_WithJsonColumns_ShouldSucceed(string connectionString)
    {
        if (string.IsNullOrEmpty(connectionString))
            return;

        using var db = await CreateClient(connectionString);
        await db.CodeFirst!.InitTableAsync<JsonBulkEntity>();

        var entities = new List<JsonBulkEntity>
        {
            new()
            {
                Id = 1,
                Data = new Dictionary<string, object> { ["key"] = "value", ["number"] = 123 },
                Tags = [1, 2, 3],
                Timestamp = DateTime.UtcNow,
            },
            new()
            {
                Id = 2,
                Data = null,
                Tags = null,
                Timestamp = DateTime.UtcNow,
            },
        };

        var result = await db.BulkCopy<JsonBulkEntity>().BulkInsertAsync(entities);

        Assert.True(result >= 0);
    }

    [Theory]
    [MemberData(nameof(GetQuestDbConnectionStrings))]
    public async Task BulkInsertAsync_EmptyList_ShouldReturnZero(string connectionString)
    {
        if (string.IsNullOrEmpty(connectionString))
            return;

        using var db = await CreateClient(connectionString);
        await db.CodeFirst!.InitTableAsync<SimpleBulkEntity>();

        var result = await db.BulkCopy<SimpleBulkEntity>().BulkInsertAsync([]);

        Assert.Equal(0, result);
    }

    [Theory]
    [MemberData(nameof(GetQuestDbConnectionStrings))]
    public async Task BulkInsertAsync_LargeBatch_ShouldSucceed(string connectionString)
    {
        if (string.IsNullOrEmpty(connectionString))
            return;

        using var db = await CreateClient(connectionString);
        await db.CodeFirst!.InitTableAsync<SimpleBulkEntity>();

        var entities = new List<SimpleBulkEntity>();
        var baseTime = DateTime.UtcNow.AddHours(-1);
        for (int i = 1; i <= 10000; i++)
        {
            entities.Add(new SimpleBulkEntity
            {
                Id = i,
                Name = $"test_{i}",
                Value = i * 1.5,
                TimeData = baseTime.AddMilliseconds(i)
            });
        }

        var result = await db.BulkCopy<SimpleBulkEntity>().BulkInsertAsync(entities);

        Assert.True(result >= 0);
    }

    [Theory]
    [MemberData(nameof(GetQuestDbConnectionStrings))]
    public async Task BulkInsertAsync_WithBatchSize_ShouldSucceed(string connectionString)
    {
        if (string.IsNullOrEmpty(connectionString))
            return;

        using var db = await CreateClient(connectionString);
        await db.CodeFirst!.InitTableAsync<SimpleBulkEntity>();

        var entities = new List<SimpleBulkEntity>();
        var baseTime = DateTime.UtcNow.AddHours(-1);
        for (int i = 1; i <= 500; i++)
        {
            entities.Add(new SimpleBulkEntity
            {
                Id = i,
                Name = $"test_{i}",
                Value = i * 1.5,
                TimeData = baseTime.AddSeconds(i)
            });
        }

        var bulkCopy = db.BulkCopy<SimpleBulkEntity>();
        bulkCopy.BatchSize = 100;

        var result = await bulkCopy.BulkInsertAsync(entities);

        Assert.True(result >= 0);
    }

    [Theory]
    [MemberData(nameof(GetQuestDbConnectionStrings))]
    public async Task BulkInsertAsync_WithSpecialCharacters_ShouldSucceed(string connectionString)
    {
        if (string.IsNullOrEmpty(connectionString))
            return;

        using var db = await CreateClient(connectionString);
        await db.CodeFirst!.InitTableAsync<SimpleBulkEntity>();

        var entities = new List<SimpleBulkEntity>
        {
            new() { Id = 1, Name = "test,with,comma", Value = 1.0, TimeData = DateTime.UtcNow },
            new() { Id = 2, Name = "test\"with\"quote", Value = 2.0, TimeData = DateTime.UtcNow },
            new() { Id = 3, Name = "test\nnewline", Value = 3.0, TimeData = DateTime.UtcNow },
            new() { Id = 4, Name = "test\r\ncrlf", Value = 4.0, TimeData = DateTime.UtcNow },
        };

        var result = await db.BulkCopy<SimpleBulkEntity>().BulkInsertAsync(entities);

        Assert.True(result >= 0);
    }

    #endregion

    #region BulkUpdateAsync 测试（应抛出异常）

    [Theory]
    [MemberData(nameof(GetQuestDbConnectionStrings))]
    public async Task BulkUpdateAsync_ShouldThrowNotSupportedException(string connectionString)
    {
        if (string.IsNullOrEmpty(connectionString))
            return;

        using var db = await CreateClient(connectionString);
        await db.CodeFirst!.InitTableAsync<SimpleBulkEntity>();

        var entities = new List<SimpleBulkEntity>
        {
            new() { Id = 1, Name = "test", Value = 1.0, TimeData = DateTime.UtcNow },
        };

        await Assert.ThrowsAsync<NotSupportedException>(() =>
            db.BulkCopy<SimpleBulkEntity>().BulkUpdateAsync(entities));
    }

    #endregion

    #region BulkMergeAsync 测试（应抛出异常）

    [Theory]
    [MemberData(nameof(GetQuestDbConnectionStrings))]
    public async Task BulkMergeAsync_ShouldThrowNotSupportedException(string connectionString)
    {
        if (string.IsNullOrEmpty(connectionString))
            return;

        using var db = await CreateClient(connectionString);
        await db.CodeFirst!.InitTableAsync<SimpleBulkEntity>();

        var entities = new List<SimpleBulkEntity>
        {
            new() { Id = 1, Name = "test", Value = 1.0, TimeData = DateTime.UtcNow },
        };

        await Assert.ThrowsAsync<NotSupportedException>(() =>
            db.BulkCopy<SimpleBulkEntity>().BulkMergeAsync(entities));
    }

    #endregion
}
