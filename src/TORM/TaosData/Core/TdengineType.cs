//------------------------------------------------------------------------------
//  此代码版权声明为全文件覆盖，如有原作者特别声明，会在下方手动补充
//  此代码版权（除特别声明外的代码）归作者本人Diego所有
//  源代码使用协议遵循本仓库的开源协议及附加协议
//  Gitee源代码仓库：https://gitee.com/diego2098/ThingsGateway
//  Github源代码仓库：https://github.com/kimdiego2098/ThingsGateway
//  使用文档：https://thingsgateway.cn/
//  QQ群：605534569
//------------------------------------------------------------------------------

namespace TDengineAdo
{
    /// <summary>
    /// TDengine类型转换工具类
    /// </summary>
    internal static class TDengineType
    {
        /// <summary>
        /// 根据类型值获取对象
        /// </summary>
        /// <param name="dataValue">数据值</param>
        /// <param name="typeValue">类型值</param>
        /// <returns>转换后的对象</returns>
        public static object? GetObjectByType(object dataValue, byte typeValue)
        {
            if (dataValue is string && dataValue?.ToString().ToUpper() == "NULL")
            {
                return null;
            }
            switch (typeValue)
            {
                case 1: // BOOL
                    return Convert.ToBoolean(dataValue);
                case 2: // TINYINT
                    return Convert.ToSByte(dataValue);
                case 3: // SMALLINT
                    return Convert.ToInt16(dataValue);
                case 4: // INT
                    return Convert.ToInt32(dataValue);
                case 5: // BIGINT
                    return Convert.ToInt64(dataValue);
                case 11: // TINYINT UNSIGNED
                    return Convert.ToByte(dataValue);
                case 12: // SMALLINT UNSIGNED
                    return Convert.ToUInt16(dataValue);
                case 13: // INT UNSIGNED
                    return Convert.ToUInt32(dataValue);
                case 14: // BIGINT UNSIGNED
                    return Convert.ToUInt64(dataValue);
                case 6: // FLOAT
                    return Convert.ToSingle(dataValue);
                case 7: // DOUBLE
                    return Convert.ToDouble(dataValue);
                case 8: // BINARY
                    return dataValue?.ToString();
                case 9: // TIMESTAMP 
                    if (dataValue?.ToString()?.Length == 16)
                    {
                        var dt = Helper.Long16ToDateTime(Convert.ToInt64(dataValue));
                        return dt;
                    }
                    else if (dataValue?.ToString()?.Length == 19)
                    {
                        var dt = Helper.Long19ToDateTime(Convert.ToInt64(dataValue));
                        return dt;
                    }
                    else
                    {
                        var dt = DateTimeOffset.FromUnixTimeMilliseconds(Convert.ToInt64(dataValue)).DateTime.ToLocalTime();
                        return dt;
                    }
                case 10: // NCHAR
                case 15: // JSON
                    return dataValue?.ToString();
                default:
                    return dataValue;
            }
        }

        /// <summary>
        /// 获取数据类型名称
        /// </summary>
        /// <param name="typeValue">类型值</param>
        /// <returns>类型名称</returns>
        public static string GetDataTypeName(byte typeValue)
        {
            return typeValue switch
            {
                1 => typeof(bool).Name,
                2 => typeof(sbyte).Name,
                3 => typeof(short).Name,
                4 => typeof(int).Name,
                5 => typeof(long).Name,
                11 => typeof(byte).Name,
                12 => typeof(ushort).Name,
                13 => typeof(uint).Name,
                14 => typeof(ulong).Name,
                6 => typeof(float).Name,
                7 => typeof(double).Name,
                8 => typeof(string).Name,
                9 => typeof(DateTime).Name,
                10 => typeof(string).Name,
                15 => typeof(string).Name,
                _ => typeof(string).Name,
            };
        }

        /// <summary>
        /// 获取数据类型
        /// </summary>
        /// <param name="typeValue">类型值</param>
        /// <returns>数据类型</returns>
        public static Type GetDataType(int typeValue)
        {
            return typeValue switch
            {
                1 => typeof(bool),
                2 => typeof(sbyte),
                3 => typeof(short),
                4 => typeof(int),
                5 => typeof(long),
                11 => typeof(byte),
                12 => typeof(ushort),
                13 => typeof(uint),
                14 => typeof(ulong),
                6 => typeof(float),
                7 => typeof(double),
                8 => typeof(string),
                9 => typeof(DateTime),
                10 => typeof(string),
                15 => typeof(string),
                _ => typeof(string),
            };
        }
    }
}
