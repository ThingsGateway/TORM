using Xunit;

namespace TGateway.Test.OrmTest;

/// <summary>在真实事务上验证清理诊断不篡改结果或阻断后续参与者。</summary>
public class TransactionCompletionDiagnosticsTests : OrmTestBase
{
    /// <summary>提交和回滚分别保留真实结果，失败参与者可定位且不进入后继事务。</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CompletionFailure_ShouldReportWithoutChangingOutcome(bool commit)
    {
        using var db = CreateSqliteClient();
        var failures = new List<TransactionCompletionFailure>();
        db.Aop.OnTransactionCompletionError = failures.Add;
        await db.Ado.BeginTransactionAsync(TestContext.Current.CancellationToken);
        var completed = 0;
        db.Ado.EnlistTransactionCompletion(_ => throw new InvalidOperationException("Synchronous cleanup failed."));
        db.Ado.EnlistTransactionCompletionAsync(_ => ValueTask.FromException(new InvalidOperationException("Asynchronous cleanup failed.")));
        db.Ado.EnlistTransactionCompletion(_ => completed++);
        db.Ado.EnlistTransactionCompletionAsync(_ => { completed++; return ValueTask.CompletedTask; });
        if (commit) await db.Ado.CommitTransactionAsync(TestContext.Current.CancellationToken);
        else await db.Ado.RollbackTransactionAsync(TestContext.Current.CancellationToken);
        Assert.Equal(2, completed);
        Assert.Equal(2, failures.Count);
        Assert.All(failures, failure =>
        {
            Assert.Equal(new TransactionOutcome(commit, true), failure.Outcome);
            Assert.Contains(nameof(TransactionCompletionDiagnosticsTests), failure.Participant);
        });
        Assert.False(failures[0].IsAsync);
        Assert.True(failures[1].IsAsync);
        await db.Ado.BeginTransactionAsync(TestContext.Current.CancellationToken);
        await db.Ado.CommitTransactionAsync(TestContext.Current.CancellationToken);
        Assert.Equal(2, failures.Count);
    }

    /// <summary>报告器抛错时仍执行其余清理，不能将已提交事务改报成数据库失败。</summary>
    [Fact]
    public async Task FailingReporter_ShouldNotBlockCompletion()
    {
        using var db = CreateSqliteClient();
        db.Aop.OnTransactionCompletionError = _ => throw new InvalidOperationException("Diagnostics failed.");
        await db.Ado.BeginTransactionAsync(TestContext.Current.CancellationToken);
        var completed = false;
        db.Ado.EnlistTransactionCompletion(_ => throw new InvalidOperationException("Cleanup failed."));
        db.Ado.EnlistTransactionCompletion(_ => completed = true);
        await db.Ado.CommitTransactionAsync(TestContext.Current.CancellationToken);
        Assert.True(completed);
        Assert.Null(db.Ado.Transaction);
    }
}
