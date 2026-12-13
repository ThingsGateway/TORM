

using Microsoft.Data.Sqlite;

using SQLitePCL;

using System.Data.Common;
using System.Globalization;
using System.Linq.Expressions;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;

using ColumnPlan = System.Action<TORM.SqliteDbBind, System.Data.Common.DbDataReader, object, int>;

namespace TORM;

/// <summary>
/// SQLite数据库类型绑定，处理SQLite特有的类型转换
/// </summary>
public sealed class SqliteDbBind : DbBindBase
{
    /// <summary>无类型表达式的数值比较使用 SQLite 原生 REAL 参数，避免 decimal 被文本亲和性排序。</summary>
    public override object ConvertComparisonValue(object value) => value is decimal number ? (double)number : value;

    /// <inheritdoc/>
    public override bool HasDynamicResultTypes => true;

    /// <summary>SQLite 声明的日期列按日期语义返回，表达式仍由当前值确定类型。</summary>
    public override Type GetResultFieldType(DbDataReader reader, int ordinal, DbColumn? column)
    {
        var name = column?.DataTypeName?.ToUpperInvariant() ?? string.Empty;
        return !string.IsNullOrEmpty(column?.BaseColumnName) && GetClrType(name) == typeof(DateTime)
            ? typeof(DateTime) : base.GetResultFieldType(reader, ordinal, column);
    }

    /// <summary>仅在 SQLite 空结果报告二进制占位时核对真实列声明，区分无声明列与声明 BLOB 的结构变化。</summary>
    /// <param name="reader">当前查询读取器，其来源标识由数据库元数据提供。</param>
    /// <param name="schema">同一次结果在消费行前读取的列元数据。</param>
    /// <param name="connection">同一次查询已经打开的连接，保持目录与事务视图一致。</param>
    /// <param name="commandTimeout">沿用当前连接的命令超时预算。</param>
    /// <param name="cancellationToken">查询取消时同时终止列声明读取。</param>
    public override async Task<HashSet<int>> GetUntypedResultColumnsAsync(DbDataReader reader, IReadOnlyList<DbColumn> schema, DbConnection connection, int commandTimeout, CancellationToken cancellationToken)
    {
        if (reader is not SqliteDataReader || reader.HasRows)
            return [];
        var unresolved = new HashSet<int>();
        var tables = new Dictionary<(string Catalog, string Table), HashSet<string>>();
        for (var index = 0; index < schema.Count; index++)
        {
            var column = schema[index];
            if (string.IsNullOrEmpty(column.BaseTableName) || string.IsNullOrEmpty(column.BaseColumnName)
                || !string.Equals(column.DataTypeName, "BLOB", StringComparison.OrdinalIgnoreCase))
                continue;
            var table = (Catalog: string.IsNullOrEmpty(column.BaseCatalogName) ? "main" : column.BaseCatalogName, Table: column.BaseTableName);
            if (!tables.TryGetValue(table, out var untyped))
            {
                untyped = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var command = connection.CreateCommand();
                await using var commandScope = command.ConfigureAwait(false);
                command.CommandTimeout = commandTimeout;
                command.CommandText = "SELECT name, type FROM pragma_table_xinfo(@table, @schema)";
                var tableParameter = command.CreateParameter();
                tableParameter.ParameterName = "@table";
                tableParameter.Value = table.Table;
                command.Parameters.Add(tableParameter);
                var schemaParameter = command.CreateParameter();
                schemaParameter.ParameterName = "@schema";
                schemaParameter.Value = table.Catalog;
                command.Parameters.Add(schemaParameter);
                var metadata = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
                await using var metadataScope = metadata.ConfigureAwait(false);
                while (await metadata.ReadAsync(cancellationToken).ConfigureAwait(false))
                {
                    if (await metadata.IsDBNullAsync(1, cancellationToken).ConfigureAwait(false) || string.IsNullOrWhiteSpace(metadata.GetString(1)))
                        untyped.Add(metadata.GetString(0));
                }
                tables.Add(table, untyped);
            }
            if (untyped.Contains(column.BaseColumnName))
                unresolved.Add(index);
        }
        return unresolved;
    }


    /// <summary>同一列的并发首次访问只编译一次。计划通过参数接收绑定器，随列元数据释放。</summary>
    private static readonly ConditionalWeakTable<EntityColumnInfo, Lazy<ColumnPlan>> ColumnPlans = new();

    /// <summary>每个客户端只绑定一次本地转换配置，读取每行时仍使用当前绑定器。</summary>
    private readonly ConditionalWeakTable<EntityColumnInfo, Action<DbDataReader, object, int>> _columnReaders = new();

    /// <summary>已验证的标量使用类型化物化；JSON 和复杂类型仍执行当前通用转换，原生编译环境保留元数据读写。</summary>
    public override Action<DbDataReader, object, int>? CreateColumnReader(EntityColumnInfo column, DbDataReader reader, int ordinal)
    {
        if (!RuntimeFeature.IsDynamicCodeSupported || column.IsJson)
            return null;

        if (_columnReaders.TryGetValue(column, out var existing))
            return existing;

        var type = Nullable.GetUnderlyingType(column.PropertyType) ?? column.PropertyType;
        if (type != typeof(int) && type != typeof(long) && type != typeof(double) && type != typeof(float) && type != typeof(bool) && type != typeof(string) && type != typeof(DateTime) && !type.IsEnum)
            return null;

        var plan = ColumnPlans.GetOrAdd(column, CreateColumnPlan, type).Value;
        return _columnReaders.GetOrAdd(column, static (_, state) =>
            (source, entity, index) => state.plan(state.bind, source, entity, index), (plan, bind: this));
    }

    /// <summary>仅由弱表中发布的实例执行编译，静态读取委托不保留首次查询的客户端或读取器。</summary>
    [RequiresDynamicCode("类型化物化计划仅在支持动态代码的运行时编译。")]
    private static Lazy<ColumnPlan> CreateColumnPlan(EntityColumnInfo column, Type type)
        => new(() => type == typeof(int) ? CompileColumnReader(column, static (bind, r, i, s) => bind.ReadNumber<int>(r, i, s))
            : type == typeof(long) ? CompileColumnReader(column, static (bind, r, i, s) => bind.ReadNumber<long>(r, i, s))
            : type == typeof(double) ? CompileColumnReader(column, static (bind, r, i, s) => bind.ReadNumber<double>(r, i, s))
            : type == typeof(float) ? CompileColumnReader(column, static (bind, r, i, s) => bind.ReadNumber<float>(r, i, s))
            : type == typeof(bool) ? CompileColumnReader(column, static (bind, r, i, s) => bind.ReadBoolean(r, i, s))
            : type == typeof(DateTime) ? CompileColumnReader(column, static (bind, r, i, s) => bind.ReadDateTime(r, i, s))
            : type.IsEnum ? CompileEnumColumnReader(column, type)
            : CompileColumnReader(column, static (bind, r, i, s) => bind.ReadString(r, i, s)));

    /// <summary>将当前绑定器传给类型化读取方法，标量直接赋给实体属性。</summary>
    [RequiresDynamicCode("类型化物化计划仅在支持动态代码的运行时编译。")]
    private static ColumnPlan CompileColumnReader<TValue>(EntityColumnInfo column, Func<SqliteDbBind, DbDataReader, int, int, TValue> read)
        => CompileColumnReader(column, (bind, reader, ordinal, storageType) => Expression.Invoke(Expression.Constant(read), bind, reader, ordinal, storageType));

    /// <summary>整数枚举直接赋值，文本和其它存储类型仍采用绑定器的解析与异常规则。</summary>
    [RequiresDynamicCode("类型化物化计划仅在支持动态代码的运行时编译。")]
    private static ColumnPlan CompileEnumColumnReader(EntityColumnInfo column, Type enumType)
    {
        Func<SqliteDbBind, DbDataReader, int, object?> fallback = (bind, reader, ordinal) => bind.ConvertToClrValue(reader.GetValue(ordinal), column.PropertyType);
        Expression<Func<DbDataReader, int, long>> integer = (reader, ordinal) => ReadInteger(reader, ordinal);
        return CompileColumnReader(column, (bind, reader, ordinal, storageType) => Expression.Condition(
            Expression.Equal(storageType, Expression.Constant(raw.SQLITE_INTEGER)),
            Expression.Convert(Expression.Call(((MethodCallExpression)integer.Body).Method, reader, ordinal), enumType),
            Expression.Convert(Expression.Invoke(Expression.Constant(fallback), bind, reader, ordinal), enumType)));
    }

    /// <summary>每列只读取一次当前行的存储类型，同时用于空值分支与标量转换，读取表达式不经过 object 中转。</summary>
    [RequiresDynamicCode("类型化物化计划仅在支持动态代码的运行时编译。")]
    private static ColumnPlan CompileColumnReader(EntityColumnInfo column, Func<ParameterExpression, ParameterExpression, ParameterExpression, ParameterExpression, Expression> createValue)
    {
        var bind = Expression.Parameter(typeof(SqliteDbBind), "bind");
        var reader = Expression.Parameter(typeof(DbDataReader), "reader");
        var entity = Expression.Parameter(typeof(object), "entity");
        var ordinal = Expression.Parameter(typeof(int), "ordinal");
        var storageType = Expression.Variable(typeof(int), "storageType");
        Expression value = createValue(bind, reader, ordinal, storageType);
        if (column.PropertyType != value.Type) value = Expression.Convert(value, column.PropertyType);
        value = Expression.Condition(Expression.Equal(storageType, Expression.Constant(raw.SQLITE_NULL)), Expression.Default(column.PropertyType), value);
        var instance = column.PropertyInfo.SetMethod!.IsStatic ? null : Expression.Convert(entity, column.PropertyInfo.DeclaringType!);
        var assign = Expression.Assign(Expression.Property(instance, column.PropertyInfo), value);
        Expression<Func<DbDataReader, int, int>> getStorageType = (source, index) => GetStorageType(source, index);
        var body = Expression.Block([storageType], Expression.Assign(storageType, Expression.Call(((MethodCallExpression)getStorageType.Body).Method, reader, ordinal)), assign);
        return Expression.Lambda<ColumnPlan>(body, bind, reader, entity, ordinal).Compile();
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
        var name = dbTypeName.Trim();
        var size = name.IndexOf('(');
        if (size >= 0) name = name[..size].TrimEnd();
        return name.ToUpperInvariant() switch
        {
            "INTEGER" or "INT" or "BIGINT" or "SMALLINT" or "TINYINT" => typeof(long),
            "REAL" or "FLOAT" or "DOUBLE" => typeof(double),
            "NUMERIC" or "DECIMAL" => typeof(decimal),
            "BOOL" or "BOOLEAN" => typeof(bool),
            "DATE" or "DATETIME" or "TIMESTAMP" => typeof(DateTime),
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
