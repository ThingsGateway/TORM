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
/// MySQL数据库类型绑定，处理MySQL特有的类型转换
/// </summary>
public sealed class MySqlDbBind : DbBindBase
{
    private static readonly HashSet<string> _supportedDbTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "VARCHAR", "CHAR", "TEXT", "TINYTEXT", "MEDIUMTEXT", "LONGTEXT",
        "INT", "BIGINT", "SMALLINT", "TINYINT", "MEDIUMINT",
        "FLOAT", "DOUBLE", "DECIMAL", "NUMERIC",
        "DATETIME", "DATE", "TIME", "TIMESTAMP", "YEAR",
        "BLOB", "TINYBLOB", "MEDIUMBLOB", "LONGBLOB", "BINARY", "VARBINARY",
        "JSON",
        "ENUM", "SET"
    };

    /// <inheritdoc/>
    protected override HashSet<string> SupportedDbTypes => _supportedDbTypes;

    /// <inheritdoc/>
    public override string GetJsonDbTypeName() => "JSON";

    /// <inheritdoc/>
    public override string GetDbTypeName(Type clrType)
    {
        var type = Nullable.GetUnderlyingType(clrType) ?? clrType;

        if (type == typeof(string)) return "longtext";
        if (type == typeof(int)) return "int";
        if (type == typeof(long)) return "bigint";
        if (type == typeof(short)) return "smallint";
        if (type == typeof(byte) || type == typeof(sbyte)) return "tinyint";
        if (type == typeof(bool)) return "tinyint(1)";
        if (type == typeof(float)) return "float";
        if (type == typeof(double)) return "double";
        if (type == typeof(decimal)) return "decimal(18,6)";
        if (type == typeof(DateTime)) return "datetime";
        if (type == typeof(DateTimeOffset)) return "datetime";
        if (type == typeof(TimeSpan)) return "time";
        if (type == typeof(Guid)) return "varchar(36)";
        if (type == typeof(byte[])) return "longblob";
        if (type == typeof(uint)) return "int unsigned";
        if (type == typeof(ulong)) return "bigint unsigned";
        if (type == typeof(ushort)) return "smallint unsigned";
        if (type.IsEnum) return EnumAsString ? "varchar(128)" : "int";

        return "longtext";
    }

    /// <inheritdoc/>
    public override Type GetClrType(string dbTypeName)
    {
        var upper = dbTypeName.ToUpperInvariant();
        if (upper.Contains("BIGINT")) return typeof(long);
        if (upper.Contains("SMALLINT")) return typeof(short);
        if (upper.Contains("TINYINT")) return upper.Contains("(1)") ? typeof(bool) : typeof(byte);
        if (upper.Contains("INT")) return typeof(int);
        if (upper.Contains("DECIMAL") || upper.Contains("NUMERIC")) return typeof(decimal);
        if (upper == "FLOAT") return typeof(float);
        if (upper == "DOUBLE") return typeof(double);
        if (upper.Contains("DATETIME") || upper.Contains("TIMESTAMP")) return typeof(DateTime);
        if (upper == "TIME") return typeof(TimeSpan);
        if (upper.Contains("BLOB") || upper.Contains("BINARY")) return typeof(byte[]);
        if (upper == "JSON") return typeof(string);
        return typeof(string);
    }

    /// <inheritdoc/>
    public override string ApplyStringLength(string dbTypeName, int length)
    {
        if (length <= 0)
            return dbTypeName;

        if (dbTypeName.Contains('('))
            return dbTypeName;

        // MySQL 的 longtext/text 不支持长度修饰符，改用 varchar(n)
        if (dbTypeName.Equals("longtext", StringComparison.OrdinalIgnoreCase) ||
            dbTypeName.Equals("text", StringComparison.OrdinalIgnoreCase) ||
            dbTypeName.Equals("mediumtext", StringComparison.OrdinalIgnoreCase) ||
            dbTypeName.Equals("tinytext", StringComparison.OrdinalIgnoreCase))
        {
            return $"varchar({length})";
        }

        return $"{dbTypeName}({length})";
    }

    /// <inheritdoc/>
    public override object ConvertParameterValue(object? value, Type propertyType)
    {
        if (value == null || value == DBNull.Value)
            return DBNull.Value;

        var type = Nullable.GetUnderlyingType(propertyType) ?? propertyType;

        if (type.IsEnum)
            return EnumAsString ? value.ToString()! : Convert.ToInt32(value);

        if (type == typeof(Guid))
            return value.ToString()!;

        if (type == typeof(bool))
            return (bool)value ? 1 : 0;

        return value;
    }

    /// <inheritdoc/>
    public override object? ConvertToClrValue(object? value, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] Type targetType)
    {
        if (value == null || value == DBNull.Value)
            return null;

        var type = Nullable.GetUnderlyingType(targetType) ?? targetType;

        if (type.IsEnum)
        {
            if (value is string enumStr)
                return Enum.Parse(type, enumStr);
            return Enum.ToObject(type, Convert.ToInt64(value));
        }

        if (type == typeof(Guid) && value is string guidStr)
            return Guid.Parse(guidStr);

        if (type == typeof(bool))
            return Convert.ToInt64(value) != 0;

        return Convert.ChangeType(value, type);
    }
}
