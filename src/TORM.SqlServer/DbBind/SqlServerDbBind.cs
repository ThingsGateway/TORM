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
/// SqlServer数据库类型绑定，处理SqlServer特有的类型转换
/// </summary>
public sealed class SqlServerDbBind : DbBindBase
{
    private static readonly HashSet<string> _supportedDbTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "NVARCHAR", "VARCHAR", "NCHAR", "CHAR", "TEXT", "NTEXT",
        "INT", "BIGINT", "SMALLINT", "TINYINT",
        "BIT",
        "REAL", "FLOAT",
        "DECIMAL", "NUMERIC", "MONEY", "SMALLMONEY",
        "DATETIME", "DATETIME2", "DATE", "TIME", "DATETIMEOFFSET", "SMALLDATETIME",
        "UNIQUEIDENTIFIER",
        "VARBINARY", "BINARY", "IMAGE",
        "XML", "JSON"
    };

    /// <inheritdoc/>
    protected override HashSet<string> SupportedDbTypes => _supportedDbTypes;

    /// <inheritdoc/>
    public override string GetDbTypeName(Type clrType)
    {
        var type = Nullable.GetUnderlyingType(clrType) ?? clrType;

        if (type == typeof(string)) return "nvarchar(max)";
        if (type == typeof(int)) return "int";
        if (type == typeof(long)) return "bigint";
        if (type == typeof(short)) return "smallint";
        if (type == typeof(byte)) return "tinyint";
        if (type == typeof(sbyte)) return "smallint";
        if (type == typeof(bool)) return "bit";
        if (type == typeof(float)) return "real";
        if (type == typeof(double)) return "float";
        if (type == typeof(decimal)) return "decimal(18,6)";
        if (type == typeof(DateTime)) return "datetime2";
        if (type == typeof(DateTimeOffset)) return "datetimeoffset";
        if (type == typeof(TimeSpan)) return "time";
        if (type == typeof(Guid)) return "uniqueidentifier";
        if (type == typeof(byte[])) return "varbinary(max)";
        if (type == typeof(uint)) return "bigint";
        if (type == typeof(ulong)) return "decimal(20,0)";
        if (type == typeof(ushort)) return "int";
        if (type.IsEnum) return EnumAsString ? "nvarchar(128)" : "int";

        return "nvarchar(max)";
    }

    /// <inheritdoc/>
    public override Type GetClrType(string dbTypeName)
    {
        var upper = dbTypeName.ToUpperInvariant();
        if (upper == "BIGINT") return typeof(long);
        if (upper == "INT") return typeof(int);
        if (upper == "SMALLINT") return typeof(short);
        if (upper == "TINYINT") return typeof(byte);
        if (upper == "BIT") return typeof(bool);
        if (upper == "REAL") return typeof(float);
        if (upper == "FLOAT") return typeof(double);
        if (upper.Contains("DECIMAL") || upper.Contains("NUMERIC") || upper.Contains("MONEY")) return typeof(decimal);
        if (upper.Contains("DATETIME") || upper == "DATE") return typeof(DateTime);
        if (upper == "DATETIMEOFFSET") return typeof(DateTimeOffset);
        if (upper == "TIME") return typeof(TimeSpan);
        if (upper == "UNIQUEIDENTIFIER") return typeof(Guid);
        if (upper.Contains("BINARY") || upper == "IMAGE") return typeof(byte[]);
        return typeof(string);
    }

    /// <inheritdoc/>
    public override string ApplyStringLength(string dbTypeName, int length)
    {
        if (length <= 0)
            return dbTypeName;

        if (dbTypeName.Contains('('))
        {
            // SQL Server 的 nvarchar(max)/varchar(max) 不能作为索引键，替换为指定长度
            if (dbTypeName.Contains("(max)", StringComparison.OrdinalIgnoreCase))
            {
                var baseTypeName = dbTypeName.Substring(0, dbTypeName.IndexOf('('));
                return $"{baseTypeName}({length})";
            }
            return dbTypeName;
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

        if (type == typeof(TimeSpan))
            return (TimeSpan)value;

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

        if (type == typeof(bool) && value is not bool)
            return Convert.ToInt64(value) != 0;

        return Convert.ChangeType(value, type);
    }
}
