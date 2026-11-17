

namespace TORM;

/// <summary>
/// MySQL CodeFirst实现
/// </summary>
public sealed class MySqlCodeFirst : CodeFirstBase
{
    /// <summary>
    /// 构造函数
    /// </summary>
    /// <param name="ado">ADO操作对象</param>
    /// <param name="dbProvider">数据库提供程序</param>
    /// <param name="dbMaintenance">数据库维护对象</param>
    public MySqlCodeFirst(AdoProvider ado, IDbProvider dbProvider, DbMaintenanceBase dbMaintenance)
        : base(ado, dbProvider, dbMaintenance)
    {
    }

    /// <summary>建表、加列和索引变更会隐式提交，调用方必须在外部事务开始前完成结构准备。</summary>
    protected override void EnsureSchemaChangeAllowed()
    {
        if (Ado.Transaction != null)
            throw new InvalidOperationException("Prepare table columns and indexes before starting a MySQL transaction; DDL would implicitly commit it.");
    }
}
