using Npgsql;

using NpgsqlTypes;

using System.Data.Common;

using Xunit;

using DatabaseType = TORM.DatabaseType;

namespace TGateway.Test.OrmTest;

/// <summary>带数字与下划线的映射列不能被批次参数名的行号解释改变身份。</summary>
public sealed class MappedParameterColumnTests : OrmTestBase
{
    /// <summary>批量插入和更新的最终参数均按显式列身份绑定，JSON 空值也必须保留类型。</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BatchWrites_PreserveMappedColumnIdentity(bool update)
    {
        using var db = CreateNoConnectionStringClient(DatabaseType.PostgreSql);
        MappedJsonColumns[] rows = [
            new() { Id = 1, Payload2_1 = new() { ["value"] = 7 }, Text2_1 = "first" },
            new() { Id = 2, Payload2_1 = null, Text2_1 = "second" }
        ];
        DbParameter[] parameters;
        if (update)
        {
            var command = db.UpdatableRange(rows);
            var (sql, values) = command.ToSqlList().Single();
            (_, parameters) = command.ToSqlString(sql, values);
        }
        else
        {
            var command = db.InsertableRange(rows).BatchSize(2);
            var (sql, values) = command.ToSqlList().Single();
            (_, parameters) = command.ToSqlString(sql, values);
        }
        var jsonParameters = parameters.Where(item => item.ParameterName.Contains("payload_2_1", StringComparison.Ordinal)).ToArray();
        Assert.Equal(2, jsonParameters.Length);
        Assert.All(jsonParameters, item => Assert.Equal(NpgsqlDbType.Jsonb, Assert.IsType<NpgsqlParameter>(item).NpgsqlDbType));
        var textParameters = parameters.Where(item => item.ParameterName.Contains("text_2_1", StringComparison.Ordinal)).ToArray();
        Assert.Equal(2, textParameters.Length);
        Assert.All(textParameters, item => Assert.NotEqual(NpgsqlDbType.Jsonb, Assert.IsType<NpgsqlParameter>(item).NpgsqlDbType));
    }

    /// <summary>测试实体只承载精确映射名，区分 JSON 列和普通文本列。</summary>
    public sealed class MappedJsonColumns
    {
        /// <summary>写入定位所用的主键。</summary>
        [OrmColumn(IsPrimaryKey = true)]
        public int Id { get; set; }
        /// <summary>下划线和数字属于列名，不是参数行号。</summary>
        [OrmColumn(ColumnName = "payload_2_1", IsJson = true, IsNullable = NullableState.Nullable)]
        public Dictionary<string, int>? Payload2_1 { get; set; }
        /// <summary>相似命名的普通列不得继承 JSON 元数据。</summary>
        [OrmColumn(ColumnName = "text_2_1", IsNullable = NullableState.Nullable)]
        public string? Text2_1 { get; set; }
    }
}
