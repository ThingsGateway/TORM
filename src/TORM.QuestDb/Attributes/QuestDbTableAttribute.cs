using System.Text.Json.Serialization;

namespace TORM.QuestDb;

/// <summary>
/// QuestDB 原生表分区粒度。
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<QuestDbPartitionBy>))]
public enum QuestDbPartitionBy
{
    /// <summary>不分区。</summary>
    None,
    /// <summary>按小时分区。</summary>
    Hour,
    /// <summary>按天分区。</summary>
    Day,
    /// <summary>按月分区。</summary>
    Month,
    /// <summary>按年分区。</summary>
    Year
}

/// <summary>
/// QuestDB 表级 partition、TTL、WAL 和 O3 定义。
/// </summary>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
public sealed class QuestDbTableAttribute : Attribute
{
    /// <summary>
    /// 创建 QuestDB 原生表映射。
    /// </summary>
    public QuestDbTableAttribute(string tableName)
    {
        QuestDbIdentifier.Validate(tableName, nameof(tableName));
        TableName = tableName;
    }

    /// <summary>物理表名。</summary>
    public string TableName { get; }
    /// <summary>分区粒度。</summary>
    public QuestDbPartitionBy PartitionBy { get; set; }
    /// <summary>数据保留周期，例如 30d。</summary>
    public string? Ttl { get; set; }
    /// <summary>是否启用 WAL。</summary>
    public bool Wal { get; set; }
    /// <summary>是否启用乱序写入优化。</summary>
    public bool O3 { get; set; } = true;
}
