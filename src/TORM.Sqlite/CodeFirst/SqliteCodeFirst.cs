

namespace TORM;

/// <summary>
/// SQLite CodeFirst实现
/// </summary>
public sealed class SqliteCodeFirst : CodeFirstBase
{
    /// <summary>
    /// 构造函数
    /// </summary>
    /// <param name="ado">ADO操作对象</param>
    /// <param name="dbProvider">数据库提供程序</param>
    /// <param name="dbMaintenance">数据库维护对象</param>
    public SqliteCodeFirst(AdoProvider ado, IDbProvider dbProvider, DbMaintenanceBase dbMaintenance)
        : base(ado, dbProvider, dbMaintenance)
    {
    }

    /// <summary>每个连接首次自动写入都应用自身的日志和同步选项，不能因另一连接已建表而省略。</summary>
    protected override Task PrepareAutomaticTableAsync(bool tableInitialized, CancellationToken cancellationToken)
        => IsDatabasePrepared ? Task.CompletedTask : InitDatabaseAsync(cancellationToken);
}
