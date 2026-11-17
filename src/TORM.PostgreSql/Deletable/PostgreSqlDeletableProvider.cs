

namespace TORM;

/// <summary>
/// PostgreSQL删除操作
/// </summary>
public class PostgreSqlDeletableProvider<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>
    : DeletableProvider<T> where T : class
{
    /// <summary>
    /// 构造函数
    /// </summary>
    /// <param name="ado">ADO接口</param>
    /// <param name="dbProvider">数据库提供程序</param>
    /// <param name="entities">实体集合</param>
    public PostgreSqlDeletableProvider(AdoProvider ado, IDbProvider dbProvider, IEnumerable<T>? entities = null) : base(ado, dbProvider, entities) { }
}
