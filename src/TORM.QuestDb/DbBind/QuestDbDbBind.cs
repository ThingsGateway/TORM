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
/// QuestDB数据绑定
/// </summary>
public sealed class QuestDbDbBind : DbBindBase
{
    private static readonly HashSet<string> s_supportedTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "BOOLEAN", "BYTE", "SHORT", "INT", "LONG",
        "FLOAT", "DOUBLE", "STRING", "SYMBOL", "CHAR",
        "TIMESTAMP", "DATE", "BINARY", "UUID"
    };

    /// <inheritdoc/>
    protected override HashSet<string> SupportedDbTypes => s_supportedTypes;

    /// <inheritdoc/>
    public override string GetJsonDbTypeName() => "STRING";

    /// <inheritdoc/>
    public override string GetDbTypeName(Type clrType)
    {
        var type = Nullable.GetUnderlyingType(clrType) ?? clrType;

        if (type == typeof(bool)) return "BOOLEAN";
        if (type == typeof(byte) || type == typeof(sbyte)) return "BYTE";
        if (type == typeof(short) || type == typeof(ushort)) return "SHORT";
        if (type == typeof(int) || type == typeof(uint)) return "INT";
        if (type == typeof(long) || type == typeof(ulong)) return "LONG";
        if (type == typeof(float)) return "FLOAT";
        if (type == typeof(double)) return "DOUBLE";
        if (type == typeof(decimal)) return "DOUBLE";
        if (type == typeof(string) || type == typeof(char)) return "STRING";
        if (type == typeof(DateTime) || type == typeof(DateTimeOffset)) return "TIMESTAMP";
        if (type == typeof(Guid)) return "UUID";
        if (type == typeof(byte[])) return "BINARY";
        if (type.IsEnum) return EnumAsString ? "STRING" : "INT";

        return "STRING";
    }

    /// <inheritdoc/>
    public override Type GetClrType(string dbTypeName)
    {
        var typeName = dbTypeName.ToUpperInvariant().Split('(')[0].Trim();

        return typeName switch
        {
            "BOOLEAN" => typeof(bool),
            "BYTE" => typeof(byte),
            "SHORT" => typeof(short),
            "INT" => typeof(int),
            "LONG" => typeof(long),
            "FLOAT" => typeof(float),
            "DOUBLE" => typeof(double),
            "STRING" or "SYMBOL" or "CHAR" => typeof(string),
            "TIMESTAMP" or "DATE" => typeof(DateTime),
            "BINARY" => typeof(byte[]),
            "UUID" => typeof(Guid),
            _ => typeof(string)
        };
    }

    /// <inheritdoc/>
    public override object ConvertParameterValue(object? value, Type propertyType)
    {
        if (value == null || value == DBNull.Value)
            return DBNull.Value;

        var type = Nullable.GetUnderlyingType(propertyType) ?? propertyType;

        if (type == typeof(Guid) && value is Guid guid)
            return guid.ToString();

        if (type == typeof(DateTimeOffset) && value is DateTimeOffset dto)
            return dto.ToString("yyyy-MM-dd HH:mm:ss.ffffff zzz");

        return base.ConvertParameterValue(value, propertyType);
    }
}
