

namespace TORM;

/// <summary>
/// PostgreSQL CodeFirst实现
/// </summary>
public sealed class PostgreSqlCodeFirst : CodeFirstBase
{
    /// <summary>
    /// 构造函数
    /// </summary>
    /// <param name="ado">ADO操作对象</param>
    /// <param name="dbProvider">数据库提供程序</param>
    /// <param name="dbMaintenance">数据库维护对象</param>
    public PostgreSqlCodeFirst(IAdo ado, IDbProvider dbProvider, IDbMaintenance dbMaintenance)
        : base(ado, dbProvider, dbMaintenance)
    {
    }
}
