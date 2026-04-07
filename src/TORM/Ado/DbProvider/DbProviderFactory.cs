//------------------------------------------------------------------------------
//  此代码版权声明为全文件覆盖，如有原作者特别声明，会在下方手动补充
//  此代码版权（除特别声明外的代码）归作者本人Diego所有
//  源代码使用协议遵循本仓库的开源协议及附加协议
//  Gitee源代码仓库：https://gitee.com/diego2098/ThingsGateway
//  Github源代码仓库：https://github.com/kimdiego2098/ThingsGateway
//  使用文档：https://thingsgateway.cn/
//  QQ群：605534569
//------------------------------------------------------------------------------

namespace TORM;

/// <summary>
/// 数据库提供程序工厂
/// </summary>
public static class DbProviderFactory
{
    /// <summary>
    /// 根据数据库类型创建对应的提供程序
    /// </summary>
    public static IDbProvider Create(DatabaseType dbType) => dbType switch
    {
        DatabaseType.MySql => new MySqlProvider(),
        DatabaseType.SqlServer => new SqlServerProvider(),
        DatabaseType.Sqlite => new SqliteProvider(),
        DatabaseType.PostgreSql => new PostgreSqlProvider(),
        DatabaseType.QuestDb => new QuestDbProvider(),
        _ => throw new NotSupportedException($"不支持的数据库类型: {dbType}"),
    };
}
