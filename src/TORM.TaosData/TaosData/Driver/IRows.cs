namespace TDengine.Driver
{
    /// <summary>
    /// TDengine数据行接口
    /// </summary>
    public interface IRows : IDisposable
    {
        /// <summary>
        /// 是否有数据行
        /// </summary>
        bool HasRows { get; }
        /// <summary>
        /// 影响行数
        /// </summary>
        int AffectRows { get; }
        /// <summary>
        /// 字段数量
        /// </summary>
        int FieldCount { get; }
        /// <summary>
        /// 获取字节数据
        /// </summary>
        /// <param name="ordinal">列序号</param>
        /// <param name="dataOffset">数据偏移量</param>
        /// <param name="buffer">缓冲区</param>
        /// <param name="bufferOffset">缓冲区偏移量</param>
        /// <param name="length">长度</param>
        /// <returns>读取的字节数</returns>
        long GetBytes(int ordinal, long dataOffset, byte[] buffer, int bufferOffset, int length);
        /// <summary>
        /// 获取字符
        /// </summary>
        /// <param name="ordinal">列序号</param>
        /// <returns>字符值</returns>
        char GetChar(int ordinal);
        /// <summary>
        /// 获取字符数据
        /// </summary>
        /// <param name="ordinal">列序号</param>
        /// <param name="dataOffset">数据偏移量</param>
        /// <param name="buffer">缓冲区</param>
        /// <param name="bufferOffset">缓冲区偏移量</param>
        /// <param name="length">长度</param>
        /// <returns>读取的字符数</returns>
        long GetChars(int ordinal, long dataOffset, char[] buffer, int bufferOffset, int length);
        /// <summary>
        /// 获取数据类型名称
        /// </summary>
        /// <param name="ordinal">列序号</param>
        /// <returns>数据类型名称</returns>
        string GetDataTypeName(int ordinal);
        /// <summary>
        /// 获取值
        /// </summary>
        /// <param name="ordinal">列序号</param>
        /// <returns>值对象</returns>
        object? GetValue(int ordinal);
        /// <summary>
        /// 获取字段类型
        /// </summary>
        /// <param name="ordinal">列序号</param>
        /// <returns>字段类型</returns>
        [return: DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)]
        Type GetFieldType(int ordinal);
        /// <summary>
        /// 获取字段大小
        /// </summary>
        /// <param name="ordinal">列序号</param>
        /// <returns>字段大小</returns>
        int GetFieldSize(int ordinal);
        /// <summary>
        /// 获取字段名称
        /// </summary>
        /// <param name="ordinal">列序号</param>
        /// <returns>字段名称</returns>
        string GetName(int ordinal);

        /// <summary>
        /// 获取字段精度
        /// </summary>
        /// <param name="ordinal">列序号</param>
        /// <returns>精度</returns>
        int GetFieldPrecision(int ordinal);

        /// <summary>
        /// 获取字段小数位数
        /// </summary>
        /// <param name="ordinal">列序号</param>
        /// <returns>小数位数</returns>
        int GetFieldScale(int ordinal);

        /// <summary>
        /// 根据名称获取列序号
        /// </summary>
        /// <param name="name">列名称</param>
        /// <returns>列序号</returns>
        int GetOrdinal(string name);
        /// <summary>
        /// 读取下一行
        /// </summary>
        /// <returns>是否还有数据</returns>
        bool Read();

        /// <summary>
        /// 判断是否为DBNull
        /// </summary>
        /// <param name="ordinal">列序号</param>
        /// <returns>是否为DBNull</returns>
        bool IsDBNull(int ordinal);

        /// <summary>
        /// 获取字节值
        /// </summary>
        /// <param name="ordinal">列序号</param>
        /// <returns>字节值</returns>
        byte GetByte(int ordinal);
        /// <summary>
        /// 获取16位整数
        /// </summary>
        /// <param name="ordinal">列序号</param>
        /// <returns>16位整数值</returns>
        short GetInt16(int ordinal);
        /// <summary>
        /// 获取32位整数
        /// </summary>
        /// <param name="ordinal">列序号</param>
        /// <returns>32位整数值</returns>
        int GetInt32(int ordinal);
        /// <summary>
        /// 获取64位整数
        /// </summary>
        /// <param name="ordinal">列序号</param>
        /// <returns>64位整数值</returns>
        long GetInt64(int ordinal);
        /// <summary>
        /// 获取布尔值
        /// </summary>
        /// <param name="ordinal">列序号</param>
        /// <returns>布尔值</returns>
        bool GetBoolean(int ordinal);

        /// <summary>
        /// 获取日期时间
        /// </summary>
        /// <param name="ordinal">列序号</param>
        /// <returns>日期时间值</returns>
        DateTime GetDateTime(int ordinal);

        /// <summary>
        /// 获取十进制数
        /// </summary>
        /// <param name="ordinal">列序号</param>
        /// <returns>十进制数值</returns>
        decimal GetDecimal(int ordinal);

        /// <summary>
        /// 获取双精度浮点数
        /// </summary>
        /// <param name="ordinal">列序号</param>
        /// <returns>双精度浮点数值</returns>
        double GetDouble(int ordinal);

        /// <summary>
        /// 获取单精度浮点数
        /// </summary>
        /// <param name="ordinal">列序号</param>
        /// <returns>单精度浮点数值</returns>
        float GetFloat(int ordinal);

        /// <summary>
        /// 获取字符串
        /// </summary>
        /// <param name="ordinal">列序号</param>
        /// <returns>字符串值</returns>
        string GetString(int ordinal);

        /// <summary>
        /// 获取所有值
        /// </summary>
        /// <param name="values">值数组</param>
        /// <returns>获取的值数量</returns>
        int GetValues(object[] values);

        /// <summary>
        /// 获取日期时间偏移量
        /// </summary>
        /// <param name="ordinal">列序号</param>
        /// <returns>日期时间偏移量值</returns>
        DateTimeOffset GetDateTimeOffset(int ordinal);
    }
}