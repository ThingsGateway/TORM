//------------------------------------------------------------------------------
//  此代码版权声明为全文件覆盖，如有原作者特别声明，会在下方手动补充
//  此代码版权（除特别声明外的代码）归作者本人Diego所有
//  源代码使用协议遵循本仓库的开源协议及附加协议
//  Gitee源代码仓库：https://gitee.com/diego2098/ThingsGateway
//  Github源代码仓库：https://github.com/kimdiego2098/ThingsGateway
//  使用文档：https://thingsgateway.cn/
//  QQ群：605534569
//------------------------------------------------------------------------------

using System.Data.Common;

namespace TORM;

/// <summary>
/// AOP拦截器，用于SQL执行的前后事件拦截
/// </summary>
public sealed class AopProvider
{
    /// <summary>
    /// SQL执行前触发
    /// </summary>
    public Action<string, DbParameter[]?>? OnLogExecuting { get; set; }

    /// <summary>
    /// 插入或更新参数生成前触发，可修改列值
    /// </summary>
    public Action<DataExecutingEventArgs>? OnDataExecuting { get; set; }

    /// <summary>
    /// SQL执行后触发
    /// </summary>
    public Action<string, DbParameter[]?, TimeSpan>? OnLogExecuted { get; set; }

    /// <summary>
    /// SQL执行异常时触发
    /// </summary>
    public Action<string, DbParameter[]?, Exception>? OnError { get; set; }

    internal void CopyTo(AopProvider target)
    {
        target.OnLogExecuting = OnLogExecuting;
        target.OnDataExecuting = OnDataExecuting;
        target.OnLogExecuted = OnLogExecuted;
        target.OnError = OnError;
    }
}
