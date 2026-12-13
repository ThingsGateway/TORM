using QuestDbDriver;

using TORM.QuestDb;

using Xunit;

using NativeQuestDbColumn = TORM.QuestDb.QuestDbColumnAttribute;
using NativeQuestDbTable = TORM.QuestDb.QuestDbTableAttribute;

namespace TGateway.Test.QuestDbTests;

/// <summary>验证正式CSV writer实际传输阶段取消后的资源退场与同实例后续独立批次恢复。</summary>
public sealed class QuestDbCsvCancellationTests
{
    /// <summary>覆盖请求体、响应头和响应体阶段，并区分首批和已有成功批次后的取消。</summary>
    [Theory]
    [InlineData(0, false)]
    [InlineData(0, true)]
    [InlineData(1, false)]
    [InlineData(1, true)]
    [InlineData(2, false)]
    [InlineData(2, true)]
    public async Task InFlightCancellationReleasesBatchAndAllowsNextIndependentWrite(int stage, bool previousBatch)
    {
        await using var server = new QuestDbCsvCancellationFixture(stage, previousBatch ? 1 : 0);
        using var client = new QuestDbClient(new ConnectionStringBuilder(server.ConnectionString));
        using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var directory = Directory.CreateTempSubdirectory("quest-csv-inflight-");
        var writer = new QuestDbCsvBulkWriter<QuestDbCsvCancellationRow>(client) { BatchSize = 1, TemporaryDirectory = directory.FullName };
        var disposed = 0;
        // 大请求在服务端仅读取一个字节时保持真实上传背压，其他阶段保留UTF8与CSV转义载荷。
        var value = stage == 0 ? new string('x', 16 * 1024 * 1024) : string.Concat("取消,", (char)34, "记录", (char)10, "换行");
        IEnumerable<QuestDbCsvCancellationRow> Rows()
        {
            try
            {
                if (previousBatch) yield return Row("confirmed-before-cancel");
                yield return Row(value);
                yield return Row("must-not-be-enumerated-after-cancel");
            }
            finally { Interlocked.Increment(ref disposed); }
        }
        var pending = writer.WriteAsync(Rows(), cancellationToken: cancellation.Token);
        try
        {
            await server.Entered.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.False(pending.IsCompleted);
            var staged = Assert.Single(directory.EnumerateFiles());
            if (stage == 0)
            {
                Assert.True(staged.Length > 16 * 1024 * 1024);
                Assert.Equal(1, server.Requests.Last().ReadBytes);
            }
            await cancellation.CancelAsync();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending.WaitAsync(TimeSpan.FromSeconds(3)));
            Assert.Equal(1, Volatile.Read(ref disposed));
            Assert.Empty(directory.EnumerateFiles());
            Assert.Equal(previousBatch ? 2 : 1, server.Requests.Count);
            server.ReleaseDrain();
            await server.PeerClosed.WaitAsync(TimeSpan.FromSeconds(3));
            var recovery = await writer.WriteAsync([Row("independent-recovery")], cancellationToken: TestContext.Current.CancellationToken).WaitAsync(TimeSpan.FromSeconds(3));
            Assert.Equal(QuestDbCommitState.Committed, recovery.CommitState);
            Assert.Equal(1, recovery.Submitted);
            Assert.Equal(1, recovery.Accepted);
            Assert.Equal(previousBatch ? 3 : 2, server.Requests.Count);
            Assert.Contains("independent-recovery", server.Requests.Last().Body, StringComparison.Ordinal);
            Assert.All(server.Requests, request => Assert.Contains("name=csv_cancellation_contract", request.Header, StringComparison.Ordinal));
            if (stage != 0) Assert.Contains("记录", server.Requests.ElementAt(previousBatch ? 1 : 0).Body, StringComparison.Ordinal);
            Assert.Empty(directory.EnumerateFiles());
        }
        finally
        {
            await cancellation.CancelAsync();
            server.ReleaseDrain();
            await Record.ExceptionAsync(() => pending.WaitAsync(TimeSpan.FromSeconds(3)));
            directory.Delete(true);
        }
    }

    /// <summary>枚举过程中取消会清理已经创建的文件和枚举器，后续新批次仍可正常写入。</summary>
    [Fact]
    public async Task CancellationDuringEnumerationCleansBatchBeforeAnyRequest()
    {
        await using var server = new QuestDbCsvCancellationFixture(1, -1);
        using var client = new QuestDbClient(new ConnectionStringBuilder(server.ConnectionString));
        using var cancellation = new CancellationTokenSource();
        var directory = Directory.CreateTempSubdirectory("quest-csv-enumeration-cancel-");
        var writer = new QuestDbCsvBulkWriter<QuestDbCsvCancellationRow>(client) { TemporaryDirectory = directory.FullName };
        var disposed = 0;
        // 在真实枚举器返回首行时触发取消，产品仍负责观察令牌和清理批次。
        IEnumerable<QuestDbCsvCancellationRow> Rows()
        {
            try { cancellation.Cancel(); yield return Row("canceled-locally"); }
            finally { disposed++; }
        }
        try
        {
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => writer.WriteAsync(Rows(), cancellationToken: cancellation.Token));
            Assert.Equal(1, disposed);
            Assert.Empty(directory.EnumerateFiles());
            Assert.Empty(server.Requests);
            Assert.Equal(1, (await writer.WriteAsync([Row("local-cancel-recovery")], cancellationToken: TestContext.Current.CancellationToken)).Accepted);
            Assert.Single(server.Requests);
            Assert.Empty(directory.EnumerateFiles());
        }
        finally { directory.Delete(true); }
    }

    /// <summary>生产者枚举失败保留原始异常，并关闭已写入的临时文件和枚举器后允许新批次。</summary>
    [Fact]
    public async Task EnumerationFailureReleasesBatchAndPreservesOriginalFailure()
    {
        await using var server = new QuestDbCsvCancellationFixture(1, -1);
        using var client = new QuestDbClient(new ConnectionStringBuilder(server.ConnectionString));
        var directory = Directory.CreateTempSubdirectory("quest-csv-enumeration-failure-");
        var writer = new QuestDbCsvBulkWriter<QuestDbCsvCancellationRow>(client) { TemporaryDirectory = directory.FullName };
        var original = new InvalidOperationException("枚举生产者失败");
        var disposed = 0;
        // 让真实枚举器在首行后失败，不替换CSV writer或其清理逻辑。
        IEnumerable<QuestDbCsvCancellationRow> Rows()
        {
            try { yield return Row("unsubmitted"); throw original; }
            finally { disposed++; }
        }
        try
        {
            var failure = await Assert.ThrowsAsync<QuestDbWriteException>(() => writer.WriteAsync(Rows(), cancellationToken: TestContext.Current.CancellationToken));
            Assert.Same(original, failure.InnerException);
            Assert.Equal(1, disposed);
            Assert.Empty(directory.EnumerateFiles());
            Assert.Empty(server.Requests);
            Assert.Equal(1, (await writer.WriteAsync([Row("enumeration-recovery")], cancellationToken: TestContext.Current.CancellationToken)).Accepted);
            Assert.Single(server.Requests);
            Assert.Empty(directory.EnumerateFiles());
        }
        finally { directory.Delete(true); }
    }

    /// <summary>固定时间和显式业务载荷便于从实际线上请求核对批次身份。</summary>
    private static QuestDbCsvCancellationRow Row(string value) => new() { CollectTime = new DateTime(2026, 12, 13, 1, 2, 3, DateTimeKind.Utc), Value = value };
}

/// <summary>只包含两个真实CSV列的独立模型，不依赖Gateway常驻临时运行模型。</summary>
[NativeQuestDbTable("csv_cancellation_contract")]
public sealed class QuestDbCsvCancellationRow
{
    /// <summary>唯一designated timestamp。</summary>
    [NativeQuestDbColumn("collect_time", Kind = QuestDbColumnKind.Timestamp)]
    public DateTime CollectTime { get; set; }
    /// <summary>实际上传的CSV载荷。</summary>
    [NativeQuestDbColumn("value")]
    public string Value { get; set; } = string.Empty;
}
