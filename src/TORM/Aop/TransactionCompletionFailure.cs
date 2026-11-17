namespace TORM;

/// <summary>单个完成参与者的失败事实；事务结果与清理异常分别传递，不包含连接配置。</summary>
public sealed record TransactionCompletionFailure(TransactionOutcome Outcome, bool IsAsync, string Participant, Exception Exception);
