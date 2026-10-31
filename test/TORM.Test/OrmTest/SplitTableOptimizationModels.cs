namespace TGateway.Test.OrmTest;

/// <summary>验证月分表的全局查询、索引与批量修改。</summary>
[OrmTable(TableName = "opt_month", SplitType = SplitTableType.Month, SplitColumn = nameof(Time))]
[OrmIndex("opt_business_key", nameof(Value), OrderByType.Asc, true)]
public sealed class SplitOptimizationMonth
{
    /// <summary>不同物理表允许相同主键。</summary>
    [OrmColumn(IsPrimaryKey = true)]
    public int Id { get; set; }
    /// <summary>决定月份桶。</summary>
    [OrmColumn(IsNullable = NullableState.Nullable)]
    public DateTime Time { get; set; }
    /// <summary>业务唯一值用于验证各物理表的独立索引。</summary>
    [OrmColumn(IsNullable = NullableState.Nullable, Length = 64)]
    public string? Value { get; set; }
    /// <summary>聚合输入允许数据库空值。</summary>
    [OrmColumn(IsNullable = NullableState.Nullable)]
    public int Amount { get; set; }
}

/// <summary>小容量混合桶暴露副本预热、滚表、失败与事务回滚问题。</summary>
[OrmTable(TableName = "opt_hybrid", SplitType = SplitTableType.Month, SplitColumn = nameof(Time), MaxRowCount = 2)]
public sealed class SplitOptimizationHybrid
{
    /// <summary>用于定位单个实体。</summary>
    [OrmColumn(IsPrimaryKey = true)]
    public int Id { get; set; }
    /// <summary>决定月份桶。</summary>
    [OrmColumn(IsNullable = NullableState.Nullable)]
    public DateTime Time { get; set; }
    /// <summary>用于观察实际更新结果。</summary>
    [OrmColumn(IsNullable = NullableState.Nullable)]
    public string? Value { get; set; }
}

/// <summary>每桶一行，验证大量物理表下的路由和查询能力边界。</summary>
[OrmTable(TableName = "opt_row", MaxRowCount = 1)]
public sealed class SplitOptimizationRow
{
    /// <summary>定位键。</summary>
    [OrmColumn(IsPrimaryKey = true)]
    public int Id { get; set; }
    /// <summary>修改后用于核对实际命中的表。</summary>
    [OrmColumn(IsNullable = NullableState.Nullable)]
    public string? Value { get; set; }
}

/// <summary>时间主键在 SQLite 中以数据库文本格式保存。</summary>
[OrmTable(TableName = "opt_date_key", MaxRowCount = 2)]
public sealed class SplitOptimizationDateKey
{
    /// <summary>验证路由不依赖数据库值和 CLR 值的字符串格式相同。</summary>
    [OrmColumn(IsPrimaryKey = true)]
    public DateTime Id { get; set; }
    /// <summary>实际修改结果。</summary>
    [OrmColumn(IsNullable = NullableState.Nullable)]
    public string? Value { get; set; }
}

/// <summary>物理表以 NOCASE 定义字符串主键，输入大小写可与存量记录不同。</summary>
[OrmTable(TableName = "opt_case_key", MaxRowCount = 2)]
public sealed class SplitOptimizationCaseKey
{
    /// <summary>由数据库排序规则决定相等性。</summary>
    [OrmColumn(IsPrimaryKey = true)]
    public string Id { get; set; } = string.Empty;
    /// <summary>实际修改结果。</summary>
    [OrmColumn(IsNullable = NullableState.Nullable)]
    public string? Value { get; set; }
}

/// <summary>检验跨越一万日周期和最大合法日期的范围解析。</summary>
[OrmTable(TableName = "opt_day", SplitType = SplitTableType.Day, SplitColumn = nameof(Time))]
public sealed class SplitOptimizationDay
{
    /// <summary>查询结果标识。</summary>
    [OrmColumn(IsPrimaryKey = true)]
    public int Id { get; set; }
    /// <summary>决定日分表。</summary>
    [OrmColumn(IsNullable = NullableState.Nullable)]
    public DateTime Time { get; set; }
}

/// <summary>返回自增标识必须同时遵循分表路由。</summary>
[OrmTable(TableName = "opt_identity", SplitType = SplitTableType.Month, SplitColumn = nameof(Time))]
public sealed class SplitOptimizationIdentity
{
    /// <summary>每个物理表独立生成标识。</summary>
    [OrmColumn(IsPrimaryKey = true, IsIdentity = true)]
    public long Id { get; set; }
    /// <summary>决定写入物理表。</summary>
    [OrmColumn(IsNullable = NullableState.Nullable)]
    public DateTime Time { get; set; }
}
