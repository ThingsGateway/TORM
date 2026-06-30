namespace TDengine.TMQ
{
    /// <summary>
    /// TMQ数据行接口
    /// </summary>
    public interface ITMQRows
    {
        /// <summary>
        /// 获取指定列的值
        /// </summary>
        /// <param name="ordinal">列序号</param>
        /// <returns>列值</returns>
        object GetValue(int ordinal);
        /// <summary>
        /// 读取下一行
        /// </summary>
        /// <returns>是否有数据</returns>
        bool Read();
        /// <summary>
        /// 判断指定列是否为DBNull
        /// </summary>
        /// <param name="ordinal">列序号</param>
        /// <returns>是否为DBNull</returns>
        bool IsDBNull(int ordinal);

        /// <summary>
        /// 字段数量
        /// </summary>
        int FieldCount { get; }
        /// <summary>
        /// 表名
        /// </summary>
        string TableName { get; }
        /// <summary>
        /// 获取指定列的名称
        /// </summary>
        /// <param name="ordinal">列序号</param>
        /// <returns>列名</returns>
        string GetName(int ordinal);

        /// <summary>
        /// 获取指定列的字节值
        /// </summary>
        /// <param name="ordinal">列序号</param>
        /// <returns>字节值</returns>
        byte GetByte(int ordinal);
        /// <summary>
        /// 获取指定列的16位整数值
        /// </summary>
        /// <param name="ordinal">列序号</param>
        /// <returns>16位整数</returns>
        short GetInt16(int ordinal);
        /// <summary>
        /// 获取指定列的32位整数值
        /// </summary>
        /// <param name="ordinal">列序号</param>
        /// <returns>32位整数</returns>
        int GetInt32(int ordinal);
        /// <summary>
        /// 获取指定列的64位整数值
        /// </summary>
        /// <param name="ordinal">列序号</param>
        /// <returns>64位整数</returns>
        long GetInt64(int ordinal);
        /// <summary>
        /// 获取指定列的布尔值
        /// </summary>
        /// <param name="ordinal">列序号</param>
        /// <returns>布尔值</returns>
        bool GetBoolean(int ordinal);

        /// <summary>
        /// 获取指定列的日期时间值
        /// </summary>
        /// <param name="ordinal">列序号</param>
        /// <returns>日期时间值</returns>
        DateTime GetDateTime(int ordinal);

        /// <summary>
        /// 获取指定列的十进制数值
        /// </summary>
        /// <param name="ordinal">列序号</param>
        /// <returns>十进制数值</returns>
        decimal GetDecimal(int ordinal);

        /// <summary>
        /// 获取指定列的双精度浮点数值
        /// </summary>
        /// <param name="ordinal">列序号</param>
        /// <returns>双精度浮点数值</returns>
        double GetDouble(int ordinal);

        /// <summary>
        /// 获取指定列的单精度浮点数值
        /// </summary>
        /// <param name="ordinal">列序号</param>
        /// <returns>单精度浮点数值</returns>
        float GetFloat(int ordinal);

        /// <summary>
        /// 获取指定列的字符串值
        /// </summary>
        /// <param name="ordinal">列序号</param>
        /// <returns>字符串值</returns>
        string GetString(int ordinal);

        /// <summary>
        /// 获取指定列的日期时间偏移值
        /// </summary>
        /// <param name="ordinal">列序号</param>
        /// <returns>日期时间偏移值</returns>
        DateTimeOffset GetDateTimeOffset(int ordinal);

    }
}
