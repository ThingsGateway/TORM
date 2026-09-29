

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
}
