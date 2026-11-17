
using TUtility.Json.Extension;
using TUtility.StringExtension;

namespace TORM;

/// <summary>
/// 数据库类型绑定基类，提供默认虚方法实现，各数据库可继承覆盖
/// </summary>
public abstract class DbBindBase
{
    /// <summary>返回引用或注释的结束偏移，可执行字符返回原偏移；默认支持嵌套注释，方言可覆盖。</summary>
    public virtual int GetSqlLiteralOrCommentEnd(string sql, int index) => SqlTextScanner.SkipLiteralOrComment(sql, index);

    /// <summary>供方言处理带可选反斜杠转义的引用文本，避免重复维护结束符扫描。</summary>
    protected static int SkipSqlQuotedText(string sql, int index, bool backslashEscapes) => SqlTextScanner.SkipQuotedText(sql, index, backslashEscapes);

    /// <summary>供方言明确选择块注释是否支持嵌套，渲染与批量改名共用同一次边界扫描。</summary>
    protected static int SkipSqlBlockComment(string sql, int index, bool nested) => SqlTextScanner.SkipBlockComment(sql, index, nested);

    /// <summary>
    /// 获取当前数据库支持的类型名称集合（不区分大小写）
    /// </summary>
    protected abstract HashSet<string> SupportedDbTypes { get; }

    /// <summary>是否将枚举类型存储为字符串。</summary>
    public bool EnumAsString { get; set; }

    /// <summary>获取 JSON 列使用的数据库类型名称。</summary>
    public virtual string GetJsonDbTypeName() => "TEXT";

    /// <summary>获取 CLR 类型对应的数据库类型名称。</summary>
    public abstract string GetDbTypeName(Type clrType);

    /// <summary>获取数据库类型名称对应的 CLR 类型。</summary>
    public abstract Type GetClrType(string dbTypeName);

    /// <summary>应用字符串长度到数据库类型名称，具体类型限制由数据库方言覆盖。</summary>
    /// <param name="dbTypeName">原始数据库类型名称。</param>
    /// <param name="length">字符串长度。</param>
    /// <returns>处理后的数据库类型名称。</returns>
    public virtual string ApplyStringLength(string dbTypeName, int length)
    {
        if (length <= 0)
            return dbTypeName;

        if (dbTypeName.Contains('('))
            return dbTypeName;

        return $"{dbTypeName}({length})";
    }

    /// <summary>解析逗号分隔的多数据库列类型配置，选取当前数据库支持的类型。</summary>
    /// <param name="columnDataType">列类型配置，例如 nvarchar(50),varchar(50),TEXT。</param>
    /// <returns>匹配的数据库类型字符串。</returns>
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

    /// <summary>将 CLR 值转换为数据库参数可接受的值。</summary>
    public virtual object ConvertParameterValue(object? value, Type propertyType)
    {
        if (value == null || value == DBNull.Value)
            return DBNull.Value;

        var type = Nullable.GetUnderlyingType(propertyType) ?? propertyType;

        if (type.IsEnum)
            return EnumAsString ? value.ToString()! : Convert.ToInt32(value);

        return value;
    }

    /// <summary>将数据库读取的值转换为指定的 CLR 类型。</summary>
    public virtual object? ConvertToClrValue(object? value, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] Type targetType)
    {
        if (value == null || value == DBNull.Value)
            return null;

        var type = Nullable.GetUnderlyingType(targetType) ?? targetType;

        if (type.IsEnum)
        {
            if (value is string enumStr)
                return Enum.TryParse(type, enumStr, true, out var result) ? result : Activator.CreateInstance(type);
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


        return value.ChangeTypeEx(type);

    }

    /// <summary>将 JSON 列的 CLR 值序列化为数据库可接受的值，空值使用数据库空值。</summary>
    public virtual object SerializeJsonValue(object? value)
    {
        if (value == null || value == DBNull.Value)
            return DBNull.Value;
        return value.ToSystemTextJsonString(false);
    }

    /// <summary>将数据库读取的 JSON 列反序列化为指定 CLR 类型，空白正文返回空值。</summary>
    public virtual object? DeserializeJsonValue(object? value, Type targetType)
    {
        if (value == null || value == DBNull.Value)
            return null;

        if (value is string jsonStr)
            if (!jsonStr.IsNullOrWhiteSpace())
                return jsonStr.FromSystemTextJsonString(targetType);
            else
                return null;
        return value;
    }

    /// <summary>将值格式化为 SQL 字面值；布尔值等数据库专属格式由方言覆盖。</summary>
    /// <param name="value">要格式化的值。</param>
    /// <returns>格式化后的 SQL 字面值字符串。</returns>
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
