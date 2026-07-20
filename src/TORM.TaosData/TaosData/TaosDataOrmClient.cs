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
/// ORM客户端，提供数据库操作的统一入口
/// </summary>
public partial class TaosDataOrmClient : OrmClient
{
    /// <inheritdoc/>
    public TaosDataOrmClient(ConnectionConfig config) : base(config)
    {
        throw new NotSupportedException();
    }

    /// <inheritdoc/>
    public TaosDataOrmClient(List<ConnectionConfig> configs) : base(configs)
    {
        throw new NotSupportedException();
    }
    private TaosDataAdo? _ado;
    /// <inheritdoc/>
    public override IAdo Ado => _ado;
    /// <inheritdoc/>
    public TaosDataOrmClient(string connectionString)
    {
        _ado = new TaosDataAdo(connectionString);
    }
}
