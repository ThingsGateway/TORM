//------------------------------------------------------------------------------
//  此代码版权声明为全文件覆盖，如有原作者特别声明，会在下方手动补充
//  此代码版权（除特别声明外的代码）归作者本人Diego所有
//  源代码使用协议遵循本仓库的开源协议及附加协议
//  Gitee源代码仓库：https://gitee.com/diego2098/ThingsGateway
//  Github源代码仓库：https://github.com/kimdiego2098/ThingsGateway
//  使用文档：https://thingsgateway.cn/
//  QQ群：605534569
//------------------------------------------------------------------------------

using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;

namespace TDengine.Driver
{
    /// <summary>
    /// TDengine数据类型枚举
    /// </summary>
    public enum TDengineDataType
    {
        /// <summary>
        /// 空值，1字节
        /// </summary>
        TSDB_DATA_TYPE_NULL = 0,

        /// <summary>
        /// 布尔值，1字节
        /// </summary>
        TSDB_DATA_TYPE_BOOL = 1,

        /// <summary>
        /// 微整数，1字节
        /// </summary>
        TSDB_DATA_TYPE_TINYINT = 2,

        /// <summary>
        /// 小整数，2字节
        /// </summary>
        TSDB_DATA_TYPE_SMALLINT = 3,

        /// <summary>
        /// 整数，4字节
        /// </summary>
        TSDB_DATA_TYPE_INT = 4,

        /// <summary>
        /// 长整数，8字节
        /// </summary>
        TSDB_DATA_TYPE_BIGINT = 5,

        /// <summary>
        /// 单精度浮点数，4字节
        /// </summary>
        TSDB_DATA_TYPE_FLOAT = 6,

        /// <summary>
        /// 双精度浮点数，8字节
        /// </summary>
        TSDB_DATA_TYPE_DOUBLE = 7,

        /// <summary>
        /// 二进制字符串
        /// </summary>
        TSDB_DATA_TYPE_BINARY = 8,

        /// <summary>
        /// 时间戳，8字节
        /// </summary>
        TSDB_DATA_TYPE_TIMESTAMP = 9,

        /// <summary>
        /// Unicode字符串
        /// </summary>
        TSDB_DATA_TYPE_NCHAR = 10,

        /// <summary>
        /// 无符号微整数，1字节
        /// </summary>
        TSDB_DATA_TYPE_UTINYINT = 11,

        /// <summary>
        /// 无符号小整数，2字节
        /// </summary>
        TSDB_DATA_TYPE_USMALLINT = 12,

        /// <summary>
        /// 无符号整数，4字节
        /// </summary>
        TSDB_DATA_TYPE_UINT = 13,

        /// <summary>
        /// 无符号长整数，8字节
        /// </summary>
        TSDB_DATA_TYPE_UBIGINT = 14,

        /// <summary>
        /// JSON标签，4096字节
        /// </summary>
        TSDB_DATA_TYPE_JSONTAG = 15,

        /// <summary>
        /// 变长二进制
        /// </summary>
        TSDB_DATA_TYPE_VARBINARY = 16,

        /// <summary>
        /// 十进制数
        /// </summary>
        TSDB_DATA_TYPE_DECIMAL = 17,

        /// <summary>
        /// 二进制大对象
        /// </summary>
        TSDB_DATA_TYPE_BLOB = 18,

        /// <summary>
        /// 中等二进制大对象
        /// </summary>
        TSDB_DATA_TYPE_MEDIUMBLOB = 19,

        /// <summary>
        /// 几何类型
        /// </summary>
        TSDB_DATA_TYPE_GEOMETRY = 20,

        /// <summary>
        /// 64位十进制数
        /// </summary>
        TSDB_DATA_TYPE_DECIMAL64 = 21,

        /// <summary>
        /// 最大类型值
        /// </summary>
        TSDB_DATA_TYPE_MAX = 22,
    }

    /// <summary>
    /// TDengine初始化选项
    /// </summary>
    public enum TDengineInitOption
    {
        /// <summary>
        /// 区域设置
        /// </summary>
        TSDB_OPTION_LOCALE = 0,

        /// <summary>
        /// 字符集
        /// </summary>
        TSDB_OPTION_CHARSET = 1,

        /// <summary>
        /// 时区
        /// </summary>
        TSDB_OPTION_TIMEZONE = 2,

        /// <summary>
        /// 配置目录
        /// </summary>
        TSDB_OPTION_CONFIGDIR = 3,

        /// <summary>
        /// Shell活动计时器
        /// </summary>
        TSDB_OPTION_SHELL_ACTIVITY_TIMER = 4
    }

    /// <summary>
    /// TDengine无模式协议类型
    /// </summary>
    public enum TDengineSchemalessProtocol
    {
        /// <summary>
        /// 未知协议
        /// </summary>
        TSDB_SML_UNKNOWN_PROTOCOL = 0,

        /// <summary>
        /// Line协议
        /// </summary>
        TSDB_SML_LINE_PROTOCOL = 1,

        /// <summary>
        /// Telnet协议
        /// </summary>
        TSDB_SML_TELNET_PROTOCOL = 2,

        /// <summary>
        /// JSON协议
        /// </summary>
        TSDB_SML_JSON_PROTOCOL = 3
    }

    /// <summary>
    /// TDengine无模式精度
    /// </summary>
    public enum TDengineSchemalessPrecision
    {
        /// <summary>
        /// 未配置
        /// </summary>
        TSDB_SML_TIMESTAMP_NOT_CONFIGURED = 0,

        /// <summary>
        /// 小时
        /// </summary>
        TSDB_SML_TIMESTAMP_HOURS = 1,

        /// <summary>
        /// 分钟
        /// </summary>
        TSDB_SML_TIMESTAMP_MINUTES = 2,

        /// <summary>
        /// 秒
        /// </summary>
        TSDB_SML_TIMESTAMP_SECONDS = 3,

        /// <summary>
        /// 毫秒
        /// </summary>
        TSDB_SML_TIMESTAMP_MILLI_SECONDS = 4,

        /// <summary>
        /// 微秒
        /// </summary>
        TSDB_SML_TIMESTAMP_MICRO_SECONDS = 5,

        /// <summary>
        /// 纳秒
        /// </summary>
        TSDB_SML_TIMESTAMP_NANO_SECONDS = 6
    }

    /// <summary>
    /// Taos字段结构偏移量
    /// </summary>
    enum TaosField
    {
        /// <summary>
        /// 结构大小
        /// </summary>
        STRUCT_SIZE = 72,

        /// <summary>
        /// 名称长度
        /// </summary>
        NAME_LENGTH = 65,

        /// <summary>
        /// 类型偏移
        /// </summary>
        TYPE_OFFSET = 65,

        /// <summary>
        /// 字节偏移
        /// </summary>
        BYTES_OFFSET = 68,
    }

    /// <summary>
    /// TDengine元数据
    /// </summary>
    public class TDengineMeta
    {
        /// <summary>
        /// 列名
        /// </summary>
        public string name = string.Empty;

        /// <summary>
        /// 大小
        /// </summary>
        public int size;

        /// <summary>
        /// 类型
        /// </summary>
        public byte type;

        /// <summary>
        /// 精度
        /// </summary>
        public byte precision;

        /// <summary>
        /// 小数位数
        /// </summary>
        public byte scale;

        /// <summary>
        /// 获取类型名称
        /// </summary>
        /// <returns>类型名称</returns>
        public string TypeName()
        {
            return TDengineConstant.GetFieldTypeName((sbyte)type);
        }

        /// <summary>
        /// 获取扫描类型
        /// </summary>
        /// <returns>扫描类型</returns>
        [return: DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)]
        public Type ScanType()
        {
            return TDengineConstant.ScanType((sbyte)type);
        }
    }


    /// <summary>
    /// TDengine语句绑定结构
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct TAOS_STMT2_BIND
    {
        /// <summary>
        /// 列类型
        /// </summary>
        public int buffer_type;

        /// <summary>
        /// 缓冲区指针，存储一行或多行列值
        /// </summary>
        // array, one or more lines column value
        public IntPtr buffer;

        /// <summary>
        /// 长度数组，每个值的实际数据长度
        /// </summary>
        //array, actual data length for each value
        public IntPtr length;

        /// <summary>
        /// 空值标记数组，指示每个列值是否为空
        /// </summary>
        //array, indicates each column value is null or not
        public IntPtr is_null;

        /// <summary>
        /// 行数，缓冲区中的值数量
        /// </summary>
        // line number, or the values number in buffer
        public int num;
    }

    /// <summary>
    /// TDengine语句批量绑定结构
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct TAOS_STMT2_BINDV
    {
        /// <summary>
        /// 语句中的表数量
        /// </summary>
        public int count; // Number of tables in the statement

        /// <summary>
        /// 字符串数组指针
        /// </summary>
        public IntPtr tbnames; // Pointer to an array of strings (char**)

        /// <summary>
        /// TAOS_STMT2_BIND指针数组
        /// </summary>
        public IntPtr tags; // Pointer to an array of TAOS_STMT2_BIND pointers

        /// <summary>
        /// TAOS_STMT2_BIND指针数组
        /// </summary>
        public IntPtr bind_cols; // Pointer to an array of TAOS_STMT2_BIND pointers
    }


    /// <summary>
    /// TDengine多值绑定结构
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct TAOS_MULTI_BIND
    {
        /// <summary>
        /// 列类型
        /// </summary>
        // column type
        public int buffer_type;

        /// <summary>
        /// 缓冲区指针，存储一行或多行列值
        /// </summary>
        // array, one or more lines column value
        public IntPtr buffer;

        /// <summary>
        /// 缓冲区中元素的长度（对于binary和nchar类型，是最长元素的长度）
        /// </summary>
        //length of element in TAOS_MULTI_BIND.buffer (for binary and nchar it is the longest element's length)
        public UIntPtr buffer_length;

        /// <summary>
        /// 长度数组，每个值的实际数据长度
        /// </summary>
        //array, actual data length for each value
        public IntPtr length;

        /// <summary>
        /// 空值标记数组，指示每个列值是否为空
        /// </summary>
        //array, indicates each column value is null or not
        public IntPtr is_null;

        /// <summary>
        /// 行数，缓冲区中的值数量
        /// </summary>
        // line number, or the values number in buffer
        public int num;
    }

    /// <summary>
    /// User defined callback function for interface "QueryAsync()"
    /// ,actually is a delegate in .Net.
    /// This function aim to handle the taoRes which points to
    /// the caller method's sql resultset.
    /// </summary>
    /// <param name="param"> This parameter will sent by caller method (QueryAsync()).</param>
    /// <param name="taoRes"> This is the retrieved by caller method's sql.</param>
    /// <param name="code"> 0 for indicate operation success and negative for operation fail.</param>
    public delegate void QueryAsyncCallback(IntPtr param, IntPtr taoRes, int code);

    /// <summary>
    /// 用户定义的回调函数，用于接口"FetchRawBlockAsync()"
    /// 实际上是.Net中的委托。
    /// 此回调允许应用程序通过调用FetchRawBlockAsync()向前迭代获取批处理记录的每一行。
    /// 读取块中的所有记录后，应用程序需要在此回调函数中继续调用
    /// FetchRawBlockAsync()获取下一批记录进行处理，直到记录数为零
    /// </summary>
    /// <param name="param">由FetchRawBlockAsync传递的参数</param>
    /// <param name="taoRes">查询状态</param>
    /// <param name="numOfRows">获取的数据行数（不是整个查询结果集的函数）。
    /// 当数量为零（返回结果）或记录数为负数（查询失败）时。</param>
    public delegate void FetchRawBlockAsyncCallback(IntPtr param, IntPtr taoRes, int numOfRows);

    /// <summary>
    /// TMQ提交回调委托
    /// </summary>
    /// <param name="tmq">TMQ句柄</param>
    /// <param name="code">状态码</param>
    /// <param name="param">参数</param>
    [UnmanagedFunctionPointer(callingConvention: CallingConvention.Cdecl)]
    public delegate void TmqCommitCallback(IntPtr tmq, Int32 code, IntPtr param);

    /// <summary>
    /// TDengine服务器状态枚举
    /// </summary>
    public enum TsdbServerStatus
    {
        /// <summary>
        /// 服务不可用
        /// </summary>
        TSDB_SRV_STATUS_UNAVAILABLE = 0,

        /// <summary>
        /// 网络正常
        /// </summary>
        TSDB_SRV_STATUS_NETWORK_OK = 1,

        /// <summary>
        /// 服务正常
        /// </summary>
        TSDB_SRV_STATUS_SERVICE_OK = 2,

        /// <summary>
        /// 服务降级
        /// </summary>
        TSDB_SRV_STATUS_SERVICE_DEGRADED = 3,

        /// <summary>
        /// 服务正在退出
        /// </summary>
        TSDB_SRV_STATUS_EXTING = 4,
    }

    /// <summary>
    /// Taos字段扩展结构
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct TaosFieldE
    {
        /// <summary>
        /// 字段名称
        /// </summary>
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 65)]
        public string name;

        /// <summary>
        /// 字段类型
        /// </summary>
        public sbyte type;

        /// <summary>
        /// 精度
        /// </summary>
        public byte precision;

        /// <summary>
        /// 小数位数
        /// </summary>
        public byte scale;

        /// <summary>
        /// 字节数
        /// </summary>
        public int bytes;
    }

    /// <summary>
    /// Taos字段类型枚举
    /// </summary>
    public enum TaosFieldType
    {
        /// <summary>
        /// 普通列
        /// </summary>
        TAOS_FIELD_COL = 1,

        /// <summary>
        /// 标签列
        /// </summary>
        TAOS_FIELD_TAG,

        /// <summary>
        /// 查询列
        /// </summary>
        TAOS_FIELD_QUERY,

        /// <summary>
        /// 表名列
        /// </summary>
        TAOS_FIELD_TBNAME,
    }

    /// <summary>
    /// Taos完整字段结构
    /// </summary>
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Ansi)]
    public struct TaosFieldAll
    {
        /// <summary>
        /// 字段名称
        /// </summary>
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 65)]
        public string name;

        /// <summary>
        /// 字段类型
        /// </summary>
        public sbyte type;

        /// <summary>
        /// 精度
        /// </summary>
        public byte precision;

        /// <summary>
        /// 小数位数
        /// </summary>
        public byte scale;

        /// <summary>
        /// 字节数
        /// </summary>
        public int bytes;

        /// <summary>
        /// 字段类型
        /// </summary>
        public byte field_type;
    }

    /// <summary>
    /// TDengine时间精度枚举
    /// </summary>
    public enum TDenginePrecision : int
    {
        /// <summary>
        /// 毫秒精度
        /// </summary>
        TSDB_TIME_PRECISION_MILLI = 0,

        /// <summary>
        /// 微秒精度
        /// </summary>
        TSDB_TIME_PRECISION_MICRO = 1,

        /// <summary>
        /// 纳秒精度
        /// </summary>
        TSDB_TIME_PRECISION_NANO = 2
    }

    /// <summary>
    /// TDengine常量类
    /// </summary>
    public static class TDengineConstant
    {
        /// <summary>
        /// 当前进程名称
        /// </summary>
        public static readonly string ProcessName = new Lazy<string>(() =>
        {
            try
            {
                return Process.GetCurrentProcess().ProcessName;
            }
            catch
            {
                return "dotnet_unknown";
            }
        }).Value;

        private static readonly string BaseConnectorInfo =
            typeof(TDengineConstant)
                .Assembly
                .GetCustomAttribute<AssemblyInformationalVersionAttribute>()
                ?.InformationalVersion ?? "unknown";

        /// <summary>
        /// WebSocket连接器信息
        /// </summary>
        public static readonly string WsConnectorInfo = $"csharp-ws-{BaseConnectorInfo}";

        /// <summary>
        /// 原生连接器信息
        /// </summary>
        public static readonly string NativeConnectorInfo = $"csharp-native-{BaseConnectorInfo}";

        /// <summary>
        /// 时间零点（1970年1月1日）
        /// </summary>
        public static readonly DateTime TimeZero = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        /// <summary>
        /// 8位有符号整数大小
        /// </summary>
        public static readonly int Int8Size = sizeof(sbyte);

        /// <summary>
        /// 16位有符号整数大小
        /// </summary>
        public static readonly int Int16Size = sizeof(short);

        /// <summary>
        /// 32位有符号整数大小
        /// </summary>
        public static readonly int Int32Size = sizeof(int);

        /// <summary>
        /// 64位有符号整数大小
        /// </summary>
        public static readonly int Int64Size = sizeof(long);

        /// <summary>
        /// 8位无符号整数大小
        /// </summary>
        public static readonly int UInt8Size = sizeof(byte);

        /// <summary>
        /// 16位无符号整数大小
        /// </summary>
        public static readonly int UInt16Size = sizeof(ushort);

        /// <summary>
        /// 32位无符号整数大小
        /// </summary>
        public static readonly int UInt32Size = sizeof(uint);

        /// <summary>
        /// 64位无符号整数大小
        /// </summary>
        public static readonly int UInt64Size = sizeof(ulong);

        /// <summary>
        /// 32位浮点数大小
        /// </summary>
        public static readonly int Float32Size = sizeof(float);

        /// <summary>
        /// 64位浮点数大小
        /// </summary>
        public static readonly int Float64Size = sizeof(double);

        /// <summary>
        /// 字节大小
        /// </summary>
        public static readonly int ByteSize = sizeof(byte);

        /// <summary>
        /// 布尔值大小
        /// </summary>
        public static readonly int BoolSize = sizeof(bool);

        /// <summary>
        /// TAOS_STMT2_BIND结构大小
        /// </summary>
        public static readonly int TaosStmt2BindSize = Marshal.SizeOf<TAOS_STMT2_BIND>();

        /// <summary>
        /// 将DateTime转换为时间戳（已弃用，请使用ConvertDateTimeToTimestamp）
        /// </summary>
        /// <param name="value">日期时间值</param>
        /// <param name="precision">时间精度</param>
        /// <returns>时间戳</returns>
        // Deprecated: Wrong function name, use ConvertDateTimeToTimestamp instead.
        [Obsolete("Wrong function name, Use ConvertDateTimeToTimestamp instead.")]
        public static long ConvertDatetimeToTick(DateTime value, TDenginePrecision precision)
        {
            return ConvertDateTimeToTimestamp(value, precision);
        }

        /// <summary>
        /// 将DateTime转换为时间戳
        /// </summary>
        /// <param name="value">日期时间值</param>
        /// <param name="precision">时间精度</param>
        /// <returns>时间戳</returns>
        public static long ConvertDateTimeToTimestamp(DateTime value, TDenginePrecision precision)
        {
            // if kind is unspecified, the `ToUniversalTime` is assumed to be in local time, which may convert to an incorrect UTC time.
            if (value.Kind == DateTimeKind.Unspecified)
            {
                throw new ArgumentException("Datetime Kind must be specified as UTC or Local.");
            }

            switch (precision)
            {
                case TDenginePrecision.TSDB_TIME_PRECISION_MILLI:
                    return (value.ToUniversalTime().Ticks - TimeZero.Ticks) / 10000;
                case TDenginePrecision.TSDB_TIME_PRECISION_MICRO:
                    return (value.ToUniversalTime().Ticks - TimeZero.Ticks) / 10;
                case TDenginePrecision.TSDB_TIME_PRECISION_NANO:
                    return (value.ToUniversalTime().Ticks - TimeZero.Ticks) * 100;
                default:
                    throw new NotSupportedException($"unknown precision {precision}");
            }
        }

        /// <summary>
        /// 将DateTime转换为时间戳（带时区）
        /// </summary>
        /// <param name="value">日期时间值</param>
        /// <param name="precision">时间精度</param>
        /// <param name="timezone">时区信息</param>
        /// <returns>时间戳</returns>
        public static long ConvertDateTimeToTimestamp(DateTime value, TDenginePrecision precision,
            TimeZoneInfo timezone)
        {
            var utcTime = TimeZoneInfo.ConvertTimeToUtc(value, timezone);
            return ConvertDateTimeToTimestamp(utcTime, precision);
        }

        /// <summary>
        /// 将时间戳转换为DateTime（已弃用，请使用ConvertTimestampToDateTime）
        /// </summary>
        /// <param name="value">时间戳</param>
        /// <param name="precision">时间精度</param>
        /// <param name="tz">时区信息</param>
        /// <returns>日期时间</returns>
        // Deprecated: Wrong function name, use ConvertTimestampToDateTime instead.
        [Obsolete("Wrong function name, Use ConvertTimestampToDateTime instead.")]
        public static DateTime ConvertTimeToDatetime(long value, TDenginePrecision precision,
            TimeZoneInfo tz = null)
        {
            return ConvertTimestampToDateTime(value, precision, tz);
        }

        /// <summary>
        /// 将时间戳转换为DateTime
        /// </summary>
        /// <param name="value">时间戳</param>
        /// <param name="precision">时间精度</param>
        /// <param name="tz">时区信息</param>
        /// <returns>日期时间</returns>
        public static DateTime ConvertTimestampToDateTime(long value, TDenginePrecision precision,
            TimeZoneInfo tz = null)
        {
            if (tz == null)
            {
                tz = TimeZoneInfo.Local;
            }

            switch (precision)
            {
                case TDenginePrecision.TSDB_TIME_PRECISION_MILLI:
                    return TimeZoneInfo.ConvertTime(TimeZero.AddTicks(value * 10000), tz);
                case TDenginePrecision.TSDB_TIME_PRECISION_MICRO:
                    return TimeZoneInfo.ConvertTime(TimeZero.AddTicks(value * 10), tz);
                case TDenginePrecision.TSDB_TIME_PRECISION_NANO:
                    return TimeZoneInfo.ConvertTime(TimeZero.AddTicks(value / 100), tz);
                default:
                    throw new NotSupportedException($"unknown precision {precision}");
            }
        }

        /// <summary>
        /// 将时间戳转换为DateTimeOffset
        /// </summary>
        /// <param name="value">时间戳</param>
        /// <param name="precision">时间精度</param>
        /// <param name="tz">时区信息</param>
        /// <returns>日期时间偏移</returns>
        public static DateTimeOffset ConvertTimestampToDateTimeOffset(long value, TDenginePrecision precision,
            TimeZoneInfo tz)
        {
            if (tz == null)
            {
                throw new ArgumentNullException(nameof(tz), "TimeZoneInfo cannot be null.");
            }

            DateTimeOffset utcDateTimeOffset;
            switch (precision)
            {
                case TDenginePrecision.TSDB_TIME_PRECISION_MILLI:
                    utcDateTimeOffset = new DateTimeOffset(TimeZero.AddTicks(value * 10000));
                    break;
                case TDenginePrecision.TSDB_TIME_PRECISION_MICRO:
                    utcDateTimeOffset = new DateTimeOffset(TimeZero.AddTicks(value * 10));
                    break;
                case TDenginePrecision.TSDB_TIME_PRECISION_NANO:
                    utcDateTimeOffset = new DateTimeOffset(TimeZero.AddTicks(value / 100));
                    break;
                default:
                    throw new NotSupportedException($"unknown precision {precision}");
            }

            return TimeZoneInfo.ConvertTime(utcDateTimeOffset, tz);
        }

        /// <summary>
        /// 将DateTimeOffset转换为时间戳
        /// </summary>
        /// <param name="value">日期时间偏移</param>
        /// <param name="precision">时间精度</param>
        /// <returns>时间戳</returns>
        public static long ConvertDateTimeOffsetToTimestamp(DateTimeOffset value, TDenginePrecision precision)
        {
            switch (precision)
            {
                case TDenginePrecision.TSDB_TIME_PRECISION_MILLI:
                    return (value.UtcTicks - TimeZero.Ticks) / 10000;
                case TDenginePrecision.TSDB_TIME_PRECISION_MICRO:
                    return (value.UtcTicks - TimeZero.Ticks) / 10;
                case TDenginePrecision.TSDB_TIME_PRECISION_NANO:
                    return (value.UtcTicks - TimeZero.Ticks) * 100;
                default:
                    throw new NotSupportedException($"unknown precision {precision}");
            }
        }

        /// <summary>
        /// 计算位图长度
        /// </summary>
        /// <param name="n">元素数量</param>
        /// <returns>位图长度</returns>
        public static int BitmapLen(int n) => (n + ((1 << 3) - 1)) >> 3;

        /// <summary>
        /// 计算位位置
        /// </summary>
        /// <param name="n">元素索引</param>
        /// <returns>位位置</returns>
        public static int BitPos(int n) => n & ((1 << 3) - 1);

        /// <summary>
        /// 计算字符偏移
        /// </summary>
        /// <param name="n">元素索引</param>
        /// <returns>字符偏移</returns>
        public static int CharOffset(int n) => n >> 3;

        /// <summary>
        /// 检查位图中指定位置是否为空
        /// </summary>
        /// <param name="c">位图字符</param>
        /// <param name="n">元素索引</param>
        /// <returns>是否为空</returns>
        public static bool BitmapIsNull(byte c, int n) => (c & (1 << (7 - BitPos(n)))) == (1 << (7 - BitPos(n)));

        /// <summary>
        /// 数据类型长度映射表
        /// </summary>
        public static readonly Dictionary<TDengineDataType, int> TypeLengthMap = new Dictionary<TDengineDataType, int>
        {
            { TDengineDataType.TSDB_DATA_TYPE_NULL, 1 },
            { TDengineDataType.TSDB_DATA_TYPE_BOOL, 1 },
            { TDengineDataType.TSDB_DATA_TYPE_TINYINT, 1 },
            { TDengineDataType.TSDB_DATA_TYPE_SMALLINT, 2 },
            { TDengineDataType.TSDB_DATA_TYPE_INT, 4 },
            { TDengineDataType.TSDB_DATA_TYPE_BIGINT, 8 },
            { TDengineDataType.TSDB_DATA_TYPE_FLOAT, 4 },
            { TDengineDataType.TSDB_DATA_TYPE_DOUBLE, 8 },
            { TDengineDataType.TSDB_DATA_TYPE_TIMESTAMP, 8 },
            { TDengineDataType.TSDB_DATA_TYPE_UTINYINT, 1 },
            { TDengineDataType.TSDB_DATA_TYPE_USMALLINT, 2 },
            { TDengineDataType.TSDB_DATA_TYPE_UINT, 4 },
            { TDengineDataType.TSDB_DATA_TYPE_UBIGINT, 8 }
        };

        /// <summary>
        /// 获取无模式精度的字符串表示
        /// </summary>
        /// <param name="precision">无模式精度</param>
        /// <returns>精度字符串</returns>
        public static string SchemalessPrecisionString(TDengineSchemalessPrecision precision)
        {
            switch (precision)
            {
                case TDengineSchemalessPrecision.TSDB_SML_TIMESTAMP_NOT_CONFIGURED:
                    return "";

                case TDengineSchemalessPrecision.TSDB_SML_TIMESTAMP_HOURS:
                    return "h";
                case TDengineSchemalessPrecision.TSDB_SML_TIMESTAMP_MINUTES:
                    return "m";
                case TDengineSchemalessPrecision.TSDB_SML_TIMESTAMP_SECONDS:
                    return "s";
                case TDengineSchemalessPrecision.TSDB_SML_TIMESTAMP_MILLI_SECONDS:
                    return "ms";
                case TDengineSchemalessPrecision.TSDB_SML_TIMESTAMP_MICRO_SECONDS:
                    return "u";
                case TDengineSchemalessPrecision.TSDB_SML_TIMESTAMP_NANO_SECONDS:
                    return "ns";
                default:
                    return "";
            }
        }

        /// <summary>
        /// 原生协议名称
        /// </summary>
        public const string ProtocolNative = "Native";

        /// <summary>
        /// WebSocket协议名称
        /// </summary>
        public const string ProtocolWebSocket = "WebSocket";

        /// <summary>
        /// 获取数据类型对应的扫描类型
        /// </summary>
        /// <param name="type">数据类型</param>
        /// <returns>扫描类型</returns>
        [return: DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)]
        public static Type ScanType(sbyte type)
        {
            switch ((TDengineDataType)type)
            {
                case TDengineDataType.TSDB_DATA_TYPE_BOOL:
                    return typeof(bool);
                case TDengineDataType.TSDB_DATA_TYPE_TINYINT:
                    return typeof(sbyte);
                case TDengineDataType.TSDB_DATA_TYPE_SMALLINT:
                    return typeof(short);
                case TDengineDataType.TSDB_DATA_TYPE_INT:
                    return typeof(int);
                case TDengineDataType.TSDB_DATA_TYPE_BIGINT:
                    return typeof(long);
                case TDengineDataType.TSDB_DATA_TYPE_UTINYINT:
                    return typeof(byte);
                case TDengineDataType.TSDB_DATA_TYPE_USMALLINT:
                    return typeof(ushort);
                case TDengineDataType.TSDB_DATA_TYPE_UINT:
                    return typeof(uint);
                case TDengineDataType.TSDB_DATA_TYPE_UBIGINT:
                    return typeof(ulong);
                case TDengineDataType.TSDB_DATA_TYPE_FLOAT:
                    return typeof(float);
                case TDengineDataType.TSDB_DATA_TYPE_DOUBLE:
                    return typeof(double);
                case TDengineDataType.TSDB_DATA_TYPE_BINARY:
                    return typeof(byte[]);
                case TDengineDataType.TSDB_DATA_TYPE_TIMESTAMP:
                    return typeof(DateTime);
                case TDengineDataType.TSDB_DATA_TYPE_NCHAR:
                    return typeof(string);
                case TDengineDataType.TSDB_DATA_TYPE_JSONTAG:
                    return typeof(byte[]);
                case TDengineDataType.TSDB_DATA_TYPE_VARBINARY:
                    return typeof(byte[]);
                case TDengineDataType.TSDB_DATA_TYPE_GEOMETRY:
                    return typeof(byte[]);
                case TDengineDataType.TSDB_DATA_TYPE_BLOB:
                    return typeof(byte[]);
                case TDengineDataType.TSDB_DATA_TYPE_DECIMAL64:
                    return typeof(decimal);
                case TDengineDataType.TSDB_DATA_TYPE_DECIMAL:
                    return typeof(decimal);
                default:
                    return typeof(DBNull);
            }
        }

        /// <summary>
        /// 获取数据类型对应的可空扫描类型
        /// </summary>
        /// <param name="type">数据类型</param>
        /// <returns>可空扫描类型</returns>
        public static Type ScanNullableType(sbyte type)
        {
            switch ((TDengineDataType)type)
            {
                case TDengineDataType.TSDB_DATA_TYPE_BOOL:
                    return typeof(bool?);
                case TDengineDataType.TSDB_DATA_TYPE_TINYINT:
                    return typeof(sbyte?);
                case TDengineDataType.TSDB_DATA_TYPE_SMALLINT:
                    return typeof(short?);
                case TDengineDataType.TSDB_DATA_TYPE_INT:
                    return typeof(int?);
                case TDengineDataType.TSDB_DATA_TYPE_BIGINT:
                    return typeof(long?);
                case TDengineDataType.TSDB_DATA_TYPE_UTINYINT:
                    return typeof(byte?);
                case TDengineDataType.TSDB_DATA_TYPE_USMALLINT:
                    return typeof(ushort?);
                case TDengineDataType.TSDB_DATA_TYPE_UINT:
                    return typeof(uint?);
                case TDengineDataType.TSDB_DATA_TYPE_UBIGINT:
                    return typeof(ulong?);
                case TDengineDataType.TSDB_DATA_TYPE_FLOAT:
                    return typeof(float?);
                case TDengineDataType.TSDB_DATA_TYPE_DOUBLE:
                    return typeof(double?);
                case TDengineDataType.TSDB_DATA_TYPE_BINARY:
                    return typeof(byte[]);
                case TDengineDataType.TSDB_DATA_TYPE_TIMESTAMP:
                    return typeof(DateTime?);
                case TDengineDataType.TSDB_DATA_TYPE_NCHAR:
                    return typeof(string);
                case TDengineDataType.TSDB_DATA_TYPE_JSONTAG:
                case TDengineDataType.TSDB_DATA_TYPE_VARBINARY:
                case TDengineDataType.TSDB_DATA_TYPE_GEOMETRY:
                case TDengineDataType.TSDB_DATA_TYPE_BLOB:
                    return typeof(byte[]);
                case TDengineDataType.TSDB_DATA_TYPE_DECIMAL64:
                case TDengineDataType.TSDB_DATA_TYPE_DECIMAL:
                    return typeof(string);
                default:
                    return typeof(DBNull);
            }
        }

        /// <summary>
        /// 获取字段类型名称
        /// </summary>
        /// <param name="type">数据类型</param>
        /// <returns>类型名称</returns>
        public static string GetFieldTypeName(sbyte type)
        {
            switch ((TDengineDataType)type)
            {
                case TDengineDataType.TSDB_DATA_TYPE_BOOL:
                    return "BOOL";
                case TDengineDataType.TSDB_DATA_TYPE_TINYINT:
                    return "TINYINT";
                case TDengineDataType.TSDB_DATA_TYPE_SMALLINT:
                    return "SMALLINT";
                case TDengineDataType.TSDB_DATA_TYPE_INT:
                    return "INT";
                case TDengineDataType.TSDB_DATA_TYPE_BIGINT:
                    return "BIGINT";
                case TDengineDataType.TSDB_DATA_TYPE_UTINYINT:
                    return "TINYINT UNSIGNED";
                case TDengineDataType.TSDB_DATA_TYPE_USMALLINT:
                    return "SMALLINT UNSIGNED";
                case TDengineDataType.TSDB_DATA_TYPE_UINT:
                    return "INT UNSIGNED";
                case TDengineDataType.TSDB_DATA_TYPE_UBIGINT:
                    return "BIGINT UNSIGNED";
                case TDengineDataType.TSDB_DATA_TYPE_FLOAT:
                    return "FLOAT";
                case TDengineDataType.TSDB_DATA_TYPE_DOUBLE:
                    return "DOUBLE";
                case TDengineDataType.TSDB_DATA_TYPE_BINARY:
                    return "BINARY";
                case TDengineDataType.TSDB_DATA_TYPE_TIMESTAMP:
                    return "TIMESTAMP";
                case TDengineDataType.TSDB_DATA_TYPE_NCHAR:
                    return "NCHAR";
                case TDengineDataType.TSDB_DATA_TYPE_JSONTAG:
                    return "JSON";
                case TDengineDataType.TSDB_DATA_TYPE_VARBINARY:
                    return "VARBINARY";
                case TDengineDataType.TSDB_DATA_TYPE_GEOMETRY:
                    return "GEOMETRY";
                case TDengineDataType.TSDB_DATA_TYPE_BLOB:
                    return "BLOB";
                case TDengineDataType.TSDB_DATA_TYPE_DECIMAL64:
                    return "DECIMAL";
                case TDengineDataType.TSDB_DATA_TYPE_DECIMAL:
                    return "DECIMAL";
                default:
                    return "undefine";
            }
        }

        /// <summary>
        /// 将TaosFieldAll转换为TaosFieldE
        /// </summary>
        /// <param name="source">源字段结构</param>
        /// <returns>目标字段结构</returns>
        public static TaosFieldE ConvertToTaosFieldE(TaosFieldAll source)
        {
            return new TaosFieldE
            {
                name = source.name,
                type = source.type,
                precision = source.precision,
                scale = source.scale,
                bytes = source.bytes
            };
        }

        /// <summary>
        /// 检查是否为变长数据类型
        /// </summary>
        /// <param name="colType">列类型</param>
        /// <returns>是否为变长数据类型</returns>
        public static bool IsVarDataType(byte colType)
        {
            switch ((TDengineDataType)colType)
            {
                case TDengineDataType.TSDB_DATA_TYPE_BINARY:
                case TDengineDataType.TSDB_DATA_TYPE_NCHAR:
                case TDengineDataType.TSDB_DATA_TYPE_JSONTAG:
                case TDengineDataType.TSDB_DATA_TYPE_VARBINARY:
                case TDengineDataType.TSDB_DATA_TYPE_GEOMETRY:
                case TDengineDataType.TSDB_DATA_TYPE_BLOB:
                    return true;
                default:
                    return false;
            }
        }

    }

    /// <summary>
    /// TDengine配置结果枚举
    /// </summary>
    public enum TMQ_CONF_RES
    {
        /// <summary>
        /// 未知配置
        /// </summary>
        TMQ_CONF_UNKNOWN = -2,

        /// <summary>
        /// 无效配置
        /// </summary>
        TMQ_CONF_INVALID = -1,

        /// <summary>
        /// 配置成功
        /// </summary>
        TMQ_CONF_OK = 0,
    }

    /// <summary>
    /// TDengine消息结果枚举
    /// </summary>
    public enum TMQ_RES
    {
        /// <summary>
        /// 无效结果
        /// </summary>
        TMQ_RES_INVALID = -1,

        /// <summary>
        /// 数据结果
        /// </summary>
        TMQ_RES_DATA = 1,

        /// <summary>
        /// 表元数据结果
        /// </summary>
        TMQ_RES_TABLE_META = 2,

        /// <summary>
        /// 元数据结果
        /// </summary>
        TMQ_RES_METADATA = 3,
    }

    /// <summary>
    /// TMQ主题分配结构
    /// </summary>
    public struct TMQTopicAssignment
    {
        /// <summary>
        /// VGroup ID
        /// </summary>
        public int vgId;

        /// <summary>
        /// 当前偏移量
        /// </summary>
        public long currentOffset;

        /// <summary>
        /// 起始位置
        /// </summary>
        public long begin;

        /// <summary>
        /// 结束位置
        /// </summary>
        public long end;
    }

    /// <summary>
    /// TMQ原始数据结构
    /// </summary>
    public struct TMQRawData
    {
        /// <summary>
        /// 原始数据指针
        /// </summary>
        public IntPtr raw;

        /// <summary>
        /// 原始数据长度
        /// </summary>
        public uint rawLen;

        /// <summary>
        /// 原始数据类型
        /// </summary>
        public ushort rawType;
    }

    /// <summary>
    /// TDengine连接选项枚举
    /// </summary>
    public enum TSDB_OPTION_CONNECTION
    {
        /// <summary>
        /// 清除所有选项
        /// </summary>
        TSDB_OPTION_CONNECTION_CLEAR = -1, // means clear all option in this connection

        /// <summary>
        /// 字符集选项
        /// </summary>
        TSDB_OPTION_CONNECTION_CHARSET, // charset, Same as the scope supported by the system

        /// <summary>
        /// 时区选项
        /// </summary>
        TSDB_OPTION_CONNECTION_TIMEZONE, // timezone, Same as the scope supported by the system

        /// <summary>
        /// 用户IP选项
        /// </summary>
        TSDB_OPTION_CONNECTION_USER_IP, // user ip

        /// <summary>
        /// 用户应用选项
        /// </summary>
        TSDB_OPTION_CONNECTION_USER_APP, // user app, max lengthe is 23, truncated if longer than 23

        /// <summary>
        /// 连接器信息选项
        /// </summary>
        TSDB_OPTION_CONNECTION_CONNECTOR_INFO, // connector info, max lengthe is 255, truncated if longer than 255

        /// <summary>
        /// 最大选项数
        /// </summary>
        TSDB_MAX_OPTIONS_CONNECTION
    }

}