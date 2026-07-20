//------------------------------------------------------------------------------
//  此代码版权声明为全文件覆盖，如有原作者特别声明，会在下方手动补充
//  此代码版权（除特别声明外的代码）归作者本人Diego所有
//  源代码使用协议遵循本仓库的开源协议及附加协议
//  Gitee源代码仓库：https://gitee.com/diego2098/ThingsGateway
//  Github源代码仓库：https://github.com/kimdiego2098/ThingsGateway
//  使用文档：https://runtime.thingsgateway.cn/
//  QQ群：605534569
//------------------------------------------------------------------------------

using TDengine.Driver;

namespace TDengine.TMQ
{
    /// <summary>
    /// TMQ数据行抽象基类
    /// </summary>
    public abstract class AbstractRows : ITMQRows
    {
        /// <summary>
        /// 当前行索引
        /// </summary>
        protected int CurrentRow;

        /// <summary>
        /// 元数据列表
        /// </summary>
        protected List<TDengineMeta> Metas;

        /// <summary>
        /// 块行数
        /// </summary>
        protected int BlockRows;

        /// <summary>
        /// 数据块
        /// </summary>
        protected byte[] Block;

        /// <summary>
        /// 是否完成
        /// </summary>
        protected bool Completed;

        /// <summary>
        /// 块索引
        /// </summary>
        protected int BlockIndex;

        /// <summary>
        /// TMQ块信息
        /// </summary>
        protected TMQBlockReader.TMQBlockInfo[] BlockInfo;

        /// <summary>
        /// 块读取器
        /// </summary>
        protected readonly BlockReader BlockReader;

        /// <summary>
        /// TMQ块读取器
        /// </summary>
        protected readonly TMQBlockReader TmqBlockReader;

        /// <summary>
        /// 获取数据块（抽象方法）
        /// </summary>
        protected abstract void FetchBlock();

        /// <summary>
        /// 构造函数
        /// </summary>
        /// <param name="blockReaderOffset">块读取器偏移</param>
        /// <param name="tmqBlockReaderOffset">TMQ块读取器偏移</param>
        /// <param name="tz">时区信息</param>
        protected AbstractRows(int blockReaderOffset, int tmqBlockReaderOffset, TimeZoneInfo tz)
        {
            BlockReader = new BlockReader(blockReaderOffset, tz);
            TmqBlockReader = new TMQBlockReader(tmqBlockReaderOffset);
        }

        /// <summary>
        /// 获取指定列的值
        /// </summary>
        /// <param name="ordinal">列序号</param>
        /// <returns>列值</returns>
        public object GetValue(int ordinal)
        {
            return BlockReader.Read(CurrentRow, ordinal);
        }

        /// <summary>
        /// 读取下一行
        /// </summary>
        /// <returns>是否有下一行</returns>
        public bool Read()
        {
            if (Completed) return false;
            if (Block == null)
            {
                FetchBlock();
                return !Completed;
            }

            CurrentRow += 1;
            if (CurrentRow != BlockRows) return true;
            FetchBlock();
            return !Completed;
        }

        /// <summary>
        /// 字段数量
        /// </summary>
        public int FieldCount { get; protected set; }

        /// <summary>
        /// 表名
        /// </summary>
        public string TableName { get; protected set; }

        /// <summary>
        /// 获取列名
        /// </summary>
        /// <param name="ordinal">列序号</param>
        /// <returns>列名</returns>
        public string GetName(int ordinal) => Metas[ordinal].name;

        /// <summary>
        /// 获取字节值
        /// </summary>
        /// <param name="ordinal">列序号</param>
        /// <returns>字节值</returns>
        public byte GetByte(int ordinal)
        {
            return BlockReader.GetByte(CurrentRow, ordinal);
        }

        /// <summary>
        /// 获取16位整数值
        /// </summary>
        /// <param name="ordinal">列序号</param>
        /// <returns>16位整数值</returns>
        public short GetInt16(int ordinal)
        {
            return BlockReader.GetInt16(CurrentRow, ordinal);
        }

        /// <summary>
        /// 获取32位整数值
        /// </summary>
        /// <param name="ordinal">列序号</param>
        /// <returns>32位整数值</returns>
        public int GetInt32(int ordinal)
        {
            return BlockReader.GetInt32(CurrentRow, ordinal);
        }

        /// <summary>
        /// 获取64位整数值
        /// </summary>
        /// <param name="ordinal">列序号</param>
        /// <returns>64位整数值</returns>
        public long GetInt64(int ordinal)
        {
            return BlockReader.GetInt64(CurrentRow, ordinal);
        }

        /// <summary>
        /// 获取布尔值
        /// </summary>
        /// <param name="ordinal">列序号</param>
        /// <returns>布尔值</returns>
        public bool GetBoolean(int ordinal)
        {
            return BlockReader.GetBoolean(CurrentRow, ordinal);
        }

        /// <summary>
        /// 获取日期时间值
        /// </summary>
        /// <param name="ordinal">列序号</param>
        /// <returns>日期时间值</returns>
        public DateTime GetDateTime(int ordinal)
        {
            return BlockReader.GetDateTime(CurrentRow, ordinal);
        }

        /// <summary>
        /// 获取十进制值
        /// </summary>
        /// <param name="ordinal">列序号</param>
        /// <returns>十进制值</returns>
        public decimal GetDecimal(int ordinal)
        {
            return BlockReader.GetDecimal(CurrentRow, ordinal);
        }

        /// <summary>
        /// 获取双精度浮点值
        /// </summary>
        /// <param name="ordinal">列序号</param>
        /// <returns>双精度浮点值</returns>
        public double GetDouble(int ordinal)
        {
            return BlockReader.GetDouble(CurrentRow, ordinal);
        }

        /// <summary>
        /// 获取单精度浮点值
        /// </summary>
        /// <param name="ordinal">列序号</param>
        /// <returns>单精度浮点值</returns>
        public float GetFloat(int ordinal)
        {
            return BlockReader.GetFloat(CurrentRow, ordinal);
        }

        /// <summary>
        /// 获取字符串值
        /// </summary>
        /// <param name="ordinal">列序号</param>
        /// <returns>字符串值</returns>
        public string GetString(int ordinal)
        {
            return BlockReader.GetString(CurrentRow, ordinal);
        }

        /// <summary>
        /// 获取日期时间偏移值
        /// </summary>
        /// <param name="ordinal">列序号</param>
        /// <returns>日期时间偏移值</returns>
        public DateTimeOffset GetDateTimeOffset(int ordinal)
        {
            return BlockReader.GetDateTimeOffset(CurrentRow, ordinal);
        }

        /// <summary>
        /// 判断是否为DBNull
        /// </summary>
        /// <param name="ordinal">列序号</param>
        /// <returns>是否为DBNull</returns>
        public bool IsDBNull(int ordinal)
        {
            return BlockReader.IsDBNull(CurrentRow, ordinal);
        }

    }
}