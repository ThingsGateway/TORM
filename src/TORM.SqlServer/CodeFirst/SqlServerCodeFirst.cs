

namespace TORM;

/// <summary>
/// SqlServer CodeFirst实现
/// </summary>
public sealed class SqlServerCodeFirst : CodeFirstBase
{
    /// <summary>
    /// 构造函数
    /// </summary>
    /// <param name="ado">ADO操作对象</param>
    /// <param name="dbProvider">数据库提供程序</param>
    /// <param name="dbMaintenance">数据库维护对象</param>
    public SqlServerCodeFirst(AdoProvider ado, IDbProvider dbProvider, DbMaintenanceBase dbMaintenance)
        : base(ado, dbProvider, dbMaintenance)
    {
    }
}
