//------------------------------------------------------------------------------
//  此代码版权声明为全文件覆盖，如有原作者特别声明，会在下方手动补充
//  此代码版权（除特别声明外的代码）归作者本人Diego所有
//  源代码使用协议遵循本仓库的开源协议及附加协议
//  Gitee源代码仓库：https://gitee.com/diego2098/ThingsGateway
//  Github源代码仓库：https://github.com/kimdiego2098/ThingsGateway
//  使用文档：https://runtime.thingsgateway.cn/
//  QQ群：605534569
//------------------------------------------------------------------------------

using System.Text;

namespace TORM;

/// <summary>
/// PostgreSQL数据库类型绑定，处理PostgreSQL特有的类型转换
/// </summary>
public sealed class PostgreSqlDbBind : DbBindBase
{
    private static readonly HashSet<string> _supportedDbTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "VARCHAR", "CHAR", "TEXT", "CHARACTER", "CHARACTER VARYING",
        "INTEGER", "BIGINT", "SMALLINT", "INT", "INT2", "INT4", "INT8",
        "BOOLEAN", "BOOL",
        "REAL", "DOUBLE PRECISION", "FLOAT4", "FLOAT8", "NUMERIC", "DECIMAL",
        "TIMESTAMP", "TIMESTAMPTZ", "DATE", "TIME", "TIMETZ", "INTERVAL",
        "UUID",
        "BYTEA",
        "JSON", "JSONB",
        "XML", "ARRAY"
    };

    /// <inheritdoc/>
    protected override HashSet<string> SupportedDbTypes => _supportedDbTypes;

    /// <inheritdoc/>
    public override string GetJsonDbTypeName() => "jsonb";

    /// <inheritdoc/>
    public override string GetDbTypeName(Type clrType)
    {
        var type = Nullable.GetUnderlyingType(clrType) ?? clrType;

        if (type == typeof(string)) return "text";
        if (type == typeof(int)) return "integer";
        if (type == typeof(long)) return "bigint";
        if (type == typeof(short)) return "smallint";
        if (type == typeof(byte) || type == typeof(sbyte)) return "smallint";
        if (type == typeof(bool)) return "boolean";
        if (type == typeof(float)) return "real";
        if (type == typeof(double)) return "double precision";
        if (type == typeof(decimal)) return "numeric(18,6)";
        if (type == typeof(DateTime)) return "timestamp";
        if (type == typeof(DateTimeOffset)) return "timestamptz";
        if (type == typeof(TimeSpan)) return "interval";
        if (type == typeof(Guid)) return "uuid";
        if (type == typeof(byte[])) return "bytea";
        if (type == typeof(uint)) return "bigint";
        if (type == typeof(ulong)) return "numeric(20,0)";
        if (type == typeof(ushort)) return "integer";
        if (type.IsEnum) return EnumAsString ? "varchar(128)" : "integer";

        return "text";
    }

    /// <inheritdoc/>
    public override Type GetClrType(string dbTypeName)
    {
        var upper = dbTypeName.ToUpperInvariant();
        if (upper.Contains("BIGINT") || upper == "INT8") return typeof(long);
        if (upper.Contains("SMALLINT") || upper == "INT2") return typeof(short);
        if (upper.Contains("INTEGER") || upper == "INT4" || upper == "INT") return typeof(int);
        if (upper.Contains("NUMERIC") || upper.Contains("DECIMAL")) return typeof(decimal);
        if (upper == "REAL" || upper == "FLOAT4") return typeof(float);
        if (upper.Contains("DOUBLE") || upper == "FLOAT8") return typeof(double);
        if (upper == "BOOLEAN" || upper == "BOOL") return typeof(bool);
        if (upper == "UUID") return typeof(Guid);
        if (upper == "BYTEA") return typeof(byte[]);
        if (upper == "TIMESTAMPTZ") return typeof(DateTimeOffset);
        if (upper.Contains("TIMESTAMP")) return typeof(DateTime);
        if (upper == "INTERVAL") return typeof(TimeSpan);
        if (upper == "JSONB" || upper == "JSON") return typeof(string);
        return typeof(string);
    }

    /// <inheritdoc/>
    public override string ApplyStringLength(string dbTypeName, int length)
    {
        if (length <= 0)
            return dbTypeName;

        if (dbTypeName.Contains('('))
            return dbTypeName;

        // PostgreSQL 的 text 类型不支持长度修饰符，改用 varchar(n)
        if (dbTypeName.Equals("text", StringComparison.OrdinalIgnoreCase))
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


        if (value is byte[] data)
        {
            using var sb = new ValueStringBuilder("E'");

            foreach (var byteValue in data)
            {
                if (byteValue >= 32 && byteValue < 127 && !char.IsControl((char)byteValue)) // 可打印的ASCII字符  
                {
                    sb.Append((char)byteValue);
                }
                else // 非打印字符或控制字符  
                {
                    sb.Append("\\\\");
                    sb.Append(Convert.ToString(byteValue, 8).PadLeft(3, '0'));
                }
            }
            return sb.ToString();
        }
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

    /// <inheritdoc/>
    public override string FormatSqlValue(object? value)
    {
        if (value is bool boolValue)
            return boolValue ? "TRUE" : "FALSE";
        return base.FormatSqlValue(value);
    }
}
