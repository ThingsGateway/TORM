

namespace TORM;

/// <summary>
/// SQLite数据库类型绑定，处理SQLite特有的类型转换
/// </summary>
public sealed class SqliteDbBind : DbBindBase
{
    /// <summary>SQLite 块注释不嵌套，内部再次出现起始符不能吞掉结束符之后的真实参数。</summary>
    public override int GetSqlLiteralOrCommentEnd(string sql, int index)
    {
        if (sql[index] == '/' && index + 1 < sql.Length && sql[index + 1] == '*')
            return SkipSqlBlockComment(sql, index, false);
        return base.GetSqlLiteralOrCommentEnd(sql, index);
    }

    private static readonly HashSet<string> _supportedDbTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "TEXT", "INTEGER", "REAL", "BLOB", "NUMERIC",
        "VARCHAR", "CHAR", "CLOB",
        "INT", "BIGINT", "SMALLINT", "TINYINT", "MEDIUMINT",
        "FLOAT", "DOUBLE", "DECIMAL",
        "BOOLEAN", "DATE", "DATETIME", "TIMESTAMP",
        "BLOB", "NONE"
    };

    /// <inheritdoc/>
    protected override HashSet<string> SupportedDbTypes => _supportedDbTypes;

    /// <inheritdoc/>
    public override string GetDbTypeName(Type clrType)
    {
        var type = Nullable.GetUnderlyingType(clrType) ?? clrType;

        if (type == typeof(string) || type == typeof(Guid) || type == typeof(DateTimeOffset) || type == typeof(TimeSpan))
            return "TEXT";
        if (type == typeof(int) || type == typeof(long) || type == typeof(short) || type == typeof(byte) || type == typeof(bool)
            || type == typeof(uint) || type == typeof(ulong) || type == typeof(ushort) || type == typeof(sbyte))
            return "INTEGER";
        if (type == typeof(float) || type == typeof(double) || type == typeof(decimal))
            return "REAL";
        if (type == typeof(byte[]))
            return "BLOB";
        if (type == typeof(DateTime))
            return "TEXT";
        if (type.IsEnum)
            return EnumAsString ? "TEXT" : "INTEGER";

        return "TEXT";
    }

    /// <inheritdoc/>
    public override Type GetClrType(string dbTypeName)
    {
        return dbTypeName.ToUpperInvariant() switch
        {
            "INTEGER" or "INT" or "BIGINT" or "SMALLINT" or "TINYINT" => typeof(long),
            "REAL" or "FLOAT" or "DOUBLE" => typeof(double),
            "BLOB" => typeof(byte[]),
            _ => typeof(string),
        };
    }

    /// <inheritdoc/>
    public override object ConvertParameterValue(object? value, Type propertyType)
    {
        if (value == null || value == DBNull.Value)
            return DBNull.Value;

        var type = Nullable.GetUnderlyingType(propertyType) ?? propertyType;


        if (type.IsEnum)
            return EnumAsString ? value.ToString()! : Convert.ToInt32(value);

        if (type.IsNullNumber())
            return value;

        if (type == typeof(bool))
            return (bool)value ? 1 : 0;

        if (type == typeof(Guid))
            return value.ToString()!;

        if (type == typeof(DateTimeOffset))
            return ((DateTimeOffset)value).ToString("o");

        if (type == typeof(TimeSpan))
            return ((TimeSpan)value).ToString("c");

        return value;
    }
}
