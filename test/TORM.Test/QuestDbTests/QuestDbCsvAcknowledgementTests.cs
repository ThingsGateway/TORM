using System.Net;
using System.Text.Json;

using TORM.QuestDb;

using Xunit;

namespace TGateway.Test.QuestDbTests;

/// <summary>验证真实CSV消费者不会把不完整或矛盾的导入回执当成完整提交。</summary>
public sealed class QuestDbCsvAcknowledgementTests
{
    /// <summary>零、少报、多报、负数和不一致拒绝计数都不能证明当前批次完整提交。</summary>
    [Theory]
    [InlineData(0L, 0L)]
    [InlineData(1L, 0L)]
    [InlineData(3L, 0L)]
    [InlineData(-1L, 0L)]
    [InlineData(2L, -1L)]
    [InlineData(1L, 2L)]
    [InlineData(0L, 1L)]
    [InlineData(long.MaxValue, 0L)]
    [InlineData(long.MinValue, 0L)]
    [InlineData(0L, long.MaxValue)]
    public Task ContradictoryAcknowledgementIsUnknownAndWriterRecovers(long imported, long rejected)
        => CheckUnknownAndRecoveryAsync(Acknowledgement(imported, rejected));

    /// <summary>HTTP成功且status为OK仍不足以代替缺失的当前批次行数确认。</summary>
    [Fact]
    public Task MissingCountersDoNotSilentlyCommit()
        => CheckUnknownAndRecoveryAsync(JsonSerializer.Serialize(new { status = "OK" }));

    /// <summary>前序批次成功后遇到不完整确认必须停止，不能继续最后一批或声称整体成功。</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task IncompleteAcknowledgementStopsFollowingBatches(bool reportsRejection)
    {
        var calls = 0;
        using var probe = new QuestDbHttpProbe(async (request, token) =>
        {
            var submitted = await CountSubmittedAsync(request, token);
            return Response(Interlocked.Increment(ref calls) == 2 ? Acknowledgement(0, reportsRejection ? 1 : 0) : Acknowledgement(submitted, 0));
        });
        var directory = Directory.CreateTempSubdirectory("quest-ack-batches-");
        try
        {
            var writer = new QuestDbCsvBulkWriter<QuestDbAcknowledgementRow>(probe.Client) { BatchSize = 2, TemporaryDirectory = directory.FullName };
            var error = await Assert.ThrowsAsync<QuestDbWriteException>(() => writer.WriteAsync(Rows(5), cancellationToken: TestContext.Current.CancellationToken));
            Assert.Equal(QuestDbCommitState.Unknown, error.CommitState);
            Assert.Equal(2, probe.Requests);
            Assert.Empty(directory.EnumerateFiles());
            var recovered = await writer.WriteAsync(Rows(1), cancellationToken: TestContext.Current.CancellationToken);
            Assert.Equal(QuestDbCommitState.Committed, recovered.CommitState);
            Assert.Equal(1, recovered.Accepted);
            Assert.Equal(3, probe.Requests);
            Assert.Empty(directory.EnumerateFiles());
        }
        finally { directory.Delete(true); }
    }

    /// <summary>能够准确覆盖本批的全接收、部分拒绝和全拒绝保持既有提交状态。</summary>
    [Theory]
    [InlineData(2L, 0L)]
    [InlineData(1L, 1L)]
    [InlineData(0L, 2L)]
    public async Task ConsistentAcknowledgementPreservesCommitState(long imported, long rejected)
    {
        using var probe = new QuestDbHttpProbe(async (request, token) =>
        {
            Assert.Equal(2, await CountSubmittedAsync(request, token));
            return Response(Acknowledgement(imported, rejected));
        });
        var directory = Directory.CreateTempSubdirectory("quest-ack-valid-");
        try
        {
            var writer = new QuestDbCsvBulkWriter<QuestDbAcknowledgementRow>(probe.Client) { TemporaryDirectory = directory.FullName };
            if (rejected > 0)
            {
                var error = await Assert.ThrowsAsync<QuestDbWriteException>(() => writer.WriteAsync(Rows(2), cancellationToken: TestContext.Current.CancellationToken));
                Assert.Equal(QuestDbCommitState.Rejected, error.CommitState);
            }
            else
            {
                var result = await writer.WriteAsync(Rows(2), cancellationToken: TestContext.Current.CancellationToken);
                Assert.Equal(QuestDbCommitState.Committed, result.CommitState);
                Assert.Equal(2, result.Submitted);
                Assert.Equal(2, result.Accepted);
                Assert.Equal(0, result.Rejected);
            }
            Assert.Equal(1, probe.Requests);
            Assert.Empty(directory.EnumerateFiles());
        }
        finally { directory.Delete(true); }
    }

    /// <summary>每个红例都观察真实响应释放、临时文件删除和同writer后续独立批次恢复。</summary>
    private static async Task CheckUnknownAndRecoveryAsync(string invalidResponse)
    {
        using var invalid = new QuestDbTrackedContent(invalidResponse);
        using var success = new QuestDbTrackedContent(Acknowledgement(2, 0));
        var calls = 0;
        using var probe = new QuestDbHttpProbe(async (request, token) =>
        {
            Assert.Equal(2, await CountSubmittedAsync(request, token));
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = Interlocked.Increment(ref calls) == 1 ? invalid : success };
        });
        var directory = Directory.CreateTempSubdirectory("quest-ack-invalid-");
        try
        {
            var writer = new QuestDbCsvBulkWriter<QuestDbAcknowledgementRow>(probe.Client) { TemporaryDirectory = directory.FullName };
            var error = await Assert.ThrowsAsync<QuestDbWriteException>(() => writer.WriteAsync(Rows(2), cancellationToken: TestContext.Current.CancellationToken));
            Assert.Equal(QuestDbCommitState.Unknown, error.CommitState);
            Assert.Equal(1, probe.Requests);
            Assert.True(invalid.DisposeCalls > 0);
            Assert.Empty(directory.EnumerateFiles());
            var recovered = await writer.WriteAsync(Rows(2), cancellationToken: TestContext.Current.CancellationToken);
            Assert.Equal(QuestDbCommitState.Committed, recovered.CommitState);
            Assert.Equal(2, recovered.Accepted);
            Assert.Equal(2, probe.Requests);
            Assert.True(success.DisposeCalls > 0);
            Assert.Empty(directory.EnumerateFiles());
        }
        finally { directory.Delete(true); }
    }

    /// <summary>检查正式请求实际携带的数据行，响应器不猜测writer的批次切分。</summary>
    private static async Task<int> CountSubmittedAsync(HttpRequestMessage request, CancellationToken token)
    {
        var csv = await Assert.IsType<MultipartFormDataContent>(request.Content).Single(part => part.Headers.ContentDisposition!.Name!.Trim((char)34) == "data").ReadAsStringAsync(token);
        return csv.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries).Length - 1;
    }

    /// <summary>瞬时测试数据只包含合法时间和整数，不重复投影边界测试。</summary>
    private static IEnumerable<QuestDbAcknowledgementRow> Rows(int count) => Enumerable.Range(1, count).Select(value => new QuestDbAcknowledgementRow { Value = value });

    /// <summary>构造协议回执，所有状态判断仍由正式产品执行。</summary>
    private static string Acknowledgement(long imported, long rejected) => JsonSerializer.Serialize(new { status = "OK", rowsImported = imported, rowsRejected = rejected, header = true, columns = Array.Empty<object>() });

    /// <summary>只控制HTTP边界，响应及其内容交给正式客户端释放。</summary>
    private static HttpResponseMessage Response(string json) => new(HttpStatusCode.OK) { Content = new StringContent(json) };
}

/// <summary>回执测试的瞬时模型，不加入常驻产品模型或数据库结构。</summary>
[QuestDbTable("acknowledgement_contract")]
public sealed class QuestDbAcknowledgementRow
{
    /// <summary>导入契约要求的指定时间戳。</summary>
    [QuestDbColumn("collect_time", Kind = QuestDbColumnKind.Timestamp)]
    public DateTime Time { get; set; } = new(2026, 12, 13, 1, 2, 3, DateTimeKind.Utc);

    /// <summary>用于观察各批实际数据行的正常整数。</summary>
    public long Value { get; set; }
}

