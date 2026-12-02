using TORM.IoTDB;

using Xunit;

namespace TGateway.Test.IoTdbTests;

/// <summary>通过真实原生服务核对空值位置、时间列及多种读取入口的列对应关系。</summary>
[Trait("Category", "ExternalDatabase")]
public sealed class IoTdbNativeColumnTests
{
    /// <summary>空值不能挤掉后续字段或被误认成原生时间戳；跨抓取保持列序，清理不继承测试取消。</summary>
    [Theory]
    [InlineData("Tree", "Materialized")]
    [InlineData("Tree", "Streaming")]
    [InlineData("Table", "Materialized")]
    [InlineData("Table", "Streaming")]
    [InlineData("Table", "Mapped")]
    public async Task NativeReadersPreserveSparseColumnsAndTimestampTypes(string model, string reader)
    {
        var endpoint = Environment.GetEnvironmentVariable("TORM_TEST_IOTDB_BASE");
        Assert.SkipWhen(string.IsNullOrWhiteSpace(endpoint), "Set TORM_TEST_IOTDB_BASE to an isolated IoTDB Native server.");
        var token = TestContext.Current.CancellationToken;
        var tree = model == "Tree";
        var database = "native_nulls_" + Guid.NewGuid().ToString("N");
        var nativeDatabase = tree ? "root." + database : database;
        var connectionString = endpoint + ";FetchSize=2" + (tree ? $";Model=Tree;RootPath={nativeDatabase}" : $";Model=Table;Database={database}");
        await using var client = new IoTdbClient(connectionString);
        var table = nativeDatabase + ".readings";
        try
        {
            await client.InitDatabaseAsync(token);
            await client.ExecuteNonQueryAsync(tree
                ? $"CREATE ALIGNED TIMESERIES {table} (a INT64,b TEXT,c DOUBLE,d BOOLEAN,anchor INT64)"
                : $"CREATE TABLE {table} (device_id STRING TAG,a INT64 FIELD,b STRING FIELD,c DOUBLE FIELD,d BOOLEAN FIELD)", token);
            var values = new object?[][]
            {
                [11L, "full", 1.25, true],
                [null, "first-null", 2.25, false],
                [33L, null, 3.25, true],
                [44L, "last-null", 4.25, null],
                [null, null, null, null]
            };
            var literals = new[] { "11,'full',1.25,true", "null,'first-null',2.25,false", "33,null,3.25,true", "44,'last-null',4.25,null", "null,null,null,null" };
            for (var index = 0; index < literals.Length; index++)
                await client.ExecuteNonQueryAsync(tree
                    ? $"INSERT INTO {table}(timestamp,a,b,c,d,anchor) ALIGNED VALUES ({index + 1},{literals[index]},{100 + index})"
                    : $"INSERT INTO {table}(time,device_id,a,b,c,d) VALUES ({index + 1},'device-a',{literals[index]})", token);
            var query = tree ? $"SELECT a,b,c,d,anchor FROM {table} ORDER BY time" : $"SELECT a,b,c,d,time,device_id FROM {table} ORDER BY time";
            var columns = tree ? new[] { "Time", table + ".a", table + ".b", table + ".c", table + ".d", table + ".anchor" } : ["a", "b", "c", "d", "time", "device_id"];
            if (reader == "Materialized")
            {
                var materialized = await client.ExecuteQueryAsync(query, token);
                Assert.Equal(columns, materialized.Columns);
                Verify(materialized.Rows.Select(row => columns.Select(column => row[column]).ToArray()).ToArray());
            }
            else if (reader == "Streaming")
            {
                var streamed = new List<object?[]>();
                await foreach (var row in client.ExecuteQueryRowsAsync(query, token))
                {
                    Assert.Equal(columns, row.Keys);
                    streamed.Add(columns.Select(column => row[column]).ToArray());
                }
                Verify(streamed);
            }
            else
                Verify(await client.Table.ExecuteMappedQueryAsync(query, BuildMapper, token));
            if (!tree && reader == "Mapped")
            {
                var aliases = await client.Table.ExecuteMappedQueryAsync($"SELECT a AS repeated,c AS repeated FROM {table} ORDER BY time", BuildMapper, token);
                Assert.Equal(values.Length, aliases.Count);
                for (var index = 0; index < aliases.Count; index++)
                    Assert.Equal(new[] { values[index][0], values[index][2] }, aliases[index]);
            }
            if (tree && reader == "Materialized")
            {
                var metadata = await client.ExecuteQueryAsync($"SHOW TIMESERIES {nativeDatabase}.**", token);
                Assert.Equal(5, metadata.Rows.Count);
                var field = Assert.Single(metadata.Rows, row => Equals(row["Timeseries"], table + ".a"));
                Assert.Null(field["Alias"]);
                Assert.Equal(nativeDatabase, field["Database"]);
                Assert.Equal("INT64", field["DataType"]);
            }

            /// <summary>映射工厂只捕获查询列数，返回独立行数组，避免复用当前行视图泄漏可变状态。</summary>
            static Func<IoTdbRowView, object?[]> BuildMapper(IReadOnlyList<string> names)
            {
                return Map;

                /// <summary>在当前游标行有效期间按完整列序复制所有值，包含空值与时间字段。</summary>
                object?[] Map(IoTdbRowView view)
                {
                    var result = new object?[names.Count];
                    for (var ordinal = 0; ordinal < result.Length; ordinal++) result[ordinal] = view.GetValue(ordinal);
                    return result;
                }
            }

            /// <summary>每一行独立核对所有字段，保留树模型补充时间与表模型原生整数时间的既有类型。</summary>
            void Verify(IReadOnlyList<object?[]> rows)
            {
                Assert.Equal(values.Length, rows.Count);
                for (var index = 0; index < rows.Count; index++)
                {
                    Assert.Equal(columns.Length, rows[index].Length);
                    for (var field = 0; field < values[index].Length; field++) Assert.Equal(values[index][field], rows[index][field + (tree ? 1 : 0)]);
                    if (tree)
                    {
                        var timestamp = Assert.IsType<DateTime>(rows[index][0]);
                        Assert.Equal(DateTimeKind.Utc, timestamp.Kind);
                        Assert.Equal(DateTimeOffset.FromUnixTimeMilliseconds(index + 1).UtcDateTime, timestamp);
                        Assert.Equal(100L + index, Assert.IsType<long>(rows[index][5]));
                    }
                    else
                    {
                        Assert.Equal(index + 1L, Assert.IsType<long>(rows[index][4]));
                        Assert.Equal("device-a", rows[index][5]);
                    }
                }
            }
        }
        finally
        {
            await client.ExecuteNonQueryAsync(tree ? $"DELETE DATABASE {nativeDatabase}" : $"DROP DATABASE IF EXISTS {nativeDatabase}", CancellationToken.None);
        }
    }
}
