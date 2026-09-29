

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
}
