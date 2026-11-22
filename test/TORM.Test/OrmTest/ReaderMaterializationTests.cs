using TORM;

using Xunit;

namespace TGateway.Test.OrmTest;

/// <summary>相同实体映射面对不同结果列类型和列顺序时，读取计划不能跨结果集错误复用。</summary>
public sealed class ReaderMaterializationTests : OrmTestBase
{
    /// <summary>整数枚举在 int、bigint、文本和 NULL 间切换，并同时验证列表及流式读取。</summary>
    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task ResultTypesAndOrdinalsDoNotLeakAcrossQueries(DatabaseType dbType, string connectionString)
    {
        using var db = await CreateClient(dbType, connectionString);
        var table = "reader_types_" + Guid.NewGuid().ToString("N");
        var quotedTable = db.DbProvider.QuoteName(table);
        var id = db.DbProvider.QuoteName("Id");
        var state = db.DbProvider.QuoteName("State");
        try
        {
            foreach (var columnType in new[] { "integer", "bigint", "varchar(32)", "integer" })
            {
                await db.Ado.ExecuteNonQueryAsync($"CREATE TABLE {quotedTable} ({id} integer NOT NULL, {state} {columnType} NULL)");
                var value = columnType == "bigint" ? "4294967297" : columnType == "varchar(32)" ? "'Initial'" : "1";
                await db.Ado.ExecuteNonQueryAsync($"INSERT INTO {quotedTable} ({id},{state}) VALUES (1,{value}),(2,NULL)");
                var expected = columnType == "varchar(32)" ? BulkStreamingState.Initial : (BulkStreamingState)1;
                var query = db.Queryable<BulkStreamingRecord>().As(table).Select("State", "Id").OrderBy(row => row.Id);
                var rows = await query.ToListAsync();
                Assert.Equal(2, rows.Count);
                Assert.Equal(1, rows[0].Id);
                Assert.Equal(expected, rows[0].State);
                Assert.Equal(2, rows[1].Id);
                Assert.Null(rows[1].State);
                var index = 0;
                await foreach (var row in query.ToAsyncEnumerable())
                {
                    Assert.Equal(rows[index].Id, row.Id);
                    Assert.Equal(rows[index].State, row.State);
                    index++;
                }
                Assert.Equal(rows.Count, index);
                await db.DbMaintenance!.DropTableAsync(table);
            }
        }
        finally { await db.DbMaintenance!.DropTableAsync(table); }
    }
}
