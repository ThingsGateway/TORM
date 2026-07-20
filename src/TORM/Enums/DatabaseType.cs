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
/// 数据库类型
/// </summary>
public enum DatabaseType
{
    /// <summary>
    /// 未指定数据库类型
    /// </summary>
    None = 0,

    /// <summary>
    /// MySql
    /// </summary>
    MySql = 1,

    /// <summary>
    /// SqlServer
    /// </summary>
    SqlServer = 2,

    /// <summary>
    /// Sqlite
    /// </summary>
    Sqlite = 3,

    /// <summary>
    /// PostgreSql
    /// </summary>
    PostgreSql = 4,

    /// <summary>
    /// QuestDB（时序数据库，使用REST API）
    /// </summary>
    QuestDb = 5,
}
