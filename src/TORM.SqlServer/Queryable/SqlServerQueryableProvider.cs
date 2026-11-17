

namespace TORM;

/// <summary>
/// SqlServer查询操作
/// </summary>
public class SqlServerQueryableProvider<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>
    : OrmQueryableProvider<T> where T : class
{
    /// <summary>
    /// 构造函数
    /// </summary>
    /// <param name="ado">ADO操作对象</param>
    /// <param name="dbProvider">数据库提供程序</param>
    public SqlServerQueryableProvider(AdoProvider ado, IDbProvider dbProvider) : base(ado, dbProvider) { }
}
