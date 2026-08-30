namespace TORM.IoTDB.Attributes;

/// <summary>
/// 声明表模型实体对应的 IoTDB 表名。
/// </summary>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
public sealed class IoTdbTableAttribute : Attribute
{
    /// <summary>
    /// 初始化表名声明。
    /// </summary>
    public IoTdbTableAttribute(string tableName)
    {
        IoTdbIdentifier.Validate(tableName, nameof(tableName));
        TableName = tableName;
    }

    /// <summary>
    /// 物理表名。
    /// </summary>
    public string TableName { get; }
}
