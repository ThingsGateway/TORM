
using System.Collections.Concurrent;
using System.Data.Common;
using System.Linq.Expressions;
using System.Runtime.CompilerServices;

using TUtility.Json.Extension;
using TUtility.StringExtension;

namespace TORM;

/// <summary>
/// 数据库类型绑定基类，提供默认虚方法实现，各数据库可继承覆盖
/// </summary>
public abstract class DbBindBase
{
    /// <summary>结果列类型是否可能随当前行变化，用于空表达式与动态存储类型处理。</summary>
    public virtual bool HasDynamicResultTypes => false;

    /// <summary>读取结果列语义类型，驱动的声明类型差异由具体绑定器处理。</summary>
    public virtual Type GetResultFieldType(DbDataReader reader, int ordinal, DbColumn? column) => reader.GetFieldType(ordinal);

    /// <summary>读取空结果中无法由驱动可靠确定类型的列序号；默认驱动无需额外目录查询。</summary>
    public virtual Task<HashSet<int>> GetUntypedResultColumnsAsync(DbDataReader reader, IReadOnlyList<DbColumn> schema, DbConnection connection, int commandTimeout, CancellationToken cancellationToken = default)
        => Task.FromResult(new HashSet<int>());

    /// <summary>无客户端状态的赋值计划按列元数据共享；弱键允许失效的实体元数据释放，不持有读取器或行值。</summary>
    private static readonly ConditionalWeakTable<EntityColumnInfo, ConcurrentDictionary<(Type FieldType, DateTimeKind? Kind), Action<DbDataReader, object, int>>> TypedColumnReaders = new();

    /// <summary>提供程序明确保证结果列的 CLR 类型不会跨行变化时，才能依据结果集元数据选择读取方法。</summary>
    protected virtual bool HasFixedFieldTypes => false;

    /// <summary>声明类型与驱动类型一致的标量直接读取并赋值；其它类型继续由当前绑定器转换。</summary>
    public virtual Action<DbDataReader, object, int>? CreateColumnReader(EntityColumnInfo column, DbDataReader reader, int ordinal)
    {
        if (!HasFixedFieldTypes || !RuntimeFeature.IsDynamicCodeSupported || column.IsJson)
            return null;

        var type = Nullable.GetUnderlyingType(column.PropertyType) ?? column.PropertyType;
        var fieldType = reader.GetFieldType(ordinal);
        if (type != fieldType && !(type.IsEnum && (fieldType == typeof(int) || fieldType == typeof(long) || fieldType == typeof(short) || fieldType == typeof(byte))))
            return null;
        var method = fieldType == typeof(int) ? nameof(DbDataReader.GetInt32)
            : fieldType == typeof(long) ? nameof(DbDataReader.GetInt64)
            : fieldType == typeof(short) ? nameof(DbDataReader.GetInt16)
            : fieldType == typeof(byte) ? nameof(DbDataReader.GetByte)
            : fieldType == typeof(bool) ? nameof(DbDataReader.GetBoolean)
            : fieldType == typeof(float) ? nameof(DbDataReader.GetFloat)
            : fieldType == typeof(double) ? nameof(DbDataReader.GetDouble)
            : fieldType == typeof(decimal) ? nameof(DbDataReader.GetDecimal)
            : fieldType == typeof(DateTime) ? nameof(DbDataReader.GetDateTime)
            : fieldType == typeof(Guid) ? nameof(DbDataReader.GetGuid)
            : fieldType == typeof(string) ? nameof(DbDataReader.GetString)
            : null;
        if (method == null)
            return null;

        var readers = TypedColumnReaders.GetValue(column, static _ => new());
        var key = (fieldType, type == typeof(DateTime) ? UnspecifiedDateTimeKind : null);
        if (readers.TryGetValue(key, out var existing))
            return existing;
        lock (readers)
        {
            if (readers.TryGetValue(key, out existing))
                return existing;
            var read = CompileColumnReader(column, method, type, key.Item2);
            readers[key] = read;
            return read;
        }
    }

    /// <summary>生成读取、日期种类恢复、空值分支及属性赋值；值类型不会经过 object 中转。</summary>
    [RequiresDynamicCode("类型化物化计划仅在支持动态代码的运行时编译。")]
    private static Action<DbDataReader, object, int> CompileColumnReader(EntityColumnInfo column, string method, Type valueType, DateTimeKind? kind)
    {
        var reader = Expression.Parameter(typeof(DbDataReader), "reader");
        var entity = Expression.Parameter(typeof(object), "entity");
        var ordinal = Expression.Parameter(typeof(int), "ordinal");
        Expression<Func<DbDataReader, int, object>> getValue = method switch
        {
            nameof(DbDataReader.GetInt32) => (source, index) => source.GetInt32(index),
            nameof(DbDataReader.GetInt64) => (source, index) => source.GetInt64(index),
            nameof(DbDataReader.GetInt16) => (source, index) => source.GetInt16(index),
            nameof(DbDataReader.GetByte) => (source, index) => source.GetByte(index),
            nameof(DbDataReader.GetBoolean) => (source, index) => source.GetBoolean(index),
            nameof(DbDataReader.GetFloat) => (source, index) => source.GetFloat(index),
            nameof(DbDataReader.GetDouble) => (source, index) => source.GetDouble(index),
            nameof(DbDataReader.GetDecimal) => (source, index) => source.GetDecimal(index),
            nameof(DbDataReader.GetDateTime) => (source, index) => source.GetDateTime(index),
            nameof(DbDataReader.GetGuid) => (source, index) => source.GetGuid(index),
            _ => (source, index) => source.GetString(index)
        };
        var call = getValue.Body is UnaryExpression conversion ? (MethodCallExpression)conversion.Operand : (MethodCallExpression)getValue.Body;
        Expression value = Expression.Call(reader, call.Method, ordinal);
        if (valueType == typeof(DateTime) && kind.HasValue)
        {
            Expression<Func<DateTime, DateTimeKind?, DateTime>> normalize = (date, dateKind) => NormalizeDateTimeKind(date, dateKind);
            value = Expression.Call(((MethodCallExpression)normalize.Body).Method, value, Expression.Constant(kind, typeof(DateTimeKind?)));
        }
        if (value.Type != valueType) value = Expression.Convert(value, valueType);
        if (value.Type != column.PropertyType) value = Expression.Convert(value, column.PropertyType);
        Expression<Func<DbDataReader, int, bool>> isDbNull = (source, index) => source.IsDBNull(index);
        value = Expression.Condition(Expression.Call(reader, ((MethodCallExpression)isDbNull.Body).Method, ordinal), Expression.Default(column.PropertyType), value);
        var instance = column.PropertyInfo.SetMethod!.IsStatic ? null : Expression.Convert(entity, column.PropertyInfo.DeclaringType!);
        var assign = Expression.Assign(Expression.Property(instance, column.PropertyInfo), value);
        return Expression.Lambda<Action<DbDataReader, object, int>>(assign, reader, entity, ordinal).Compile();
    }

    /// <summary>规范化原始查询比较参数，默认保持值以保留调用方已选定的标量合同。</summary>
    public virtual object ConvertComparisonValue(object value) => value;

    /// <summary>将标量转换为原生批量驱动的输入值，提供程序可保持其日期和传输格式约定。</summary>
    public virtual object ConvertBulkCopyValue(object? value, Type propertyType) => ConvertParameterValue(value, propertyType);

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

    /// <summary>声明无时区数据库时间的读取语义，已有 UTC 或本地时间标记保持不变。</summary>
    public DateTimeKind? UnspecifiedDateTimeKind { get; set; }

    /// <summary>恢复数据库未保存的时间种类，保留原始 Tick，避免按宿主本地时区二次换算。</summary>
    protected static DateTime NormalizeDateTimeKind(DateTime value, DateTimeKind? kind)
        => value.Kind == DateTimeKind.Unspecified && kind.HasValue ? DateTime.SpecifyKind(value, kind.Value) : value;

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

        var type = propertyType;
        if (type.IsGenericType)
            type = type.IsInstanceOfType(value) ? value.GetType() : Nullable.GetUnderlyingType(type) ?? type;

        if (type.IsEnum)
            return EnumAsString ? value.ToString()! : Convert.ToInt32(value);

        return value;
    }

    /// <summary>将数据库读取的值转换为指定的 CLR 类型，完全同型的值直接复用驱动结果。</summary>
    public virtual object? ConvertToClrValue(object? value, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] Type targetType)
    {
        if (value == null || value == DBNull.Value)
            return null;

        var type = Nullable.GetUnderlyingType(targetType) ?? targetType;
        if (type == typeof(DateTime))
            return NormalizeDateTimeKind(value is DateTime dateTime ? dateTime : value.ToDateTime(), UnspecifiedDateTimeKind);

        if (value.GetType() == targetType)
            return value;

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
