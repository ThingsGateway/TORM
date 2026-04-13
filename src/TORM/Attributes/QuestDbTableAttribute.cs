//------------------------------------------------------------------------------
//  此代码版权声明为全文件覆盖，如有原作者特别声明，会在下方手动补充
//  此代码版权（除特别声明外的代码）归作者本人Diego所有
//  源代码使用协议遵循本仓库的开源协议及附加协议
//  Gitee源代码仓库：https://gitee.com/diego2098/ThingsGateway
//  Github源代码仓库：https://github.com/kimdiego2098/ThingsGateway
//  使用文档：https://thingsgateway.cn/
//  QQ群：605534569
//------------------------------------------------------------------------------

namespace TORM;

/// <summary>
/// QuestDB分区类型
/// </summary>
public enum QuestDbPartitionBy
{
    /// <summary>
    /// 不分区
    /// </summary>
    None,

    /// <summary>
    /// 按小时分区
    /// </summary>
    Hour,

    /// <summary>
    /// 按天分区
    /// </summary>
    Day,

    /// <summary>
    /// 按月分区
    /// </summary>
    Month,

    /// <summary>
    /// 按年分区
    /// </summary>
    Year
}

/// <summary>
/// QuestDB表特性，支持分区、TTL、WAL等配置
/// </summary>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = true)]
public sealed class QuestDbTableAttribute : Attribute
{
    /// <summary>
    /// 默认构造函数
    /// </summary>
    public QuestDbTableAttribute()
    {
    }

    /// <summary>
    /// 指定表名构造函数
    /// </summary>
    public QuestDbTableAttribute(string tableName)
    {
        TableName = tableName;
    }

    /// <summary>
    /// 表名（可选，不指定则使用类名）
    /// </summary>
    public string? TableName { get; set; }

    /// <summary>
    /// 分区类型，默认不分区
    /// </summary>
    public QuestDbPartitionBy PartitionBy { get; set; } = QuestDbPartitionBy.None;

    /// <summary>
    /// 分区列名（必须为TIMESTAMP类型），不指定则自动选择第一个DateTime类型列
    /// </summary>
    public string? PartitionColumn { get; set; }

    /// <summary>
    /// TTL时间跨度，数据保留时间（如 "1d", "7d", "30d", "1y"）
    /// 支持格式: 数字+单位 (s=秒, m=分钟, h=小时, d=天, w=周, M=月, y=年)
    /// </summary>
    public string? Ttl { get; set; }

    /// <summary>
    /// 是否启用WAL（Write-Ahead Logging），默认false
    /// 启用后可以提高写入性能，但需要更多磁盘空间
    /// </summary>
    public bool EnableWal { get; set; }

    /// <summary>
    /// 是否为Symbol列创建索引（针对字符串列），默认true
    /// </summary>
    public bool SymbolIndex { get; set; } = true;

    /// <summary>
    /// Symbol列的缓存容量，默认256
    /// </summary>
    public int SymbolCapacity { get; set; } = 256;

    /// <summary>
    /// 是否使用O3（Out-of-Order）优化，默认true
    /// </summary>
    public bool O3 { get; set; } = true;
}

/// <summary>
/// QuestDB列特性，支持Symbol、索引等配置
/// </summary>
[AttributeUsage(AttributeTargets.Property, AllowMultiple = false, Inherited = true)]
public sealed class QuestDbColumnAttribute : Attribute
{
    /// <summary>
    /// 是否为Symbol类型（仅对字符串列有效）
    /// Symbol类型适合低基数字符串，查询性能更好
    /// </summary>
    public bool IsSymbol { get; set; }

    /// <summary>
    /// Symbol缓存容量，默认256
    /// </summary>
    public int SymbolCapacity { get; set; } = 256;

    /// <summary>
    /// 是否为Symbol创建索引，默认true
    /// </summary>
    public bool SymbolIndex { get; set; } = true;

    /// <summary>
    /// 是否为指定时间戳列（每个表只能有一个）
    /// </summary>
    public bool IsTimestamp { get; set; }

    /// <summary>
    /// 列是否允许缓存，默认true
    /// </summary>
    public bool Cache { get; set; } = true;
}
