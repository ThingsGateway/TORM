//------------------------------------------------------------------------------
//  此代码版权声明为全文件覆盖，如有原作者特别声明，会在下方手动补充
//  此代码版权（除特别声明外的代码）归作者本人Diego所有
//  源代码使用协议遵循本仓库的开源协议及附加协议
//  Gitee源代码仓库：https://gitee.com/diego2098/ThingsGateway
//  Github源代码仓库：https://github.com/kimdiego2098/ThingsGateway
//  使用文档：https://runtime.thingsgateway.cn/
//  QQ群：605534569
//------------------------------------------------------------------------------

using Npgsql;

using NpgsqlTypes;

using System.Data.Common;

namespace TORM;

/// <summary>
/// PostgreSQL更新操作
/// </summary>
public class PostgreSqlUpdatableProvider<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>
    : UpdatableProvider<T> where T : class
{
    /// <summary>
    /// 构造函数
    /// </summary>
    /// <param name="ado">ADO操作对象</param>
    /// <param name="dbProvider">数据库提供程序</param>
    /// <param name="entities">实体集合</param>
    public PostgreSqlUpdatableProvider(IAdo ado, IDbProvider dbProvider, IEnumerable<T>? entities = null) : base(ado, dbProvider, entities) { }

    /// <summary>
    /// 为 JSON 列创建 PostgreSQL jsonb 参数，避免 JSON 文本按 text 类型发送。
    /// </summary>
    /// <param name="parameterName">SQL 参数名。</param>
    /// <param name="parameterValue">参数值。</param>
    /// <param name="column">参数对应的实体列。</param>
    /// <returns>配置完成的 PostgreSQL 参数。</returns>
    protected override DbParameter CreateParameter(string parameterName, object? parameterValue, EntityColumnInfo? column)
    {
        var parameter = base.CreateParameter(parameterName, parameterValue, column);
        if (column?.IsJson == true && parameter is NpgsqlParameter npgsqlParameter)
            npgsqlParameter.NpgsqlDbType = NpgsqlDbType.Jsonb;
        return parameter;
    }
}
