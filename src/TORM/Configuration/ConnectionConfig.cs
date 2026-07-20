//------------------------------------------------------------------------------
//  此代码版权声明为全文件覆盖，如有原作者特别声明，会在下方手动补充
//  此代码版权（除特别声明外的代码）归作者本人Diego所有
//  源代码使用协议遵循本仓库的开源协议及附加协议
//  Gitee源代码仓库：https://gitee.com/diego2098/ThingsGateway
//  Github源代码仓库：https://github.com/kimdiego2098/ThingsGateway
//  使用文档：https://runtime.thingsgateway.cn/
//  QQ群：605534569
//------------------------------------------------------------------------------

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

    /// <summary>
    /// 命令超时时间（秒），默认30秒。设为0表示不限制。
    /// </summary>
    public int CommandTimeout { get; set; } = 30;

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
