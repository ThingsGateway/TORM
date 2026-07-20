namespace TORM;

/// <summary>
/// 时间桶数值采用的聚合方式。
/// </summary>
public enum OrmTimeBucketAggregation
{
    /// <summary>
    /// 计算桶内数值的平均值。
    /// </summary>
    Average,

    /// <summary>
    /// 计算桶内数值的最小值。
    /// </summary>
    Minimum,

    /// <summary>
    /// 计算桶内数值的最大值。
    /// </summary>
    Maximum,

    /// <summary>
    /// 选择桶内时间最早的数值。
    /// </summary>
    First,

    /// <summary>
    /// 选择桶内时间最晚的数值。
    /// </summary>
    Last
}

/// <summary>
/// 定义数据库侧时间桶查询的边界和聚合方式。
/// </summary>
public sealed class OrmTimeBucketQuery
{
    /// <summary>
    /// 桶编号为零时对应的时间起点。
    /// </summary>
    public DateTime Origin { get; set; }

    /// <summary>
    /// 单个时间桶的宽度，单位为毫秒。
    /// </summary>
    public int BucketMilliseconds { get; set; }

    /// <summary>
    /// 数值列采用的聚合方式。
    /// </summary>
    public OrmTimeBucketAggregation Aggregation { get; set; }

    /// <summary>
    /// 最多读取的时间桶数量。
    /// </summary>
    public int Take { get; set; }
}

/// <summary>
/// 表示数据库侧完成聚合后的单个时间桶。
/// </summary>
/// <typeparam name="TValue">聚合数值的 CLR 类型。</typeparam>
public sealed class OrmTimeBucketResult<TValue>
{
    /// <summary>
    /// 从查询起点开始计算的零基桶编号。
    /// </summary>
    public long BucketIndex { get; set; }

    /// <summary>
    /// 当前时间桶的聚合数值。
    /// </summary>
    public TValue Value { get; set; } = default!;

    /// <summary>
    /// 当前时间桶的聚合状态；平均值、最小值和最大值要求桶内状态全部为真，首值和末值采用对应记录的状态。
    /// </summary>
    public bool State { get; set; }
}
