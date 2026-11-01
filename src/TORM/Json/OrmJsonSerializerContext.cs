

namespace TORM;

using System.Text.Json.Serialization;

/// <summary>
/// ORM JSON序列化上下文
/// </summary>
[JsonSerializable(typeof(DbColumnInfo[]))]
[JsonSerializable(typeof(List<DbColumnInfo>))]
[JsonSerializable(typeof(OrmCursorPosition))]
public partial class OrmJsonSerializerContext : JsonSerializerContext
{
}
