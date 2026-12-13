using QuestDbDriver;

using System.Text.Json.Nodes;

using TORM.QuestDb;

using Xunit;

namespace TGateway.Test.QuestDbTests;

/// <summary>以生产客户端贯通分页及目录，模拟与真实 QuestDB 使用相同结果断言。</summary>
public sealed class QuestDbQueryServicesTests
{
    /// <summary>首、后页各读一行重叠探针，实际返回行验证 LIMIT 的第二项不是行数。</summary>
    [Fact]
    public async Task PagedRowsMatchExclusiveRange()
    {
        await using var server = new QuestDbQueryFixture(true,
            """{"columns":[{"name":"x","type":"LONG"}],"dataset":[[1],[2],[3]]}""",
            """{"columns":[{"name":"x","type":"LONG"}],"dataset":[[3],[4],[5]]}""");
        using var client = new QuestDbClient(new ConnectionStringBuilder(server.ConnectionString));
        var first = await client.QueryRowsAsync(QuestDbSqlBuilder.Instance.BuildPagedQuery("SELECT x FROM long_sequence(6) ORDER BY x", 3, 0), 3);
        var second = await client.QueryRowsAsync(QuestDbSqlBuilder.Instance.BuildPagedQuery("SELECT x FROM long_sequence(6) ORDER BY x", 3, 2), 3);
        Assert.Equal(new object?[] { 1L, 2L, 3L }, first.Rows.Select(row => row[0]));
        Assert.Equal(new object?[] { 3L, 4L, 5L }, second.Rows.Select(row => row[0]));
        Assert.EndsWith("LIMIT 2, 5", server.Queries[1], StringComparison.Ordinal);
    }

    /// <summary>目录必须使用每表带参的函数并引用关键字列；总限额覆盖合并后的结果。</summary>
    [Fact]
    public async Task MetadataUsesTableFunctionAndGlobalBudget()
    {
        await using var server = new QuestDbQueryFixture(true,
            """{"columns":[{"name":"table_name","type":"STRING"}],"dataset":[["PumpSeries"]]}""",
            """{"columns":[{"name":"table_name","type":"STRING"},{"name":"column","type":"STRING"},{"name":"type","type":"STRING"}],"dataset":[["PumpSeries","sample_time","TIMESTAMP"],["PumpSeries","pump_code","SYMBOL"],["PumpSeries","area","SYMBOL"]]}""");
        using var client = new QuestDbClient(new ConnectionStringBuilder(server.ConnectionString));
        var tables = new QuestDbTableClient(client);
        Assert.Contains((await tables.GetTablesAsync(100)).Rows, row => Equals(row[0], "PumpSeries"));
        var columns = await tables.GetColumnsAsync(["PumpSeries", "PumpSeries"], 3);
        Assert.Equal(new object?[] { "sample_time", "pump_code", "area" }, columns.Rows.Select(row => row[1]));
        Assert.All(columns.Rows, row => Assert.Equal("PumpSeries", row[0]));
        Assert.Equal("TIMESTAMP", columns.Rows[0][2]);
        Assert.Equal(typeof(DateTime), QuestDbTableClient.GetClrType((string)columns.Rows[0][2]!));
        Assert.Equal(typeof(string), QuestDbTableClient.GetClrType((string)columns.Rows[1][2]!));
        Assert.Contains("\"column\", type FROM table_columns('PumpSeries') UNION ALL", server.Queries[1], StringComparison.Ordinal);
        Assert.EndsWith("LIMIT 0, 3", server.Queries[1], StringComparison.Ordinal);
        Assert.Empty((await tables.GetColumnsAsync([], 3)).Rows);
        Assert.Equal(2, server.Queries.Count);
    }

    /// <summary>同一表的两份目录模拟两个宽表，第二份仍必须获得自己的字段预算。</summary>
    [Fact]
    public async Task MetadataPerTableBudgetPreservesFollowingCatalogs()
    {
        await using var server = new QuestDbQueryFixture(true,
            """{"columns":[{"name":"table_name"},{"name":"column"},{"name":"type"}],"dataset":[["PumpSeries","sample_time","TIMESTAMP"],["PumpSeries","pump_code","SYMBOL"],["PumpSeries","sample_time","TIMESTAMP"],["PumpSeries","pump_code","SYMBOL"]]}""",
            """{"columns":[{"name":"table_name"},{"name":"column"},{"name":"type"}],"dataset":[["PumpSeries","sample_time","TIMESTAMP"],["PumpSeries","pump_code","SYMBOL"],["PumpSeries","sample_time","TIMESTAMP"]]}""");
        using var client = new QuestDbClient(new ConnectionStringBuilder(server.ConnectionString));
        var tables = new QuestDbTableClient(client);
        var result = await tables.GetColumnsAsync(["PumpSeries", "PumpSeries"], 4, maxRowsPerTable: 2);
        Assert.Equal(new object?[] { "sample_time", "pump_code", "sample_time", "pump_code" }, result.Rows.Select(row => row[1]));
        var limited = await tables.GetColumnsAsync(["PumpSeries", "PumpSeries"], 3, maxRowsPerTable: 2);
        Assert.Equal(new object?[] { "sample_time", "pump_code", "sample_time" }, limited.Rows.Select(row => row[1]));
        Assert.All(server.Queries, sql => Assert.Equal(2, sql.Split("LIMIT 0, 2", StringSplitOptions.None).Length - 1));
        Assert.EndsWith("LIMIT 0, 3", server.Queries[1], StringComparison.Ordinal);
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => tables.GetColumnsAsync([], 3, maxRowsPerTable: 0));
    }

    /// <summary>HTTP JSON 边界保留大整数、小数、空值与复杂结构，并拒绝超出请求限额的响应。</summary>
    [Fact]
    public async Task QueryRowsKeepsTypesNullsAndBounds()
    {
        await using var server = new QuestDbQueryFixture(false,
            """{"columns":[{"name":"i"},{"name":"d"},{"name":"b"},{"name":"n"},{"name":"o"}],"dataset":[[9223372036854775807,1.234567890123456789,true,null,{"a":[1]}]]}""",
            """{"columns":[{"name":"i","type":"LONG"}],"dataset":[[1],[2]]}""",
            """{"columns":[{"name":"i","type":"LONG"}],"dataset":[]}""",
            """{"error":"query rejected"}""");
        using var client = new QuestDbClient(new ConnectionStringBuilder(server.ConnectionString));
        var row = Assert.Single((await client.QueryRowsAsync("SELECT 1", 1)).Rows);
        Assert.Equal(long.MaxValue, Assert.IsType<long>(row[0]));
        Assert.Equal(1.234567890123456789m, Assert.IsType<decimal>(row[1]));
        Assert.True(Assert.IsType<bool>(row[2]));
        Assert.Null(row[3]);
        Assert.Equal(1, Assert.IsType<JsonObject>(row[4])["a"]![0]!.GetValue<int>());
        await Assert.ThrowsAsync<InvalidOperationException>(() => client.QueryRowsAsync("SELECT 1", 1));
        var empty = await client.QueryRowsAsync("SELECT 1 WHERE 1=0", 1);
        Assert.Equal(["i"], empty.Columns);
        Assert.Empty(empty.Rows);
        await Assert.ThrowsAsync<QuestDbException>(() => client.QueryRowsAsync("SELECT invalid", 1));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => client.QueryRowsAsync("SELECT 1", 0));
    }
}
