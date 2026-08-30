using System.Text.Json.Serialization;

namespace TORM.TaosData;

/// <summary>
/// TDengine 原生批次提交状态。
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<TdengineCommitState>))]
public enum TdengineCommitState
{
    /// <summary>服务端已确认批次提交。</summary>
    Committed,
    /// <summary>服务端明确拒绝批次。</summary>
    Rejected,
    /// <summary>传输中断，无法判断服务端是否已经提交。</summary>
    Unknown
}

/// <summary>
/// TDengine 原生批次写入统计。
/// </summary>
/// <param name="Submitted">提交给协议的行数。</param>
/// <param name="Accepted">服务端确认接受的行数。</param>
/// <param name="Rejected">服务端明确拒绝的行数。</param>
/// <param name="RequestId">请求标识。</param>
/// <param name="CommitState">提交状态。</param>
public sealed record TdengineWriteResult(int Submitted, int Accepted, int Rejected, long RequestId, TdengineCommitState CommitState);

/// <summary>
/// 携带 TDengine 提交状态的原生写入异常。
/// </summary>
public sealed class TdengineWriteException : Exception
{
    /// <summary>
    /// 创建带提交状态和请求标识的写入异常。
    /// </summary>
    public TdengineWriteException(string message, TdengineCommitState commitState, long requestId, Exception innerException)
        : base(message, innerException)
    {
        CommitState = commitState;
        RequestId = requestId;
    }

    /// <summary>提交状态。</summary>
    public TdengineCommitState CommitState { get; }

    /// <summary>请求标识。</summary>
    public long RequestId { get; }
}
