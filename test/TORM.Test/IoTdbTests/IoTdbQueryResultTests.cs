using TORM.IoTDB;

using Xunit;

namespace TGateway.Test.IoTdbTests;

/// <summary>以真实 SDK 和固定协议批次验证列序、取消及查询结果的资源所有权。</summary>
public sealed class IoTdbQueryResultTests
{
    /// <summary>重复显示名仍须按协议列序读取，不能让 SDK 的按名称取行覆盖第二个实际字段。</summary>
    [Fact]
    public async Task MappedReaderPreservesDuplicateAliasOrdinals()
    {
        using var fixture = await IoTdbDataSetFixture.CreateAsync(["same", "same"], false,
            IoTdbDataSetFixture.Int64Block([1], [11], [22]));

        var rows = await IoTdbQueryResult.ReadMappedAsync(fixture.DataSet, BuildMapper);

        Assert.Equal(new object?[] { 11L, 22L }, Assert.Single(rows));
        Assert.Equal(1, fixture.ReturnedClients);
    }

    /// <summary>两种模型及三个入口都在跨块和全空值行中保持完整表头与独立时间的既有类型。</summary>
    [Theory]
    [InlineData(false, "Materialized")]
    [InlineData(false, "Streaming")]
    [InlineData(false, "Mapped")]
    [InlineData(true, "Materialized")]
    [InlineData(true, "Streaming")]
    [InlineData(true, "Mapped")]
    public async Task ReadersPreserveSparseColumnsAcrossNativeBlocks(bool includesTimestamp, string reader)
    {
        using var fixture = await IoTdbDataSetFixture.CreateAsync(["a", "b", "c"], includesTimestamp,
            IoTdbDataSetFixture.Int64Block([1, 2], [11, null], [null, 22], [31, null]),
            IoTdbDataSetFixture.Int64Block([3], [null], [null], [null]));

        var rows = await ReadAsync(fixture, reader);

        Assert.Equal(3, rows.Count);
        object?[][] expected = [[11L, null, 31L], [null, 22L, null], [null, null, null]];
        for (var index = 0; index < expected.Length; index++)
        {
            Assert.Equal(includesTimestamp ? 4 : 3, rows[index].Length);
            Assert.Equal(expected[index], rows[index].Skip(includesTimestamp ? 1 : 0));
            if (includesTimestamp)
            {
                var timestamp = Assert.IsType<DateTime>(rows[index][0]);
                Assert.Equal(DateTimeKind.Utc, timestamp.Kind);
                Assert.Equal(DateTimeOffset.FromUnixTimeMilliseconds(index + 1).UtcDateTime, timestamp);
            }
        }
        Assert.Equal(1, fixture.ReturnedClients);
    }

    /// <summary>原生按序号读取保留各字段的运行时类型和精度，普通时间字段不能误用独立时间转换。</summary>
    [Theory]
    [InlineData(false, "Materialized")]
    [InlineData(false, "Streaming")]
    [InlineData(false, "Mapped")]
    [InlineData(true, "Materialized")]
    [InlineData(true, "Streaming")]
    [InlineData(true, "Mapped")]
    public async Task ReadersPreserveNativeValueTypes(bool includesTimestamp, string reader)
    {
        using var fixture = await IoTdbDataSetFixture.CreateAsync(["flag", "small", "large", "single", "number", "text", "bytes", "day", "instant"],
            ["BOOLEAN", "INT32", "INT64", "FLOAT", "DOUBLE", "STRING", "BLOB", "DATE", "TIMESTAMP"], includesTimestamp,
            IoTdbDataSetFixture.MixedTypesBlock());

        var row = Assert.Single(await ReadAsync(fixture, reader)).Skip(includesTimestamp ? 1 : 0).ToArray();

        Assert.Equal(9, row.Length);
        Assert.True(Assert.IsType<bool>(row[0]));
        Assert.Equal(int.MinValue, Assert.IsType<int>(row[1]));
        Assert.Equal(long.MaxValue, Assert.IsType<long>(row[2]));
        Assert.Equal(int.MinValue, BitConverter.SingleToInt32Bits(Assert.IsType<float>(row[3])));
        Assert.True(double.IsNaN(Assert.IsType<double>(row[4])));
        Assert.Equal("稀疏🙂", Assert.IsType<string>(row[5]));
        Assert.Equal(new byte[] { 0, 255, 1 }, Assert.IsType<byte[]>(row[6]));
        Assert.Equal(new DateTime(2026, 12, 2, 0, 0, 0, DateTimeKind.Utc), Assert.IsType<DateTime>(row[7]));
        Assert.Equal(-1L, Assert.IsType<long>(row[8]));
        Assert.Equal(1, fixture.ReturnedClients);
    }

    /// <summary>已取消的令牌必须阻止消费已缓存批次，而不是仅在发生网络等待时才生效。</summary>
    [Theory]
    [InlineData("Materialized")]
    [InlineData("Streaming")]
    [InlineData("Mapped")]
    public async Task ReadersHonorAlreadyCanceledTokenAndReturnClient(string reader)
    {
        using var fixture = await IoTdbDataSetFixture.CreateAsync(["a"], false,
            IoTdbDataSetFixture.Int64Block([1, 2], [11, 22]));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => ReadAsync(fixture, reader, cancellation.Token));

        Assert.Equal(1, fixture.ReturnedClients);
    }

    /// <summary>取消发生在 SDK 抓取在途时，读取任务必须等抓取退出后再关闭和归还同一个客户端。</summary>
    [Theory]
    [InlineData("Materialized")]
    [InlineData("Streaming")]
    [InlineData("Mapped")]
    public async Task ReadersKeepClientUntilCanceledFetchCompletes(string reader)
    {
        using var fixture = await IoTdbDataSetFixture.CreateFetchingAsync();
        using var cancellation = new CancellationTokenSource();
        var read = ReadAsync(fixture, reader, cancellation.Token);
        try
        {
            await fixture.FetchStarted.WaitAsync(TimeSpan.FromSeconds(5));
            cancellation.Cancel();
            Assert.False(read.IsCompleted);
            Assert.Equal(0, fixture.ReturnedClients);
        }
        finally
        {
            fixture.CompleteFetch();
        }

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => read);
        Assert.Equal(1, fixture.ReturnedClients);
    }

    /// <summary>行映射内发出的取消必须在下一行前生效，且原生客户端只归还一次。</summary>
    [Fact]
    public async Task MappedReaderStopsAfterCancellationBetweenCachedRows()
    {
        using var fixture = await IoTdbDataSetFixture.CreateAsync(["a"], false,
            IoTdbDataSetFixture.Int64Block([1, 2], [11, 22]));
        using var cancellation = new CancellationTokenSource();
        var mapped = 0;

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => IoTdbQueryResult.ReadMappedAsync<object?>(fixture.DataSet,
            _ => Map, cancellation.Token));

        Assert.Equal(1, mapped);
        Assert.Equal(1, fixture.ReturnedClients);

        /// <summary>取消发生在第一行已经交付给映射器之后，排除未进入读取路径的假通过。</summary>
        object? Map(IoTdbRowView row)
        {
            mapped++;
            cancellation.Cancel();
            return row.GetValue(0);
        }
    }

    /// <summary>工厂失败或未提供映射器时也必须结束查询，把错误留给调用方而不遗留占池游标。</summary>
    [Theory]
    [InlineData("Throws")]
    [InlineData("NullMapper")]
    public async Task MappedReaderReturnsClientWhenFactoryFails(string failure)
    {
        using var fixture = await IoTdbDataSetFixture.CreateAsync(["a"], false);

        await Assert.ThrowsAsync<InvalidOperationException>(() => IoTdbQueryResult.ReadMappedAsync<object?>(fixture.DataSet,
            _ => failure == "Throws" ? throw new InvalidOperationException("Mapper construction failed.") : null!));

        Assert.Equal(1, fixture.ReturnedClients);
    }

    /// <summary>首行读取前的参数错误同样不能泄漏已经交给读取入口的原生查询资源。</summary>
    [Theory]
    [InlineData("Materialized")]
    [InlineData("Mapped")]
    public async Task ReadersReturnClientWhenRowLimitIsInvalid(string reader)
    {
        using var fixture = await IoTdbDataSetFixture.CreateAsync(["a"], false);

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => reader == "Materialized"
            ? (Task)IoTdbQueryResult.ReadAsync(fixture.DataSet, maxRows: 0)
            : IoTdbQueryResult.ReadMappedAsync(fixture.DataSet, BuildMapper, maxRows: 0));

        Assert.Equal(1, fixture.ReturnedClients);
    }

    /// <summary>映射工厂参数缺失时仍关闭已经取得的结果，不让参数异常转化为连接池耗尽。</summary>
    [Fact]
    public async Task MappedReaderReturnsClientWhenFactoryIsNull()
    {
        using var fixture = await IoTdbDataSetFixture.CreateAsync(["a"], false);

        await Assert.ThrowsAsync<ArgumentNullException>(() => IoTdbQueryResult.ReadMappedAsync<object?>(fixture.DataSet, null!));

        Assert.Equal(1, fixture.ReturnedClients);
    }

    /// <summary>流式消费者提前退出时，已交付的独立字典保留数值且查询客户端立即归还。</summary>
    [Fact]
    public async Task StreamingReaderReturnsClientWhenConsumerStopsEarly()
    {
        using var fixture = await IoTdbDataSetFixture.CreateAsync(["a"], false,
            IoTdbDataSetFixture.Int64Block([1, 2], [11, 22]));
        IReadOnlyDictionary<string, object?>? first = null;

        await foreach (var row in IoTdbQueryResult.ReadRowsAsync(fixture.DataSet))
        {
            first = row;
            break;
        }

        Assert.NotNull(first);
        Assert.Equal(11L, first["a"]);
        Assert.Equal(1, fixture.ReturnedClients);
    }

    /// <summary>通过三个正式读取入口取得独占行数组，不捕获只在当前行有效的视图。</summary>
    private static async Task<List<object?[]>> ReadAsync(IoTdbDataSetFixture fixture, string reader, CancellationToken cancellationToken = default)
    {
        if (reader == "Mapped")
            return await IoTdbQueryResult.ReadMappedAsync(fixture.DataSet, BuildMapper, cancellationToken);
        if (reader == "Materialized")
        {
            var result = await IoTdbQueryResult.ReadAsync(fixture.DataSet, cancellationToken);
            return result.Rows.Select(row => result.Columns.Select(column => row[column]).ToArray()).ToList();
        }
        var columns = fixture.DataSet.GetColumnNames();
        var rows = new List<object?[]>();
        await foreach (var row in IoTdbQueryResult.ReadRowsAsync(fixture.DataSet, cancellationToken))
            rows.Add(columns.Select(column => row[column]).ToArray());
        return rows;
    }

    /// <summary>只保存稳定列数，每次映射都复制当前行，以检验跨行返回值的独立所有权。</summary>
    private static Func<IoTdbRowView, object?[]> BuildMapper(IReadOnlyList<string> columns)
    {
        return Map;

        /// <summary>按协议序号复制完整行，重复显示名也必须保留各自的字段值。</summary>
        object?[] Map(IoTdbRowView view)
        {
            var row = new object?[columns.Count];
            for (var ordinal = 0; ordinal < row.Length; ordinal++)
                row[ordinal] = view.GetValue(ordinal);
            return row;
        }
    }
}
