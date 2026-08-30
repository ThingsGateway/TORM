using System.Reflection;
using System.Runtime.CompilerServices;

using Apache.IoTDB.DataStructure;
using TDengine.Driver;
using Xunit;

using TORM.IoTDB;
using TORM.TaosData;

using DatabaseType = TORM.DatabaseType;

namespace ThingsGatewayRuntime.Test.OrmTest;

/// <summary>
/// 覆盖本轮热点修复的边界、方言和低分配回归门禁。
/// </summary>
public sealed class PerformanceFixTests : OrmTestBase
{
    /// <summary>
    /// 验证空实体集合不会触发分表路由查询。
    /// </summary>
    [Fact]
    public async Task SplitTable_EmptyEntityCollection_DoesNotQueryTables()
    {
        await using var db = CreateSqliteClient();
        db.RowCountSplitTableService = new RowCountSplitTableService(2);
        var queryCount = 0;
        db.Aop.OnLogExecuting = (sql, _) =>
        {
            if (sql.Contains("SELECT", StringComparison.OrdinalIgnoreCase))
                queryCount++;
        };

        var affected = await db.UpdatableRange(Array.Empty<RowCountLogEntity>()).SplitTable().ExecuteAsync();

        Assert.Equal(0, affected);
        Assert.Equal(0, queryCount);
    }

    /// <summary>
    /// 验证复合主键路由必须匹配完整键元组，并按表批量执行查询。
    /// </summary>
    [Fact]
    public async Task SplitTable_CompositeKeys_RouteOnlyFullTuples()
    {
        await using var db = CreateSqliteClient();
        db.RowCountSplitTableService = new RowCountSplitTableService(2);
        var rows = new List<CompositeRouteEntity>
        {
            new() { TenantId = 1, Sequence = 1, Value = "one" },
            new() { TenantId = 1, Sequence = 2, Value = "two" },
            new() { TenantId = 2, Sequence = 1, Value = "three" },
            new() { TenantId = 2, Sequence = 2, Value = "four" }
        };
        Assert.Equal(4, await db.InsertableRange(rows).SplitTable().ExecuteAsync());

        var routeQueries = 0;
        db.Aop.OnLogExecuting = (sql, _) =>
        {
            if (sql.Contains("SELECT", StringComparison.OrdinalIgnoreCase) && sql.Contains("TenantId", StringComparison.OrdinalIgnoreCase))
                routeQueries++;
        };

        rows[0].Value = "updated";
        var missing = new CompositeRouteEntity { TenantId = 1, Sequence = 99, Value = "missing" };
        var affected = await db.UpdatableRange([rows[0], missing]).SplitTable().ExecuteAsync();

        Assert.Equal(1, affected);
        Assert.InRange(routeQueries, 1, 2);
        var persisted = (await db.Queryable<CompositeRouteEntity>().Split().ToListAsync()).OrderBy(row => row.TenantId).ThenBy(row => row.Sequence).ToList();
        Assert.Equal(["updated", "two", "three", "four"], persisted.Select(row => row.Value));
    }

    /// <summary>
    /// 验证记录数分表删除同样按物理表批量查询主键，不会退化为逐实体往返。
    /// </summary>
    [Fact]
    public async Task SplitTable_RowCountDelete_BatchesExistenceQueriesPerTable()
    {
        await using var db = CreateSqliteClient();
        db.RowCountSplitTableService = new RowCountSplitTableService(2);
        var entities = Enumerable.Range(1, 8)
            .Select(id => new RowCountLogEntity { Id = id, Message = $"delete-{id}", CreateTime = DateTime.UtcNow })
            .ToList();
        Assert.Equal(8, await db.InsertableRange(entities).SplitTable().ExecuteAsync());

        var routeQueries = 0;
        db.Aop.OnLogExecuting = (sql, _) =>
        {
            if (sql.Contains("SELECT", StringComparison.OrdinalIgnoreCase) && sql.Contains("\"Id\"", StringComparison.OrdinalIgnoreCase))
                routeQueries++;
        };

        Assert.Equal(8, await db.DeletableRange(entities).SplitTable().ExecuteAsync());
        Assert.InRange(routeQueries, 1, 4);
        Assert.Empty(await db.Queryable<RowCountLogEntity>().Split().ToListAsync());
    }

    /// <summary>
    /// 验证超过单次参数预算的主键集合按参数上限切分查询，而不是退化为逐实体查询。
    /// </summary>
    [Fact]
    public async Task SplitTable_RowCountRouting_SplitsLargeKeySetAtParameterLimit()
    {
        await using var db = CreateSqliteClient();
        db.RowCountSplitTableService = new RowCountSplitTableService(1000);
        var entities = Enumerable.Range(1, 901)
            .Select(id => new RowCountLogEntity { Id = id, Message = $"large-{id}", CreateTime = DateTime.UtcNow })
            .ToArray();
        Assert.Equal(901, await db.InsertableRange(entities).BatchSize(100).SplitTable().ExecuteAsync());

        var routeQueries = 0;
        db.Aop.OnLogExecuting = (sql, _) =>
        {
            if (sql.Contains("SELECT", StringComparison.OrdinalIgnoreCase) && sql.Contains("\"Id\"", StringComparison.OrdinalIgnoreCase))
                routeQueries++;
        };

        Assert.Equal(901, await db.UpdatableRange(entities).BatchSize(100).SplitTable().ExecuteAsync());
        Assert.Equal(2, routeQueries);
    }

    /// <summary>
    /// 验证字符串、注释和 quoted identifier 中的参数文本不会被批量改写。
    /// </summary>
    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Updatable_ParameterRewrite_SkipsSqlLiteralsAndComments(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var rows = new[] { new TestUser { Id = 1 }, new TestUser { Id = 2 } };
        var update = db.UpdatableRange(rows)
            .SetColumns(x => new TestUser { Age = 20 })
            .Where(x => x.Score > 10)
            .BatchSize(2);
        var clauseField = typeof(UpdatableProvider<TestUser>).GetField("_customWhereClause", BindingFlags.Instance | BindingFlags.NonPublic)!;
        clauseField.SetValue(update, "'@ep_0' = '@ep_0' /* @ep_0 */ -- @ep_0\n OR [@ep_0] = @ep_0");
        var parametersField = typeof(UpdatableProvider<TestUser>).GetField("_customWhereParams", BindingFlags.Instance | BindingFlags.NonPublic)!;
        parametersField.SetValue(update, new List<(string Name, object? Value)> { ("@ep_0", 10) });

        var batch = Assert.Single(update.ToSqlList());

        Assert.Contains("'@ep_0' = '@ep_0'", batch.Sql, StringComparison.Ordinal);
        Assert.Contains("/* @ep_0 */", batch.Sql, StringComparison.Ordinal);
        Assert.Contains("-- @ep_0", batch.Sql, StringComparison.Ordinal);
        Assert.Contains("[@ep_0]", batch.Sql, StringComparison.Ordinal);
        Assert.Contains("@ep_0_0", batch.Sql, StringComparison.Ordinal);
        Assert.Contains("@ep_0_1", batch.Sql, StringComparison.Ordinal);
    }

    /// <summary>
    /// 验证批量更新参数改写区分短参数和长参数，并保持每行参数名称唯一。
    /// </summary>
    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Updatable_ParameterRewrite_DistinguishesPrefixParameters(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var update = db.UpdatableRange([new TestUser { Id = 1 }, new TestUser { Id = 2 }])
            .SetColumns(x => new TestUser { Age = 20 })
            .BatchSize(2);
        var clauseField = typeof(UpdatableProvider<TestUser>).GetField("_customWhereClause", BindingFlags.Instance | BindingFlags.NonPublic)!;
        clauseField.SetValue(update, "@ep_1 = @ep_10 AND '@ep_1' <> '@ep_10'");
        var parametersField = typeof(UpdatableProvider<TestUser>).GetField("_customWhereParams", BindingFlags.Instance | BindingFlags.NonPublic)!;
        parametersField.SetValue(update, new List<(string Name, object? Value)> { ("@ep_1", 1), ("@ep_10", 10) });

        var batch = Assert.Single(update.ToSqlList());

        Assert.Contains("@ep_1_0 = @ep_10_0", batch.Sql, StringComparison.Ordinal);
        Assert.Contains("@ep_1_1 = @ep_10_1", batch.Sql, StringComparison.Ordinal);
        Assert.Contains("'@ep_1' <> '@ep_10'", batch.Sql, StringComparison.Ordinal);
        Assert.DoesNotContain("@ep_1_0 = @ep_1_0", batch.Sql, StringComparison.Ordinal);
        Assert.Equal(6, batch.Parameters.Count);
    }

    /// <summary>
    /// 验证批量 SQL 参数计划在固定负载下保持可控分配量，避免按参数重复复制完整 SQL。
    /// </summary>
    [Fact]
    public void Updatable_ParameterRewrite_AllocationGate_IsBounded()
    {
        using var db = CreateNoConnectionStringClient(DatabaseType.Sqlite);
        var rows = Enumerable.Range(1, 500).Select(id => new TestUser { Id = id }).ToArray();
        var update = db.UpdatableRange(rows).SetColumns(x => new TestUser { Age = 20 }).BatchSize(rows.Length);
        var rewriteParameters = Enumerable.Range(0, 20)
            .Select(index => ($"@ep_{index}", (object?)index))
            .ToList();
        var whereClause = string.Join(" AND ", rewriteParameters.Select(parameter => $"{parameter.Item1} >= 0")) + " AND '@ep_0' = '@ep_0'";
        var clauseField = typeof(UpdatableProvider<TestUser>).GetField("_customWhereClause", BindingFlags.Instance | BindingFlags.NonPublic)!;
        clauseField.SetValue(update, whereClause);
        var parametersField = typeof(UpdatableProvider<TestUser>).GetField("_customWhereParams", BindingFlags.Instance | BindingFlags.NonPublic)!;
        parametersField.SetValue(update, rewriteParameters);

        _ = update.ToSqlList();
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        var before = GC.GetAllocatedBytesForCurrentThread();
        var batches = update.ToSqlList();
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Single(batches);
        Assert.InRange(allocated, 0, 8_000_000);
    }

    /// <summary>
    /// 验证所有数据库方言的忽略大小写查询不再对列套用 LOWER 函数。
    /// </summary>
    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void Queryable_IgnoreCase_UsesProviderStrategy(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var (containsSql, _) = db.Queryable<TestUser>()
            .Where(x => x.Name!.Contains("Ab", StringComparison.OrdinalIgnoreCase))
            .ToSql();
        var (equalsSql, equalsParameters) = db.Queryable<TestUser>()
            .Where(x => x.Name!.Equals("%", StringComparison.OrdinalIgnoreCase))
            .ToSql();
        var (startsWithSql, _) = db.Queryable<TestUser>()
            .Where(x => x.Name!.StartsWith("Ab", StringComparison.OrdinalIgnoreCase))
            .ToSql();
        var (endsWithSql, _) = db.Queryable<TestUser>()
            .Where(x => x.Name!.EndsWith("Ab", StringComparison.OrdinalIgnoreCase))
            .ToSql();

        Assert.DoesNotContain("LOWER(", containsSql, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("LOWER(", startsWithSql, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("LOWER(", endsWithSql, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("LOWER(", equalsSql, StringComparison.OrdinalIgnoreCase);
        if (dbType == DatabaseType.PostgreSql)
        {
            Assert.Contains("ILIKE", containsSql, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("ILIKE", equalsSql, StringComparison.OrdinalIgnoreCase);
            Assert.Contains(equalsParameters.Values, value => value is string text && text == "\\%" );
        }
        if (dbType == DatabaseType.Sqlite)
            Assert.Contains("COLLATE NOCASE", containsSql, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// 验证 SQLite IgnoreCase Equals 和 Contains 在真实数据上保持大小写不敏感语义。
    /// </summary>
    [Fact]
    public async Task Sqlite_IgnoreCase_EqualsAndContains_MatchMixedCase()
    {
        await using var db = CreateSqliteClient();
        await db.CodeFirst!.InitTableAsync<TestUser>();
        await db.Insertable(new TestUser { Id = 1, Name = "AbC", CreateTime = DateTime.UtcNow }).ExecuteAsync();

        var equals = await db.Queryable<TestUser>().Where(x => x.Name!.Equals("abc", StringComparison.OrdinalIgnoreCase)).ToListAsync();
        var contains = await db.Queryable<TestUser>().Where(x => x.Name!.Contains("b", StringComparison.OrdinalIgnoreCase)).ToListAsync();

        Assert.Single(equals);
        Assert.Single(contains);
    }

    /// <summary>
    /// 验证 MySQL 原生批量合并在超长逻辑表名下仍生成合法临时表标识符。
    /// </summary>
    [Fact]
    public void MySqlBulkMerge_LongTableName_ConstrainsTemporaryIdentifier()
    {
        using var db = CreateNoConnectionStringClient(DatabaseType.MySql);
        var bulkCopy = db.BulkCopy<TestUser>();
        bulkCopy.As(new string('x', 200));
        var method = bulkCopy.GetType().GetMethod("CreateTemporaryTableName", BindingFlags.Instance | BindingFlags.NonPublic)!;

        var temporaryName = (string)method.Invoke(bulkCopy, null)!;

        Assert.InRange(temporaryName.Length, 1, 64);
        Assert.Matches("[0-9a-f]{32}$", temporaryName);
    }

    /// <summary>
    /// 验证 QuoteName 的热路径在重复调用时保持受控的累计分配量。
    /// </summary>
    [Fact]
    public void QuoteName_RepeatedSimpleNames_StaysWithinAllocationGate()
    {
        using var db = CreateNoConnectionStringClient(DatabaseType.Sqlite);
        for (var index = 0; index < 1000; index++)
            _ = db.DbProvider.QuoteName("column_name");
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var index = 0; index < 10_000; index++)
            _ = db.DbProvider.QuoteName("column_name");
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.InRange(allocated, 0, 2_000_000);
    }

    /// <summary>
    /// 验证 IoTDB 物化入口拒绝非正行数上限，避免在读取前进入无界路径。
    /// </summary>
    [Fact]
    public async Task IoTdbQueryResult_NonPositiveMaterializationLimit_IsRejectedBeforeRead()
    {
        var dataSet = (SessionDataSet)RuntimeHelpers.GetUninitializedObject(typeof(SessionDataSet));

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => IoTdbQueryResult.ReadAsync(dataSet, maxRows: 0));
        Assert.Equal(100_000, IoTdbQueryResult.DefaultMaxMaterializedRows);
    }

    /// <summary>
    /// 验证 TDengine 文本列只按有效字节范围解码一次，并保留非文本二进制列。
    /// </summary>
    [Fact]
    public void TdengineRowReader_TextTrimAndBinaryValue_UseSingleDecodeBoundary()
    {
        var rows = new FakeRows(
            ["text_value", "binary_value", "nchar_value", "json_value", "null_value"],
            ["VARCHAR", "VARBINARY", "NCHAR", "JSON", "VARCHAR"],
            [typeof(string), typeof(byte[]), typeof(string), typeof(string), typeof(string)],
            [new byte[] { (byte)'o', (byte)'k', 0, 0 }, new byte[] { 1, 2, 0 }, new byte[] { 0xE4, 0xBD, 0xA0, 0 }, new byte[] { (byte)'{', (byte)'}', 0 }, null]);
        var constructor = typeof(TdengineRowReader).GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic, null, [typeof(IRows)], null)!;
        using var reader = (TdengineRowReader)constructor.Invoke([rows]);

        Assert.True(reader.Read());
        Assert.Equal("ok", reader.GetValue(0));
        Assert.Equal(new byte[] { 1, 2, 0 }, reader.GetValue(1));
        Assert.Equal("你", reader.GetValue(2));
        Assert.Equal("{}", reader.GetValue(3));
        Assert.Null(reader.GetValue(4));
    }

    /// <summary>复合主键记录数分表测试实体。</summary>
    [OrmTable(TableName = "composite_route", MaxRowCount = 2)]
    private sealed class CompositeRouteEntity
    {
        /// <summary>租户主键。</summary>
        [OrmColumn(IsPrimaryKey = true)]
        public int TenantId { get; set; }

        /// <summary>租户内序号主键。</summary>
        [OrmColumn(IsPrimaryKey = true)]
        public int Sequence { get; set; }

        /// <summary>可更新值。</summary>
        public string Value { get; set; } = string.Empty;
    }

    /// <summary>
    /// 最小 TDengine IRows 假实现，用于验证 RowReader 的文本和生命周期边界。
    /// </summary>
    private sealed class FakeRows : IRows
    {
        private readonly string[] _names;
        private readonly string[] _types;
        private readonly Type[] _clrTypes;
        private readonly object?[] _values;
        private bool _read;

        /// <summary>创建固定单行结果。</summary>
        public FakeRows(string[] names, string[] types, Type[] clrTypes, object?[] values)
        {
            _names = names;
            _types = types;
            _clrTypes = clrTypes;
            _values = values;
        }

        /// <summary>指示结果包含行。</summary>
        public bool HasRows => true;
        /// <summary>返回更新影响行数。</summary>
        public int AffectRows => -1;
        /// <summary>返回列数。</summary>
        public int FieldCount => _names.Length;
        /// <summary>复制字节值。</summary>
        public long GetBytes(int ordinal, long dataOffset, byte[] buffer, int bufferOffset, int length) => throw new NotSupportedException();
        /// <summary>读取字符值。</summary>
        public char GetChar(int ordinal) => Convert.ToChar(_values[ordinal], System.Globalization.CultureInfo.InvariantCulture);
        /// <summary>复制字符值。</summary>
        public long GetChars(int ordinal, long dataOffset, char[] buffer, int bufferOffset, int length) => throw new NotSupportedException();
        /// <summary>返回数据库类型名。</summary>
        public string GetDataTypeName(int ordinal) => _types[ordinal];
        /// <summary>返回当前列值。</summary>
        public object? GetValue(int ordinal) => _values[ordinal];
        /// <summary>返回 CLR 列类型。</summary>
        public Type GetFieldType(int ordinal) => _clrTypes[ordinal];
        /// <summary>返回字段大小。</summary>
        public int GetFieldSize(int ordinal) => 0;
        /// <summary>返回列名。</summary>
        public string GetName(int ordinal) => _names[ordinal];
        /// <summary>返回字段精度。</summary>
        public int GetFieldPrecision(int ordinal) => 0;
        /// <summary>返回字段小数位数。</summary>
        public int GetFieldScale(int ordinal) => 0;
        /// <summary>按名称返回列序号。</summary>
        public int GetOrdinal(string name) => Array.FindIndex(_names, item => string.Equals(item, name, StringComparison.OrdinalIgnoreCase));
        /// <summary>读取单行结果。</summary>
        public bool Read() => !_read && (_read = true);
        /// <summary>判断当前列是否为空。</summary>
        public bool IsDBNull(int ordinal) => _values[ordinal] == null;
        /// <summary>读取字节值。</summary>
        public byte GetByte(int ordinal) => Convert.ToByte(_values[ordinal], System.Globalization.CultureInfo.InvariantCulture);
        /// <summary>读取 Int16 值。</summary>
        public short GetInt16(int ordinal) => Convert.ToInt16(_values[ordinal], System.Globalization.CultureInfo.InvariantCulture);
        /// <summary>读取 Int32 值。</summary>
        public int GetInt32(int ordinal) => Convert.ToInt32(_values[ordinal], System.Globalization.CultureInfo.InvariantCulture);
        /// <summary>读取 Int64 值。</summary>
        public long GetInt64(int ordinal) => Convert.ToInt64(_values[ordinal], System.Globalization.CultureInfo.InvariantCulture);
        /// <summary>读取布尔值。</summary>
        public bool GetBoolean(int ordinal) => Convert.ToBoolean(_values[ordinal], System.Globalization.CultureInfo.InvariantCulture);
        /// <summary>读取时间值。</summary>
        public DateTime GetDateTime(int ordinal) => Convert.ToDateTime(_values[ordinal], System.Globalization.CultureInfo.InvariantCulture);
        /// <summary>读取小数值。</summary>
        public decimal GetDecimal(int ordinal) => Convert.ToDecimal(_values[ordinal], System.Globalization.CultureInfo.InvariantCulture);
        /// <summary>读取双精度值。</summary>
        public double GetDouble(int ordinal) => Convert.ToDouble(_values[ordinal], System.Globalization.CultureInfo.InvariantCulture);
        /// <summary>读取单精度值。</summary>
        public float GetFloat(int ordinal) => Convert.ToSingle(_values[ordinal], System.Globalization.CultureInfo.InvariantCulture);
        /// <summary>读取字符串值。</summary>
        public string GetString(int ordinal) => Convert.ToString(_values[ordinal], System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty;
        /// <summary>复制所有列值。</summary>
        public int GetValues(object[] values)
        {
            Array.Copy(_values, values, Math.Min(values.Length, _values.Length));
            return Math.Min(values.Length, _values.Length);
        }
        /// <summary>读取时间偏移值。</summary>
        public DateTimeOffset GetDateTimeOffset(int ordinal) => new(GetDateTime(ordinal));
        /// <summary>释放假结果。</summary>
        public void Dispose()
        {
        }
    }
}
