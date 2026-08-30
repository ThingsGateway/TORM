using System.Text.Json.Serialization;

namespace TORM.IoTDB;

/// <summary>
/// IoTDB Native API 使用的物理模型。
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<IoTdbModel>))]
public enum IoTdbModel
{
    /// <summary>
    /// 设备路径和 measurement 组成的树模型。
    /// </summary>
    Tree,

    /// <summary>
    /// TIME、TAG、ATTRIBUTE、FIELD 组成的表模型。
    /// </summary>
    Table
}
