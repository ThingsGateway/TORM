//------------------------------------------------------------------------------
//  此代码版权声明为全文件覆盖，如有原作者特别声明，会在下方手动补充
//  此代码版权（除特别声明外的代码）归作者本人Diego所有
//  源代码使用协议遵循本仓库的开源协议及附加协议
//  Gitee源代码仓库：https://gitee.com/diego2098/ThingsGateway
//  Github源代码仓库：https://github.com/kimdiego2098/ThingsGateway
//  使用文档：https://thingsgateway.cn/
//  QQ群：605534569
//------------------------------------------------------------------------------

using System.Reflection;
using Xunit;

namespace ThingsGatewayRuntime.Test.QuestDbTests;

public class QuestDbBulkCopyTests
{
    #region 测试实体

    private class TestEntity
    {
        [OrmColumn(IsPrimaryKey = true)]
        public int Id { get; set; }

        public string? Name { get; set; }

        public double Value { get; set; }

        public DateTime Timestamp { get; set; }
    }

    private class FullTypeEntity
    {
        [OrmColumn(IsPrimaryKey = true)]
        public int Id { get; set; }

        public string? StringValue { get; set; }

        public int IntValue { get; set; }

        public long LongValue { get; set; }

        public double DoubleValue { get; set; }

        public float FloatValue { get; set; }

        public decimal DecimalValue { get; set; }

        public bool BoolValue { get; set; }

        public DateTime DateTimeValue { get; set; }

        public DateTimeOffset DateTimeOffsetValue { get; set; }

        public int? NullableIntValue { get; set; }

        public DateTime? NullableDateTimeValue { get; set; }
    }

    private class NullableEntity
    {
        [OrmColumn(IsPrimaryKey = true)]
        public int Id { get; set; }

        public string? Name { get; set; }

        public int? Age { get; set; }

        public double? Score { get; set; }

        public bool? IsActive { get; set; }

        public DateTime? CreatedAt { get; set; }
    }

    private class JsonEntity
    {
        [OrmColumn(IsPrimaryKey = true)]
        public int Id { get; set; }

        [OrmColumn(IsJson = true)]
        public Dictionary<string, object>? Data { get; set; }

        [OrmColumn(IsJson = true)]
        public List<int>? Tags { get; set; }

        public DateTime Timestamp { get; set; }
    }

    private class SymbolEntity
    {
        [OrmColumn(IsPrimaryKey = true)]
        public int Id { get; set; }

        [QuestDbColumn(IsSymbol = true)]
        public string? Tag { get; set; }

        [QuestDbColumn(IsSymbol = true)]
        public string? Category { get; set; }

        public double Value { get; set; }

        public DateTime Timestamp { get; set; }
    }

    #endregion

    #region CSV转义测试

    [Fact]
    public void EscapeCsvField_WithNormalString_ShouldReturnSameString()
    {
        var result = InvokeEscapeCsvField("hello");
        Assert.Equal("hello", result);
    }

    [Fact]
    public void EscapeCsvField_WithComma_ShouldQuoteField()
    {
        var result = InvokeEscapeCsvField("hello,world");
        Assert.Equal("\"hello,world\"", result);
    }

    [Fact]
    public void EscapeCsvField_WithQuote_ShouldEscapeQuote()
    {
        var result = InvokeEscapeCsvField("hello\"world");
        Assert.Equal("\"hello\"\"world\"", result);
    }

    [Fact]
    public void EscapeCsvField_WithNewline_ShouldQuoteField()
    {
        var result = InvokeEscapeCsvField("hello\nworld");
        Assert.Equal("\"hello\nworld\"", result);
    }

    [Fact]
    public void EscapeCsvField_WithCarriageReturn_ShouldQuoteField()
    {
        var result = InvokeEscapeCsvField("hello\rworld");
        Assert.Equal("\"hello\rworld\"", result);
    }

    [Fact]
    public void EscapeCsvField_WithMixedSpecialChars_ShouldQuoteField()
    {
        var result = InvokeEscapeCsvField("hello,\"world\"\ntest");
        Assert.Equal("\"hello,\"\"world\"\"\ntest\"", result);
    }

    [Fact]
    public void EscapeCsvField_WithEmptyString_ShouldReturnEmpty()
    {
        var result = InvokeEscapeCsvField("");
        Assert.Equal("", result);
    }

    [Fact]
    public void EscapeCsvField_WithNull_ShouldReturnEmpty()
    {
        var result = InvokeEscapeCsvField(null!);
        Assert.Equal("", result);
    }

    #endregion

    #region CSV值格式化测试

    [Fact]
    public void FormatCsvValue_WithDateTime_ShouldFormatCorrectly()
    {
        var dt = new DateTime(2024, 6, 15, 10, 30, 45, 123);
        var result = InvokeFormatCsvValue(dt, typeof(DateTime));
        Assert.Equal("2024-06-15 10:30:45.123000", result);
    }

    [Fact]
    public void FormatCsvValue_WithDateTimeOffset_ShouldFormatCorrectly()
    {
        var dto = new DateTimeOffset(2024, 6, 15, 10, 30, 45, 123, TimeSpan.FromHours(8));
        var result = InvokeFormatCsvValue(dto, typeof(DateTimeOffset));
        Assert.Contains("2024-06-15 10:30:45.123000", result);
    }

    [Fact]
    public void FormatCsvValue_WithTrueBool_ShouldReturnTrue()
    {
        var result = InvokeFormatCsvValue(true, typeof(bool));
        Assert.Equal("true", result);
    }

    [Fact]
    public void FormatCsvValue_WithFalseBool_ShouldReturnFalse()
    {
        var result = InvokeFormatCsvValue(false, typeof(bool));
        Assert.Equal("false", result);
    }

    [Fact]
    public void FormatCsvValue_WithDouble_ShouldFormatInvariant()
    {
        var result = InvokeFormatCsvValue(123.456, typeof(double));
        Assert.Equal("123.456", result);
    }

    [Fact]
    public void FormatCsvValue_WithFloat_ShouldFormatInvariant()
    {
        var result = InvokeFormatCsvValue(78.9f, typeof(float));
        Assert.StartsWith("78.9", result);
    }

    [Fact]
    public void FormatCsvValue_WithDecimal_ShouldFormatInvariant()
    {
        var result = InvokeFormatCsvValue(123.456m, typeof(decimal));
        Assert.Equal("123.456", result);
    }

    [Fact]
    public void FormatCsvValue_WithInt_ShouldReturnString()
    {
        var result = InvokeFormatCsvValue(42, typeof(int));
        Assert.Equal("42", result);
    }

    [Fact]
    public void FormatCsvValue_WithLong_ShouldReturnString()
    {
        var result = InvokeFormatCsvValue(123456789012L, typeof(long));
        Assert.Equal("123456789012", result);
    }

    [Fact]
    public void FormatCsvValue_WithNull_ShouldReturnEmpty()
    {
        var result = InvokeFormatCsvValue(null, typeof(string));
        Assert.Equal("", result);
    }

    [Fact]
    public void FormatCsvValue_WithNullNullableInt_ShouldReturnEmpty()
    {
        var result = InvokeFormatCsvValue(null, typeof(int?));
        Assert.Equal("", result);
    }

    [Fact]
    public void FormatCsvValue_WithGuid_ShouldReturnString()
    {
        var guid = Guid.Parse("12345678-1234-1234-1234-123456789012");
        var result = InvokeFormatCsvValue(guid, typeof(Guid));
        Assert.Equal("12345678-1234-1234-1234-123456789012", result);
    }

    #endregion

    #region EntityInfo测试

    [Fact]
    public void EntityInfo_ForSymbolEntity_ShouldHaveSymbolColumns()
    {
        var entityInfo = EntityInfo.GetEntityInfo<SymbolEntity>();

        var tagColumn = entityInfo.Columns.First(c => c.PropertyName == "Tag");
        Assert.True(tagColumn.QuestDbIsSymbol);

        var categoryColumn = entityInfo.Columns.First(c => c.PropertyName == "Category");
        Assert.True(categoryColumn.QuestDbIsSymbol);
    }

    [Fact]
    public void EntityInfo_ForNullableEntity_ShouldHaveCorrectNullability()
    {
        var entityInfo = EntityInfo.GetEntityInfo<NullableEntity>();

        var nameColumn = entityInfo.Columns.First(c => c.PropertyName == "Name");
        Assert.True(nameColumn.IsNullable);

        var ageColumn = entityInfo.Columns.First(c => c.PropertyName == "Age");
        Assert.True(ageColumn.IsNullable);

        var idColumn = entityInfo.Columns.First(c => c.PropertyName == "Id");
        Assert.False(idColumn.IsNullable);
    }

    [Fact]
    public void EntityInfo_ForJsonEntity_ShouldHaveJsonColumns()
    {
        var entityInfo = EntityInfo.GetEntityInfo<JsonEntity>();

        var dataColumn = entityInfo.Columns.First(c => c.PropertyName == "Data");
        Assert.True(dataColumn.IsJson);

        var tagsColumn = entityInfo.Columns.First(c => c.PropertyName == "Tags");
        Assert.True(tagsColumn.IsJson);
    }

    #endregion

    #region 辅助方法

    private static string InvokeEscapeCsvField(string field)
    {
        var method = typeof(QuestDbBulkCopy<TestEntity>).GetMethod("EscapeCsvField", BindingFlags.NonPublic | BindingFlags.Static);
        return (string)method!.Invoke(null, new object[] { field })!;
    }

    private static string InvokeFormatCsvValue(object? value, Type propertyType)
    {
        var formatMethod = typeof(QuestDbBulkCopy<TestEntity>).GetMethod("FormatCsvValue", BindingFlags.NonPublic | BindingFlags.Static);
        if (formatMethod != null)
        {
            EntityColumnInfo? col = null;

            var testEntityInfo = EntityInfo.GetEntityInfo<TestEntity>();
            col = testEntityInfo.Columns.FirstOrDefault(c =>
                c.PropertyInfo.PropertyType == propertyType ||
                Nullable.GetUnderlyingType(c.PropertyInfo.PropertyType) == propertyType ||
                Nullable.GetUnderlyingType(propertyType) == c.PropertyInfo.PropertyType);

            if (col == null)
            {
                var fullTypeEntityInfo = EntityInfo.GetEntityInfo<FullTypeEntity>();
                col = fullTypeEntityInfo.Columns.FirstOrDefault(c =>
                    c.PropertyInfo.PropertyType == propertyType ||
                    Nullable.GetUnderlyingType(c.PropertyInfo.PropertyType) == propertyType ||
                    Nullable.GetUnderlyingType(propertyType) == c.PropertyInfo.PropertyType);
            }

            if (col == null)
            {
                var nullableEntityInfo = EntityInfo.GetEntityInfo<NullableEntity>();
                col = nullableEntityInfo.Columns.FirstOrDefault(c =>
                    c.PropertyInfo.PropertyType == propertyType ||
                    Nullable.GetUnderlyingType(c.PropertyInfo.PropertyType) == propertyType ||
                    Nullable.GetUnderlyingType(propertyType) == c.PropertyInfo.PropertyType);
            }

            if (col == null)
            {
                col = testEntityInfo.Columns.First(c => c.PropertyInfo.PropertyType == typeof(string));
            }
            return (string)formatMethod.Invoke(null, new object[] { value, col })!;
        }
        return string.Empty;
    }

    #endregion

    #region 集成测试

    public static IEnumerable<object[]> GetQuestDbConnectionStrings()
    {
        var questDbConn = Environment.GetEnvironmentVariable("ORM_TEST_QUESTDB");
        if (!string.IsNullOrEmpty(questDbConn))
        {
            yield return [questDbConn];
        }
        else
        {
            yield return [string.Empty];
        }
    }

    [Theory]
    [MemberData(nameof(GetQuestDbConnectionStrings))]
    public async Task BulkInsert_WithRealConnection_ShouldSucceed(string connectionString)
    {
        if (string.IsNullOrEmpty(connectionString))
        {
            return;
        }

        var bulkCopy = new QuestDbBulkCopy<TestEntity>(connectionString);

        var entities = new List<TestEntity>();
        var baseTime = DateTime.UtcNow.AddHours(-1);
        for (int i = 0; i < 100; i++)
        {
            entities.Add(new TestEntity
            {
                Id = i,
                Name = $"test_{i}",
                Value = i * 1.5,
                Timestamp = baseTime.AddSeconds(i)
            });
        }

        var result = await bulkCopy
            .As("bulk_test_table")
            .BulkInsertAsync(entities);

        Assert.True(result >= 0);
    }

    [Theory]
    [MemberData(nameof(GetQuestDbConnectionStrings))]
    public async Task BulkInsert_WithLargeDataset_ShouldSucceed(string connectionString)
    {
        if (string.IsNullOrEmpty(connectionString))
        {
            return;
        }

        var bulkCopy = new QuestDbBulkCopy<TestEntity>(connectionString);

        var entities = new List<TestEntity>();
        var baseTime = DateTime.UtcNow.AddHours(-1);
        for (int i = 0; i < 100000; i++)
        {
            entities.Add(new TestEntity
            {
                Id = i,
                Name = $"test_{i}",
                Value = i * 1.5,
                Timestamp = baseTime.AddMilliseconds(i)
            });
        }

        var result = await bulkCopy.Page(2000)
            .As("large_bulk_test")
            .BulkInsertAsync(entities);

        Assert.True(result >= 0);
    }

    [Theory]
    [MemberData(nameof(GetQuestDbConnectionStrings))]
    public async Task BulkInsert_WithEmptyList_ShouldReturnZero(string connectionString)
    {
        if (string.IsNullOrEmpty(connectionString))
        {
            return;
        }

        var bulkCopy = new QuestDbBulkCopy<TestEntity>(connectionString);
        var entities = new List<TestEntity>();

        var result = await bulkCopy
            .As("empty_test_table")
            .BulkInsertAsync(entities);

        Assert.Equal(0, result);
    }

    [Theory]
    [MemberData(nameof(GetQuestDbConnectionStrings))]
    public async Task BulkInsert_WithSpecialCharacters_ShouldSucceed(string connectionString)
    {
        if (string.IsNullOrEmpty(connectionString))
        {
            return;
        }

        var bulkCopy = new QuestDbBulkCopy<TestEntity>(connectionString);

        var entities = new List<TestEntity>
        {
            new TestEntity { Id = 1, Name = "test,with\"comma", Value = 1.0, Timestamp = DateTime.UtcNow },
            new TestEntity { Id = 2, Name = "test\nnewline", Value = 2.0, Timestamp = DateTime.UtcNow },
            new TestEntity { Id = 3, Name = "test\"quote", Value = 3.0, Timestamp = DateTime.UtcNow },
            new TestEntity { Id = 4, Name = "test\r\ncrlf", Value = 4.0, Timestamp = DateTime.UtcNow },
        };

        var result = await bulkCopy
            .As("special_char_test")
            .BulkInsertAsync(entities);

        Assert.True(result >= 0);
    }

    [Theory]
    [MemberData(nameof(GetQuestDbConnectionStrings))]
    public async Task BulkInsert_WithNullableValues_ShouldSucceed(string connectionString)
    {
        if (string.IsNullOrEmpty(connectionString))
        {
            return;
        }

        var bulkCopy = new QuestDbBulkCopy<NullableEntity>(connectionString);

        var entities = new List<NullableEntity>
        {
            new NullableEntity { Id = 1, Name = "full", Age = 25, Score = 95.5, IsActive = true, CreatedAt = DateTime.UtcNow },
            new NullableEntity { Id = 2, Name = null, Age = null, Score = null, IsActive = null, CreatedAt = null },
            new NullableEntity { Id = 3, Name = "partial", Age = 30, Score = null, IsActive = false, CreatedAt = DateTime.UtcNow },
        };

        var result = await bulkCopy
            .As("nullable_test_table")
            .BulkInsertAsync(entities);

        Assert.True(result >= 0);
    }

    [Theory]
    [MemberData(nameof(GetQuestDbConnectionStrings))]
    public async Task BulkInsert_WithFullTypes_ShouldSucceed(string connectionString)
    {
        if (string.IsNullOrEmpty(connectionString))
        {
            return;
        }

        var bulkCopy = new QuestDbBulkCopy<FullTypeEntity>(connectionString);

        var entities = new List<FullTypeEntity>
        {
            new FullTypeEntity
            {
                Id = 1,
                StringValue = "test",
                IntValue = 42,
                LongValue = 123456789012L,
                DoubleValue = 123.456,
                FloatValue = 78.9f,
                DecimalValue = 99.99m,
                BoolValue = true,
                DateTimeValue = DateTime.UtcNow,
                DateTimeOffsetValue = DateTimeOffset.UtcNow,
                NullableIntValue = 100,
                NullableDateTimeValue = DateTime.UtcNow,
            },
        };

        var result = await bulkCopy
            .As("full_type_test_table")
            .BulkInsertAsync(entities);

        Assert.True(result >= 0);
    }

    [Theory]
    [MemberData(nameof(GetQuestDbConnectionStrings))]
    public async Task BulkInsert_WithJsonColumns_ShouldSucceed(string connectionString)
    {
        if (string.IsNullOrEmpty(connectionString))
        {
            return;
        }

        var bulkCopy = new QuestDbBulkCopy<JsonEntity>(connectionString);

        var entities = new List<JsonEntity>
        {
            new JsonEntity
            {
                Id = 1,
                Data = new Dictionary<string, object> { ["key"] = "value", ["number"] = 123 },
                Tags = new List<int> { 1, 2, 3 },
                Timestamp = DateTime.UtcNow,
            },
        };

        var result = await bulkCopy
            .As("json_test_table")
            .BulkInsertAsync(entities);

        Assert.True(result >= 0);
    }

    [Theory]
    [MemberData(nameof(GetQuestDbConnectionStrings))]
    public async Task BulkInsert_WithBatchSize_ShouldSucceed(string connectionString)
    {
        if (string.IsNullOrEmpty(connectionString))
        {
            return;
        }

        var bulkCopy = new QuestDbBulkCopy<TestEntity>(connectionString);
        bulkCopy.BatchSize = 50;

        var entities = new List<TestEntity>();
        var baseTime = DateTime.UtcNow.AddHours(-1);
        for (int i = 0; i < 200; i++)
        {
            entities.Add(new TestEntity
            {
                Id = i,
                Name = $"test_{i}",
                Value = i * 1.5,
                Timestamp = baseTime.AddSeconds(i)
            });
        }

        var result = await bulkCopy
            .As("batch_size_test")
            .BulkInsertAsync(entities);

        Assert.True(result >= 0);
    }

    #endregion
}
