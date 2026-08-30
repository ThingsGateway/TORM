using System.Text.Json.Serialization;

namespace TORM.IoTDB;

/// <summary>
/// TORM 对 IoTDB 原生数据类型的显式映射。
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<IoTdbDataType>))]
public enum IoTdbDataType
{
    /// <summary>
    /// 根据 CLR 属性推导类型。
    /// </summary>
    Auto,

    /// <summary>
    /// 布尔类型。
    /// </summary>
    Boolean,

    /// <summary>
    /// 32 位整数类型。
    /// </summary>
    Int32,

    /// <summary>
    /// 64 位整数类型。
    /// </summary>
    Int64,

    /// <summary>
    /// 单精度浮点类型。
    /// </summary>
    Float,

    /// <summary>
    /// 双精度浮点类型。
    /// </summary>
    Double,

    /// <summary>
    /// 字符串类型。
    /// </summary>
    String,

    /// <summary>
    /// 二进制类型。
    /// </summary>
    Blob,

    /// <summary>
    /// 日期类型，仅用于表模型字段声明。
    /// </summary>
    Date
}
