

namespace TORM;

/// <summary>
/// MySQL数据库类型绑定，处理MySQL特有的类型转换
/// </summary>
public sealed class MySqlDbBind : DbBindBase
{
    /// <summary>MySqlConnector 按结果列定义返回稳定的 CLR 类型，可在读取行之前选择类型化物化计划。</summary>
    protected override bool HasFixedFieldTypes => true;

    /// <summary>批量 DATETIME 沿用输入墙钟时间；去除 CLR 时区标记，避免原生驱动转为 UTC 或按连接日期种类拒绝输入。</summary>
    public override object ConvertBulkCopyValue(object? value, Type propertyType)
    {
        var converted = ConvertParameterValue(value, propertyType);
        return converted switch
        {
            DateTimeOffset offset => offset.DateTime,
            DateTime dateTime => DateTime.SpecifyKind(dateTime, DateTimeKind.Unspecified),
            _ => converted
        };
    }

    /// <summary>按默认 MySQL 转义规则识别字符串、井号与非嵌套块注释，减号注释须带空白边界。</summary>
    public override int GetSqlLiteralOrCommentEnd(string sql, int index)
    {
        if (sql[index] is '\'' or '"') return SkipSqlQuotedText(sql, index, true);
        if (sql[index] == '/' && index + 1 < sql.Length && sql[index + 1] == '*')
            return SkipSqlBlockComment(sql, index, false);
        if (sql[index] == '#')
        {
            var end = index + 1;
            while (end < sql.Length && sql[end] is not ('\r' or '\n')) end++;
            return end;
        }
        if (sql[index] == '-' && index + 2 < sql.Length && sql[index + 1] == '-' && !char.IsWhiteSpace(sql[index + 2]))
            return index;
        return base.GetSqlLiteralOrCommentEnd(sql, index);
    }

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
        if (upper == "DATE" || upper.Contains("DATETIME") || upper.Contains("TIMESTAMP")) return typeof(DateTime);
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

        var type = propertyType;
        if (type.IsGenericType)
            type = type.IsInstanceOfType(value) ? value.GetType() : Nullable.GetUnderlyingType(type) ?? type;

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

        if (type == typeof(Guid) && value is string guidStr)
            return Guid.Parse(guidStr);

        if (type == typeof(bool))
            return Convert.ToInt64(value) != 0;

        return Convert.ChangeType(value, type);
    }
}
