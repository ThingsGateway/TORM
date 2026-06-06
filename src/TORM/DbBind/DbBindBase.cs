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
/// 数据库类型绑定基类，提供默认虚方法实现，各数据库可继承覆盖
/// </summary>
public abstract class DbBindBase : IDbBind
{
    /// <summary>
    /// 获取当前数据库支持的类型名称集合（不区分大小写）
    /// </summary>
    protected abstract HashSet<string> SupportedDbTypes { get; }

    /// <inheritdoc/>
    public bool EnumAsString { get; set; }

    /// <inheritdoc/>
    public virtual string GetJsonDbTypeName() => "TEXT";

    /// <inheritdoc/>
    public abstract string GetDbTypeName(Type clrType);

    /// <inheritdoc/>
    public abstract Type GetClrType(string dbTypeName);

    /// <inheritdoc/>
    public virtual string ApplyStringLength(string dbTypeName, int length)
    {
        if (length <= 0)
            return dbTypeName;

        if (dbTypeName.Contains('('))
            return dbTypeName;

        return $"{dbTypeName}({length})";
    }

    /// <inheritdoc/>
    public virtual string ResolveColumnDataType(string columnDataType)
    {
        if (string.IsNullOrWhiteSpace(columnDataType))
            return columnDataType;

        if (!columnDataType.Contains(','))
            return columnDataType.Trim();

        var parts = columnDataType.Split(',');
        foreach (var part in parts)
        {
            var trimmedPart = part.Trim();
            if (string.IsNullOrEmpty(trimmedPart))
                continue;

            var typeName = ExtractTypeName(trimmedPart);
            if (SupportedDbTypes.Contains(typeName.ToUpperInvariant()))
                return trimmedPart;
        }

        return parts[0].Trim();
    }

    /// <summary>
    /// 从类型字符串中提取类型名称（去掉括号内的参数）
    /// 例如：nvarchar(50) -> nvarchar, varchar(255) -> varchar
    /// </summary>
    private static string ExtractTypeName(string dbTypeString)
    {
        var parenIndex = dbTypeString.IndexOf('(');
        return parenIndex > 0 ? dbTypeString.Substring(0, parenIndex).Trim() : dbTypeString.Trim();
    }

    /// <inheritdoc/>
    public virtual object ConvertParameterValue(object? value, Type propertyType)
    {
        if (value == null || value == DBNull.Value)
            return DBNull.Value;

        var type = Nullable.GetUnderlyingType(propertyType) ?? propertyType;

        if (type.IsEnum)
            return EnumAsString ? value.ToString()! : Convert.ToInt32(value);

        return value;
    }

    /// <inheritdoc/>
    public virtual object? ConvertToClrValue(object? value, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] Type targetType)
    {
        if (value == null || value == DBNull.Value)
            return null;

        var type = Nullable.GetUnderlyingType(targetType) ?? targetType;

        if (type.IsEnum)
        {
            if (value is string enumStr)
                return Enum.TryParse(type, enumStr,true,out var result)?result: Activator.CreateInstance(type);
            return Enum.ToObject(type, Convert.ToInt64(value));
        }
            
        if (type == typeof(bool) && value is not bool)
            return value.ToLong() != 0;

        if (type == typeof(Guid) && value is string guidStr)
            return Guid.Parse(guidStr);

        if (type == typeof(DateTimeOffset) && value is string dateTimeOffsetString)
            return DateTimeOffset.Parse(dateTimeOffsetString);

        if (type == typeof(TimeSpan) && value is string timeSpanString)
            return TimeSpan.Parse(timeSpanString);

        return Convert.ChangeType(value, type);
    }

    /// <inheritdoc/>
    public virtual string FormatSqlValue(object? value)
    {
        if (value == null || value == DBNull.Value)
            return "null";
        if (value is string str)
            return $"'{str.Replace("'", "''")}'";
        if (value is DateTime dateTimeValue)
            return $"'{dateTimeValue:yyyy-MM-dd HH:mm:ss.fff}'";
        if (value is DateTimeOffset dateTimeOffsetValue)
            return $"'{dateTimeOffsetValue:yyyy-MM-dd HH:mm:ss.fff zzz}'";
        if (value is byte[] bytes)
            return $"0x{Convert.ToHexString(bytes)}";
        if (value is Guid guid)
            return $"'{guid}'";
        if (value is bool boolValue)
            return boolValue ? "1" : "0";
        if (value is decimal decimalValue)
            return decimalValue.ToString(System.Globalization.CultureInfo.InvariantCulture);
        if (value is float floatValue)
            return floatValue.ToString(System.Globalization.CultureInfo.InvariantCulture);
        if (value is double doubleValue)
            return doubleValue.ToString(System.Globalization.CultureInfo.InvariantCulture);
        if (value is char charValue)
        {
            var charStr = charValue.ToString();
            return $"'{(charStr == "'" ? "''" : charStr)}'";
        }
        return value.ToString()!;
    }
}
