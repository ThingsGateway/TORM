using System.Text.Json.Serialization;

namespace TORM.IoTDB;

/// <summary>
/// IoTDB 表模型列类别。时间列由 Tablet 的时间戳数组承载，不进入 Native API 的类别数组。
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<IoTdbColumnCategory>))]
public enum IoTdbColumnCategory
{
    /// <summary>
    /// 时间列。
    /// </summary>
    Time,

    /// <summary>
    /// TAG 列。
    /// </summary>
    Tag,

    /// <summary>
    /// ATTRIBUTE 列。
    /// </summary>
    Attribute,

    /// <summary>
    /// FIELD 列。
    /// </summary>
    Field
}
