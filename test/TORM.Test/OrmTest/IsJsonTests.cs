using Npgsql;

using NpgsqlTypes;

using System.Text.Json;

using Xunit;

using DatabaseType = TORM.DatabaseType;

namespace TGateway.Test.OrmTest;

public class IsJsonTests : OrmTestBase
{
    #region Attribute & EntityInfo

    [Fact]
    public void IsJson_Attribute_DefaultFalse()
    {
        var attr = new OrmColumnAttribute();
        Assert.False(attr.IsJson);
    }

    [Fact]
    public void IsJson_Attribute_CanSetTrue()
    {
        var attr = new OrmColumnAttribute { IsJson = true };
        Assert.True(attr.IsJson);
    }

    [Fact]
    public void IsJson_EntityInfo_ReflectsAttribute()
    {
        var info = EntityInfo.GetEntityInfo<TestJsonEntity>();
        var payloadCol = info.Columns.First(c => c.PropertyName == "Payload");
        var tagsCol = info.Columns.First(c => c.PropertyName == "Tags");
        var nameCol = info.Columns.First(c => c.PropertyName == "Name");

        Assert.True(payloadCol.IsJson);
        Assert.True(tagsCol.IsJson);
        Assert.False(nameCol.IsJson);
    }

    #endregion

    #region IsJson Insertable

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void IsJson_Insertable_ToSqlString_ContainsJsonColumns(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var entity = new TestJsonEntity
        {
            Id = 1,
            Name = "test",
            Payload = new JsonPayload { Key = "k1", Value = 42 },
            Tags = [1, 2, 3]
        };
        var (sql, parameters) = db.Insertable(entity).ToSql();
        Assert.Contains(db.DbProvider.QuoteName("Payload"), sql);
        Assert.Contains(db.DbProvider.QuoteName("Tags"), sql);

        var payloadParam = parameters.First(p => p.Key.Contains("Payload"));
        Assert.IsType<string>(payloadParam.Value);
        var deserialized = JsonSerializer.Deserialize<JsonPayload>((string)payloadParam.Value);
        Assert.NotNull(deserialized);
        Assert.Equal("k1", deserialized.Key);
        Assert.Equal(42, deserialized.Value);

        var tagsParam = parameters.First(p => p.Key.Contains("Tags"));
        Assert.IsType<string>(tagsParam.Value);
        var tagsList = JsonSerializer.Deserialize<List<int>>((string)tagsParam.Value);
        Assert.Equal([1, 2, 3], tagsList);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void IsJson_Insertable_NullJsonValue_HandledCorrectly(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var entity = new TestJsonEntity { Id = 1, Name = "test", Payload = null, Tags = null };
        var (_, parameters) = db.Insertable(entity).ToSql();

        var payloadParam = parameters.First(p => p.Key.Contains("Payload"));
        Assert.True(payloadParam.Value is null or DBNull);
    }

    /// <summary>
    /// 验证 PostgreSQL 批量插入会为 JSON 列绑定 jsonb 参数类型。
    /// </summary>
    [Fact]
    public void IsJson_PostgreSqlInsertable_BindsJsonbParameters()
    {
        using var db = CreateNoConnectionStringClient(DatabaseType.PostgreSql);
        var insertable = db.InsertableRange(new[]
        {
            new TestJsonEntity
            {
                Id = 1,
                Name = "test-1",
                Payload = new JsonPayload { Key = "k1", Value = 42 },
                Tags = [1, 2, 3]
            },
            new TestJsonEntity
            {
                Id = 2,
                Name = "test-2",
                Payload = new JsonPayload { Key = "k2", Value = 43 },
                Tags = [4, 5, 6]
            }
        }).BatchSize(2);
        insertable.SetUseParameterized();
        Assert.True(insertable.UseParameterized);
        var (sql, values) = insertable.ToSqlList().Single();
        var (_, parameters) = insertable.ToSqlString(sql, values);

        var jsonParameters = parameters.Where(parameter =>
            parameter.ParameterName.Contains("Payload", StringComparison.OrdinalIgnoreCase)
            || parameter.ParameterName.Contains("Tags", StringComparison.OrdinalIgnoreCase));
        var jsonParameterList = jsonParameters.ToList();
        Assert.Equal(4, jsonParameterList.Count);
        Assert.All(jsonParameterList, parameter =>
            Assert.Equal(NpgsqlDbType.Jsonb, Assert.IsType<NpgsqlParameter>(parameter).NpgsqlDbType));

        var nameParameters = parameters.Where(parameter =>
            parameter.ParameterName.Contains("Name", StringComparison.OrdinalIgnoreCase));
        var nameParameterList = nameParameters.ToList();
        Assert.Equal(2, nameParameterList.Count);
        Assert.All(nameParameterList, parameter =>
            Assert.NotEqual(NpgsqlDbType.Jsonb, Assert.IsType<NpgsqlParameter>(parameter).NpgsqlDbType));
    }

    #endregion

    #region IsJson Updatable

    /// <summary>批量更新与捕获值 SET 均须把列身份传到最终 Npgsql 参数，空值也保留 jsonb 类型。</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void IsJson_PostgreSqlBatchUpdate_ShouldBindColumnTypes(bool setValues)
    {
        using var db = CreateNoConnectionStringClient(DatabaseType.PostgreSql);
        var rows = new[]
        {
            new TestJsonEntity { Id = 1, Name = "first", Payload = new JsonPayload { Key = "k", Value = 1 }, Tags = [1] },
            new TestJsonEntity { Id = 2, Name = "second", Payload = null, Tags = null }
        };
        var update = db.UpdatableRange(rows);
        if (setValues)
        {
            var payload = rows[0].Payload;
            update.SetColumns(row => new TestJsonEntity { Payload = payload });
        }
        var (sql, values) = update.ToSqlList().Single();
        var (_, parameters) = update.ToSqlString(sql, values);
        var jsonParameters = parameters.Where(parameter => parameter.ParameterName.Contains("Payload", StringComparison.Ordinal)
            || parameter.ParameterName.Contains("Tags", StringComparison.Ordinal)).ToArray();
        Assert.Equal(setValues ? 2 : 4, jsonParameters.Length);
        Assert.All(jsonParameters, parameter => Assert.Equal(NpgsqlDbType.Jsonb, Assert.IsType<NpgsqlParameter>(parameter).NpgsqlDbType));
        var (_, freeParameters) = update.ToSqlString("SELECT @Payload", new Dictionary<string, object?> { ["@Payload"] = "text" });
        Assert.NotEqual(NpgsqlDbType.Jsonb, Assert.IsType<NpgsqlParameter>(Assert.Single(freeParameters)).NpgsqlDbType);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void IsJson_Updatable_ToSqlString_SerializesJsonParams(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var entity = new TestJsonEntity
        {
            Id = 1,
            Name = "updated",
            Payload = new JsonPayload { Key = "k2", Value = 99 },
            Tags = [10, 20]
        };
        var (sql, parameters) = db.Updatable(entity).ToSql();
        Assert.Contains(db.DbProvider.QuoteName("Payload"), sql);

        var payloadParam = parameters.FirstOrDefault(p => p.Key.Contains("Payload"));
        Assert.IsType<string>(payloadParam.Value);
    }

    #endregion

    #region IsJson CodeFirst

    [Fact]
    public async Task IsJson_CodeFirst_CreatesTableWithJsonColumn()
    {
        var dbPath = Path.Combine(Path.GetTempPath(), $"json_test_{Guid.NewGuid():N}.db");
        try
        {
            using var db = new OrmClient(new ConnectionConfig
            {
                DatabaseType = DatabaseType.Sqlite,
                ConnectionString = $"Data Source={dbPath}",
            });
            await db.CodeFirst!.InitTableAsync<TestJsonEntity>();
            Assert.True(await db.CodeFirst!.TableExistsAsync<TestJsonEntity>());

            var columns = await db.DbMaintenance!.GetColumnInfosAsync("test_json_entity");
            var payloadCol = columns.First(c => string.Equals(c.ColumnName, "Payload", StringComparison.OrdinalIgnoreCase));
            Assert.Equal("TEXT", payloadCol.DbTypeName, ignoreCase: true);
        }
        finally
        {
            if (File.Exists(dbPath)) try { File.Delete(dbPath); } catch { }
        }
    }

    #endregion

    #region IsJson End-to-End (Insert + Query)

    [Fact]
    public async Task IsJson_EndToEnd_InsertAndQuery()
    {
        var dbPath = Path.Combine(Path.GetTempPath(), $"json_e2e_{Guid.NewGuid():N}.db");
        try
        {
            using var db = new OrmClient(new ConnectionConfig
            {
                DatabaseType = DatabaseType.Sqlite,
                ConnectionString = $"Data Source={dbPath}",
            });
            await db.CodeFirst!.InitTableAsync<TestJsonEntity>();

            var entity = new TestJsonEntity
            {
                Id = 1,
                Name = "test",
                Payload = new JsonPayload { Key = "hello", Value = 123 },
                Tags = [5, 10, 15]
            };
            await db.Insertable(entity).ExecuteAsync();

            var result = await db.Queryable<TestJsonEntity>().FirstAsync();
            Assert.NotNull(result);
            Assert.Equal(1, result.Id);
            Assert.Equal("test", result.Name);

            Assert.NotNull(result.Payload);
            Assert.Equal("hello", result.Payload!.Key);
            Assert.Equal(123, result.Payload.Value);

            Assert.NotNull(result.Tags);
            Assert.Equal([5, 10, 15], result.Tags);
        }
        finally
        {
            if (File.Exists(dbPath)) try { File.Delete(dbPath); } catch { }
        }
    }

    [Fact]
    public async Task IsJson_EndToEnd_UpdateAndQuery()
    {
        var dbPath = Path.Combine(Path.GetTempPath(), $"json_upd_{Guid.NewGuid():N}.db");
        try
        {
            using var db = new OrmClient(new ConnectionConfig
            {
                DatabaseType = DatabaseType.Sqlite,
                ConnectionString = $"Data Source={dbPath}",
            });
            await db.CodeFirst!.InitTableAsync<TestJsonEntity>();

            var entity = new TestJsonEntity
            {
                Id = 1,
                Name = "original",
                Payload = new JsonPayload { Key = "a", Value = 1 },
                Tags = [1]
            };
            await db.Insertable(entity).ExecuteAsync();

            entity.Name = "modified";
            entity.Payload = new JsonPayload { Key = "b", Value = 2 };
            entity.Tags = [2, 3];
            await db.Updatable(entity).ExecuteAsync();

            var result = await db.Queryable<TestJsonEntity>().FirstAsync();
            Assert.NotNull(result);
            Assert.Equal("modified", result.Name);
            Assert.Equal("b", result.Payload!.Key);
            Assert.Equal(2, result.Payload.Value);
            Assert.Equal([2, 3], result.Tags);
        }
        finally
        {
            if (File.Exists(dbPath)) try { File.Delete(dbPath); } catch { }
        }
    }

    #endregion

    #region IsJson DbBind

    [Fact]
    public void IsJson_DbBind_GetJsonDbTypeName_Sqlite_ReturnsText()
    {
        using var db = CreateNoConnectionStringClient(DatabaseType.Sqlite);
        Assert.Equal("TEXT", db.DbProvider.DbBind.GetJsonDbTypeName());
    }

    [Fact]
    public void IsJson_DbBind_GetJsonDbTypeName_MySql_ReturnsJson()
    {
        using var db = CreateNoConnectionStringClient(DatabaseType.MySql);
        Assert.Equal("JSON", db.DbProvider.DbBind.GetJsonDbTypeName());
    }

    [Fact]
    public void IsJson_DbBind_GetJsonDbTypeName_PostgreSql_ReturnsJsonb()
    {
        using var db = CreateNoConnectionStringClient(DatabaseType.PostgreSql);
        Assert.Equal("jsonb", db.DbProvider.DbBind.GetJsonDbTypeName());
    }

    /// <summary>SQL Server 使用 Unicode 大文本保存 JSON，覆盖中文和代理项的存储要求。</summary>
    [Fact]
    public void IsJson_DbBind_GetJsonDbTypeName_SqlServer_ReturnsUnicodeText()
    {
        using var db = CreateNoConnectionStringClient(DatabaseType.SqlServer);
        Assert.Equal("nvarchar(max)", db.DbProvider.DbBind.GetJsonDbTypeName());
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void IsJson_DbBind_SerializeJsonValue_SerializesObject(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var payload = new JsonPayload { Key = "test", Value = 42 };
        var result = db.DbProvider.DbBind.SerializeJsonValue(payload);
        Assert.IsType<string>(result);
        var deserialized = JsonSerializer.Deserialize<JsonPayload>((string)result!);
        Assert.Equal("test", deserialized!.Key);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void IsJson_DbBind_SerializeJsonValue_NullReturnsDbNull(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var result = db.DbProvider.DbBind.SerializeJsonValue(null);
        Assert.Equal(DBNull.Value, result);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void IsJson_DbBind_DeserializeJsonValue_DeserializesCorrectly(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var json = "{\"Key\":\"abc\",\"Value\":7}";
        var result = db.DbProvider.DbBind.DeserializeJsonValue(json, typeof(JsonPayload));
        Assert.IsType<JsonPayload>(result);
        var payload = (JsonPayload)result;
        Assert.Equal("abc", payload.Key);
        Assert.Equal(7, payload.Value);
    }

    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void IsJson_DbBind_DeserializeJsonValue_NullReturnsNull(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var result = db.DbProvider.DbBind.DeserializeJsonValue(null, typeof(JsonPayload));
        Assert.Null(result);
    }

    #endregion
}
