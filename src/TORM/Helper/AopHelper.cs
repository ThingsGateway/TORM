//------------------------------------------------------------------------------
//  此代码版权声明为全文件覆盖，如有原作者特别声明，会在下方手动补充
//  此代码版权（除特别声明外的代码）归作者本人Diego所有
//  源代码使用协议遵循本仓库的开源协议及附加协议
//  Gitee源代码仓库：https://gitee.com/diego2098/ThingsGateway
//  Github源代码仓库：https://github.com/kimdiego2098/ThingsGateway
//  使用文档：https://thingsgateway.cn/
//  QQ群：605534569
//------------------------------------------------------------------------------

using TouchSocket.Core;

namespace TORM;

/// <summary>
/// AOP帮助类，提供通用的AOP值获取和类型赋值判断方法
/// </summary>
internal static class AopHelper
{
    /// <summary>
    /// 获取AOP处理后的值
    /// </summary>
    /// <param name="entity">实体对象</param>
    /// <param name="column">列信息</param>
    /// <param name="tableName">表名</param>
    /// <param name="dataExecutingType">数据执行类型</param>
    /// <param name="currentValue">当前值（为null时从实体对象读取）</param>
    /// <param name="aop">AOP提供程序</param>
    /// <param name="pool">DataExecutingEventArgs对象池</param>
    /// <param name="writeBackToEntity">是否将AOP回调后的值写回实体对象，默认为true</param>
    /// <returns>AOP处理后的值</returns>
    [UnconditionalSuppressMessage("Trimming", "IL2072", Justification = "<Pending>")]
    internal static object? GetAopValue(object entity, EntityColumnInfo column, string tableName, DataExecutingType dataExecutingType, object? currentValue, AopProvider aop, ObjectPool<DataExecutingEventArgs> pool, bool writeBackToEntity = true)
    {
        var value = currentValue ?? column.PropertyInfo.GetValueFast(entity);
        if (aop.OnDataExecuting != null)
        {
            var eventArgs = pool.TryGet() ?? new DataExecutingEventArgs();
            eventArgs.Reset(entity, column, tableName, dataExecutingType, value);
            aop.OnDataExecuting?.Invoke(eventArgs);
            value = eventArgs.Value;

            eventArgs.Reset(default, default, default, default, default);
            pool.TryPut(eventArgs);
        }

        if (writeBackToEntity)
        {
            var type = column.PropertyType;
            if (CanAssignValue(type, value))
            {
                column.PropertyInfo.SetValueFast(entity, value);
            }
            else
            {
                if (value != null && value.GetType() != type)
                {
                    column.PropertyInfo.SetValueFast(entity, value.ChangeTypeEx(type));
                }
            }
        }

        return value;
    }

    /// <summary>
    /// 判断值是否可以赋值给目标类型
    /// </summary>
    /// <param name="targetType">目标类型</param>
    /// <param name="value">值</param>
    /// <returns>是否可以赋值</returns>
    internal static bool CanAssignValue(Type targetType, object? value)
    {
        if (value == null)
            return !targetType.IsValueType || Nullable.GetUnderlyingType(targetType) != null;

        var actualType = Nullable.GetUnderlyingType(targetType) ?? targetType;
        return actualType.IsInstanceOfType(value);
    }
}
