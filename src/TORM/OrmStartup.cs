//------------------------------------------------------------------------------
//  此代码版权声明为全文件覆盖，如有原作者特别声明，会在下方手动补充
//  此代码版权（除特别声明外的代码）归作者本人Diego所有
//  源代码使用协议遵循本仓库的开源协议及附加协议
//  Gitee源代码仓库：https://gitee.com/diego2098/ThingsGateway
//  Github源代码仓库：https://github.com/kimdiego2098/ThingsGateway
//  使用文档：https://thingsgateway.cn/
//  QQ群：605534569
//------------------------------------------------------------------------------

using Microsoft.Extensions.DependencyInjection;
using TUtility.Json.Extension;


namespace TORM;

/// <summary>
/// ORM启动配置类
/// </summary>
public class OrmStartup : AppStartup
{
    /// <summary>
    /// 启动顺序
    /// </summary>
    public override int Order => 200;

    /// <summary>
    /// 配置服务
    /// </summary>
    /// <param name="services">服务集合</param>
    public override void ConfigureServices(IServiceCollection services)
    {
        SystemTextJsonService.AddDefaultResolver(OrmJsonSerializerContext.Default);
    }
}
