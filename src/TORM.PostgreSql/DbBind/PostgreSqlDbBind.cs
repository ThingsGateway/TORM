

namespace TORM;

/// <summary>
/// PostgreSQL数据库类型绑定，处理PostgreSQL特有的类型转换
/// </summary>
public sealed class PostgreSqlDbBind : DbBindBase
{
    /// <summary>Npgsql 的结果列类型由 PostgreSQL 类型标识决定，不随行值变化。</summary>
    protected override bool HasFixedFieldTypes => true;

    /// <summary>识别美元引用及转义字符串，数组方括号仍按可执行表达式处理。</summary>
    public override int GetSqlLiteralOrCommentEnd(string sql, int index)
    {
        if (sql[index] == '[') return index;
        if (sql[index] == '\'' && index > 0 && (sql[index - 1] is 'e' or 'E') &&
            (index == 1 || !(char.IsLetterOrDigit(sql[index - 2]) || sql[index - 2] == '_')))
            return SkipSqlQuotedText(sql, index, true);
        if (sql[index] == '$' && (index == 0 || !(char.IsLetterOrDigit(sql[index - 1]) || sql[index - 1] is '_' or '$')))
        {
            var end = index + 1;
            if (end < sql.Length && sql[end] != '$' && !(char.IsLetter(sql[end]) || sql[end] == '_'))
                return index;
            while (end < sql.Length && (char.IsLetterOrDigit(sql[end]) || sql[end] == '_')) end++;
            if (end < sql.Length && sql[end] == '$')
            {
                var delimiter = sql.AsSpan(index, end - index + 1);
                var closing = sql.AsSpan(end + 1).IndexOf(delimiter, StringComparison.Ordinal);
                return closing < 0 ? sql.Length : end + 1 + closing + delimiter.Length;
            }
        }
        return base.GetSqlLiteralOrCommentEnd(sql, index);
    }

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
        if (upper == "DATE" || upper.Contains("TIMESTAMP")) return typeof(DateTime);
        if (upper == "TIME" || upper.StartsWith("TIME ", StringComparison.Ordinal)) return typeof(TimeSpan);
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

    /// <summary>普通参数与二进制COPY共用当前列映射；无符号整数扩大到可用类型，字节数组原样交给Npgsql写入bytea，不转换成SQL字面量。</summary>
    public override object ConvertParameterValue(object? value, Type propertyType)
    {
        if (value == null || value == DBNull.Value)
            return DBNull.Value;

        var type = propertyType;
        if (type.IsGenericType)
            type = type.IsInstanceOfType(value) ? value.GetType() : Nullable.GetUnderlyingType(type) ?? type;

        if (type.IsEnum)
            return EnumAsString ? value.ToString()! : Convert.ToInt32(value);

        if (value is uint unsignedInt) return (long)unsignedInt;
        if (value is ushort unsignedShort) return (int)unsignedShort;
        if (value is ulong unsignedLong) return (decimal)unsignedLong;

        return value;
    }

    /// <inheritdoc/>
    public override object? ConvertToClrValue(object? value, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] Type targetType)
    {
        if (value == null || value == DBNull.Value)
            return null;

        var type = Nullable.GetUnderlyingType(targetType) ?? targetType;
        if (type == typeof(DateTime))
            return NormalizeDateTimeKind((DateTime)Convert.ChangeType(value, type), UnspecifiedDateTimeKind);

        if (value.GetType() == targetType)
            return value;

        if (value.GetType() == type)
            return value;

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
