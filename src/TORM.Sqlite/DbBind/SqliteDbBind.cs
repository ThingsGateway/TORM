

using Microsoft.Data.Sqlite;

using SQLitePCL;

using System.Collections.Concurrent;
using System.Data.Common;
using System.Globalization;
using System.Linq.Expressions;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;

namespace TORM;

/// <summary>
/// SQLite数据库类型绑定，处理SQLite特有的类型转换
/// </summary>
public sealed class SqliteDbBind : DbBindBase
{
    /// <summary>按稳定列元数据缓存完整读取与赋值计划，数值直接以值类型流入实体，不经过 object 装箱。</summary>
    private readonly ConcurrentDictionary<EntityColumnInfo, Action<DbDataReader, object, int>> _columnReaders = new();

    /// <summary>已验证的标量使用类型化物化；JSON 和复杂类型仍执行当前通用转换，原生编译环境保留元数据读写。</summary>
    public override Action<DbDataReader, object, int>? CreateColumnReader(EntityColumnInfo column, DbDataReader reader, int ordinal)
    {
        if (!RuntimeFeature.IsDynamicCodeSupported || column.IsJson)
            return null;

        var type = Nullable.GetUnderlyingType(column.PropertyType) ?? column.PropertyType;
        if (type != typeof(int) && type != typeof(long) && type != typeof(double) && type != typeof(float) && type != typeof(bool) && type != typeof(string) && type != typeof(DateTime) && !type.IsEnum)
            return null;

        if (_columnReaders.TryGetValue(column, out var existing))
            return existing;
        lock (_columnReaders)
        {
            if (_columnReaders.TryGetValue(column, out existing))
                return existing;
            var read = type == typeof(int) ? CompileColumnReader(column, ReadNumber<int>)
                : type == typeof(long) ? CompileColumnReader(column, ReadNumber<long>)
                : type == typeof(double) ? CompileColumnReader(column, ReadNumber<double>)
                : type == typeof(float) ? CompileColumnReader(column, ReadNumber<float>)
                : type == typeof(bool) ? CompileColumnReader(column, ReadBoolean)
                : type == typeof(DateTime) ? CompileColumnReader(column, ReadDateTime)
                : type.IsEnum ? CompileEnumColumnReader(column, type)
                : CompileColumnReader(column, ReadString);
            _columnReaders[column] = read;
            return read;
        }
    }

    /// <summary>编译列读取与直接赋值；空值与非可空值类型默认值的规则与通用 setter 一致。</summary>
    [RequiresDynamicCode("类型化物化计划仅在支持动态代码的运行时编译。")]
    private static Action<DbDataReader, object, int> CompileColumnReader<TValue>(EntityColumnInfo column, Func<DbDataReader, int, int, TValue> read)
        => CompileColumnReader(column, (reader, ordinal, storageType) => Expression.Invoke(Expression.Constant(read), reader, ordinal, storageType));

    /// <summary>整数枚举直接赋值，文本和其它存储类型仍采用绑定器的解析与异常规则。</summary>
    [RequiresDynamicCode("类型化物化计划仅在支持动态代码的运行时编译。")]
    private Action<DbDataReader, object, int> CompileEnumColumnReader(EntityColumnInfo column, Type enumType)
    {
        Func<DbDataReader, int, object?> fallback = (reader, ordinal) => ConvertToClrValue(reader.GetValue(ordinal), column.PropertyType);
        Expression<Func<DbDataReader, int, long>> integer = (reader, ordinal) => ReadInteger(reader, ordinal);
        return CompileColumnReader(column, (reader, ordinal, storageType) => Expression.Condition(
            Expression.Equal(storageType, Expression.Constant(raw.SQLITE_INTEGER)),
            Expression.Convert(Expression.Call(((MethodCallExpression)integer.Body).Method, reader, ordinal), enumType),
            Expression.Convert(Expression.Invoke(Expression.Constant(fallback), reader, ordinal), enumType)));
    }

    /// <summary>每列只读取一次当前行的存储类型，同时用于空值分支与标量转换，读取表达式不经过 object 中转。</summary>
    [RequiresDynamicCode("类型化物化计划仅在支持动态代码的运行时编译。")]
    private static Action<DbDataReader, object, int> CompileColumnReader(EntityColumnInfo column, Func<ParameterExpression, ParameterExpression, ParameterExpression, Expression> createValue)
    {
        var reader = Expression.Parameter(typeof(DbDataReader), "reader");
        var entity = Expression.Parameter(typeof(object), "entity");
        var ordinal = Expression.Parameter(typeof(int), "ordinal");
        var storageType = Expression.Variable(typeof(int), "storageType");
        Expression value = createValue(reader, ordinal, storageType);
        if (column.PropertyType != value.Type) value = Expression.Convert(value, column.PropertyType);
        value = Expression.Condition(Expression.Equal(storageType, Expression.Constant(raw.SQLITE_NULL)), Expression.Default(column.PropertyType), value);
        var instance = column.PropertyInfo.SetMethod!.IsStatic ? null : Expression.Convert(entity, column.PropertyInfo.DeclaringType!);
        var assign = Expression.Assign(Expression.Property(instance, column.PropertyInfo), value);
        Expression<Func<DbDataReader, int, int>> getStorageType = (source, index) => GetStorageType(source, index);
        var body = Expression.Block([storageType], Expression.Assign(storageType, Expression.Call(((MethodCallExpression)getStorageType.Body).Method, reader, ordinal)), assign);
        return Expression.Lambda<Action<DbDataReader, object, int>>(body, reader, entity, ordinal).Compile();
    }

    /// <summary>读取当前行的动态存储类型；通用读取器仍通过其公开空值与字段类型合同判断。</summary>
    private static int GetStorageType(DbDataReader reader, int ordinal)
    {
        if (reader is SqliteDataReader sqlite)
            return raw.sqlite3_column_type(sqlite.Handle!, ordinal);
        if (reader.IsDBNull(ordinal)) return raw.SQLITE_NULL;
        var type = reader.GetFieldType(ordinal);
        return type == typeof(long) ? raw.SQLITE_INTEGER
            : type == typeof(double) ? raw.SQLITE_FLOAT
            : type == typeof(string) ? raw.SQLITE_TEXT
            : -1;
    }

    /// <summary>在已确认 INTEGER 且非空的当前行直接取值，通用读取器使用其类型化读取合同。</summary>
    private static long ReadInteger(DbDataReader reader, int ordinal)
        => reader is SqliteDataReader sqlite ? raw.sqlite3_column_int64(sqlite.Handle!, ordinal) : reader.GetInt64(ordinal);

    /// <summary>INTEGER 直接读取有效范围；整数溢出、REAL 到整数及文本仍使用原转换，保留默认值、舍入和异常语义。</summary>
    private TValue ReadNumber<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TValue>(DbDataReader reader, int ordinal, int storageType) where TValue : INumberBase<TValue>
    {
        if (storageType == raw.SQLITE_INTEGER)
        {
            var value = ReadInteger(reader, ordinal);
            if (typeof(TValue) != typeof(int) || value is >= int.MinValue and <= int.MaxValue)
                return TValue.CreateChecked(value);
            return (TValue)ConvertToClrValue(value, typeof(TValue))!;
        }
        if (storageType == raw.SQLITE_FLOAT && (typeof(TValue) == typeof(double) || typeof(TValue) == typeof(float)))
            return TValue.CreateChecked(reader is SqliteDataReader sqlite ? raw.sqlite3_column_double(sqlite.Handle!, ordinal) : reader.GetDouble(ordinal));
        return (TValue)ConvertToClrValue(reader.GetValue(ordinal), typeof(TValue))!;
    }

    /// <summary>INTEGER 布尔值按是否为零转换，其它存储形态继续采用绑定器已有的转换规则。</summary>
    private bool ReadBoolean(DbDataReader reader, int ordinal, int storageType)
        => storageType == raw.SQLITE_INTEGER ? ReadInteger(reader, ordinal) != 0 : (bool)ConvertToClrValue(reader.GetValue(ordinal), typeof(bool))!;

    /// <summary>TEXT 直接读取字符串，其它存储形态保留通用转换和异常语义。</summary>
    private string ReadString(DbDataReader reader, int ordinal, int storageType)
        => storageType == raw.SQLITE_TEXT ? reader.GetString(ordinal) : (string)ConvertToClrValue(reader.GetValue(ordinal), typeof(string))!;

    /// <summary>短日期文本在当前行内解码到栈缓冲，按连接合同恢复种类；其它存储形态沿用通用解析规则。</summary>
    private DateTime ReadDateTime(DbDataReader reader, int ordinal, int storageType)
    {
        if (storageType == raw.SQLITE_TEXT && reader is SqliteDataReader sqlite)
        {
            var encoded = raw.sqlite3_column_text(sqlite.Handle!, ordinal);
            var byteCount = raw.sqlite3_column_bytes(sqlite.Handle!, ordinal);
            if (byteCount <= 128)
            {
                var bytes = MemoryMarshal.CreateReadOnlySpan(in encoded.GetPinnableReference(), byteCount);
                Span<char> text = stackalloc char[128];
                var length = Encoding.UTF8.GetChars(bytes, text);
                return NormalizeDateTimeKind(ParseDateTime(text[..length]), UnspecifiedDateTimeKind);
            }
        }
        return NormalizeDateTimeKind(reader.GetValue(ordinal).ToDateTime(), UnspecifiedDateTimeKind);
    }

    /// <summary>使用当前文化和相同的日期格式顺序解析，UTC 后缀只指定 Kind，不改变墙钟值。</summary>
    private static DateTime ParseDateTime(ReadOnlySpan<char> text)
    {
        text = text.Trim();
        if (text.IsEmpty) return default;
        var utc = false;
        if (text.EndsWith(" UTC", StringComparison.OrdinalIgnoreCase))
        {
            utc = true;
            text = text[..^4];
        }
        else if (text[^1] == 'Z')
        {
            utc = true;
            text = text[..^1];
        }
        if (!DateTime.TryParse(text, out var date) &&
            !(text.Contains('-') && DateTime.TryParseExact(text, "yyyy-M-d", null, DateTimeStyles.None, out date)) &&
            !(text.Contains('/') && DateTime.TryParseExact(text, "yyyy/M/d", null, DateTimeStyles.None, out date)) &&
            !DateTime.TryParseExact(text, "yyyyMMddHHmmss", null, DateTimeStyles.None, out date) &&
            !DateTime.TryParseExact(text, "yyyyMMdd", null, DateTimeStyles.None, out date) &&
            !DateTime.TryParse(text, out date))
            date = default;
        return utc ? new DateTime(date.Ticks, DateTimeKind.Utc) : date;
    }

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

        var type = propertyType;
        if (type.IsGenericType)
            type = type.IsInstanceOfType(value) ? value.GetType() : Nullable.GetUnderlyingType(type) ?? type;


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
