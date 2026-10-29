using TORM.QuestDb;

namespace TGateway.Test.QuestDbTests;

/// <summary>
/// 携带无效存储元数据和禁止取值的忽略属性，用于验证 QuestDB 映射边界。
/// </summary>
[QuestDbTable("ignored_column_quest")]
internal sealed class IgnoredColumnQuestRow
{
    /// <summary>有效的指定时间戳。</summary>
    [QuestDbColumn("collect_time", Kind = QuestDbColumnKind.Timestamp)]
    public DateTime CollectTime { get; set; }

    /// <summary>实际写入的数值。</summary>
    [QuestDbColumn("value")]
    public double Value { get; set; }

    /// <summary>忽略属性的列名和类型无需有效，写入时也不得访问取值器。</summary>
    [QuestDbColumn("ignored-description", Kind = QuestDbColumnKind.Timestamp, Ignore = true)]
    public object Description => throw new InvalidOperationException("忽略属性不应参与写入取值。");
}
