namespace TGateway.Test.OrmTest;

/// <summary>核对 MySQL 原生批量接口的日期墙钟时间、微秒和跨天时长。</summary>
public sealed class BulkTemporalRecord
{
    /// <summary>用于更新和合并时定位同一行。</summary>
    [OrmColumn(IsPrimaryKey = true)]
    public int Id { get; set; }
    /// <summary>MySQL DATETIME 不存储偏移，批量路径保留输入的墙钟时间。</summary>
    [OrmColumn(ColumnDataType = "datetime(6)", IsNullable = NullableState.Nullable)]
    public DateTimeOffset? Offset { get; set; }
    /// <summary>CLR 日期种类不改变批量 DATETIME 的写入值。</summary>
    [OrmColumn(ColumnDataType = "datetime(6)", IsNullable = NullableState.Nullable)]
    public DateTime? Timestamp { get; set; }
    /// <summary>时长同时覆盖负值、微秒和超过二十四小时的值。</summary>
    [OrmColumn(ColumnDataType = "time(6)", IsNullable = NullableState.Nullable)]
    public TimeSpan? Duration { get; set; }
}
