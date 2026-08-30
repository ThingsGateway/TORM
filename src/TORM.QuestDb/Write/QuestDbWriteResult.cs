using System.Text.Json.Serialization;

namespace TORM.QuestDb;

/// <summary>
/// QuestDB 批次提交状态。
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<QuestDbCommitState>))]
public enum QuestDbCommitState
{
    /// <summary>服务端确认全部接受。</summary>
    Committed,
    /// <summary>服务端明确拒绝部分或全部行。</summary>
    Rejected,
    /// <summary>连接中断，无法确认服务端是否提交。</summary>
    Unknown
}

/// <summary>
/// QuestDB CSV 批次写入统计和提交状态。
/// </summary>
public sealed record QuestDbWriteResult(int Submitted, int Accepted, int Rejected, string? RequestId, QuestDbCommitState CommitState);

/// <summary>
/// QuestDB 批次写入失败异常，保留脱敏提交状态供 Gateway 决定是否重试。
/// </summary>
public sealed class QuestDbWriteException : Exception
{
    /// <summary>
    /// 创建带提交状态的写入异常。
    /// </summary>
    public QuestDbWriteException(string message, QuestDbCommitState commitState, Exception? innerException = null) : base(message, innerException)
    {
        CommitState = commitState;
    }

    /// <summary>服务端提交状态。</summary>
    public QuestDbCommitState CommitState { get; }
}
