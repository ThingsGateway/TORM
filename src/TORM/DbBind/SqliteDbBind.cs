//------------------------------------------------------------------------------
//  此代码版权声明为全文件覆盖，如有原作者特别声明，会在下方手动补充
//  此代码版权（除特别声明外的代码）归作者本人Diego所有
//  源代码使用协议遵循本仓库的开源协议及附加协议
//  Gitee源代码仓库：https://gitee.com/diego2098/ThingsGateway
//  Github源代码仓库：https://github.com/kimdiego2098/ThingsGateway
//  使用文档：https://thingsgateway.cn/
//  QQ群：605534569
//------------------------------------------------------------------------------

namespace TORM;

/// <summary>
/// SQLite数据库类型绑定，处理SQLite特有的类型转换
/// </summary>
public sealed class SqliteDbBind : DbBindBase
{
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
            return EnumAsString ? value.ToString()! : Convert.ChangeType(value, Enum.GetUnderlyingType(type));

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
