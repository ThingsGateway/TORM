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
/// 数据执行类型
/// </summary>
public enum DataExecutingType
{
    /// <summary>
    /// 插入
    /// </summary>
    Insert,

    /// <summary>
    /// 更新
    /// </summary>
    Update,

    /// <summary>
    /// 插入或更新（UPSERT），不确定具体操作类型
    /// </summary>
    Upsert,

    /// <summary>
    /// 删除
    /// </summary>
    Delete
}

/// <summary>
/// 数据执行前事件参数
/// </summary>
public sealed class DataExecutingEventArgs
{
    /// <summary>
    /// 无参构造函数
    /// </summary>
    public DataExecutingEventArgs()
    {

    }
    /// <summary>
    /// 构造函数
    /// </summary>
    public DataExecutingEventArgs(object entity, EntityColumnInfo column, string tableName, DataExecutingType dataExecutingType, object? value)
    {
        Entity = entity;
        Column = column;
        TableName = tableName;
        DataExecutingType = dataExecutingType;
        Value = value;
    }


    /// <summary>
    /// 重置事件参数
    /// </summary>
    /// <param name="entity">实体对象</param>
    /// <param name="column">列信息</param>
    /// <param name="tableName">表名</param>
    /// <param name="dataExecutingType">执行类型</param>
    /// <param name="value">值</param>
    public void Reset(object entity, EntityColumnInfo column, string tableName, DataExecutingType dataExecutingType, object? value)
    {
        Entity = entity;
        Column = column;
        TableName = tableName;
        DataExecutingType = dataExecutingType;
        Value = value;
    }

    /// <summary>
    /// 当前实体
    /// </summary>
    public object? Entity { get; private set; }

    /// <summary>
    /// 当前列信息
    /// </summary>
    public EntityColumnInfo? Column { get; private set; }

    /// <summary>
    /// 当前表名
    /// </summary>
    public string? TableName { get; private set; }

    /// <summary>
    /// 当前操作类型
    /// </summary>
    public DataExecutingType DataExecutingType { get; private set; }

    /// <summary>
    /// 当前值，可在事件中修改
    /// </summary>
    public object? Value { get; set; }
}
