

namespace TORM;

/// <summary>
/// 数据库连接配置
/// </summary>
public class ConnectionConfig
{
    /// <summary>
    /// 连接配置标识，用于多库场景中区分不同的数据库连接
    /// </summary>
    public string? ConfigId { get; set; }

    /// <summary>
    /// 数据库类型
    /// </summary>
    public DatabaseType DatabaseType { get; set; }

    /// <summary>
    /// 连接字符串
    /// </summary>
    public string ConnectionString { get; set; } = string.Empty;

    /// <summary>
    /// 是否将枚举类型存储为字符串（默认false，存储为数值）
    /// </summary>
    public bool EnumAsString { get; set; }

    /// <summary>为数据库读回的无时区时间指定种类，只补标记、不换算时间；为空时保留驱动结果。</summary>
    public DateTimeKind? UnspecifiedDateTimeKind { get; set; }

    /// <summary>
    /// 命令超时时间（秒），默认30秒。设为0表示不限制。
    /// </summary>
    public int CommandTimeout { get; set; } = 30;

    /// <summary>仅在分表 DDL 由当前进程统一管理时启用目录缓存；外部 DDL 后须调用 RefreshSplitTableMetadata。</summary>
    public bool CacheSplitTableCatalog { get; set; }

    /// <summary>同一逻辑表的全部写入者启用后，通过实现库跨进程锁和实时计数保证容量；会增加协调往返，外部事务需满足实现库的隔离要求。</summary>
    public bool CoordinateSplitTableWrites { get; set; }

    /// <summary>
    /// 分表服务，用于自定义分表逻辑。为null时使用默认分表服务。
    /// </summary>
    public ISplitTableService? SplitTableService { get; set; }

    /// <summary>
    /// 记录数分表服务，用于按记录数自动分表。为null时使用默认服务。
    /// </summary>
    public IRowCountSplitTableService? RowCountSplitTableService { get; set; }

    /// <summary>
    /// AOP拦截器配置。为null时自动创建默认实例。
    /// </summary>
    public AopProvider? Aop { get; set; }
}
