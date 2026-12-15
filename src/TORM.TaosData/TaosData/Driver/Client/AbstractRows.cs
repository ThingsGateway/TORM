namespace TDengine.Driver.Client
{
    /// <summary>
    /// 抽象数据行类，提供数据行读取的基础实现
    /// </summary>
    public abstract class AbstractRows : IRows
    {
        private readonly bool _isUpdate;
        private readonly List<TDengineMeta> _metas;
        /// <summary>
        /// 当前行索引
        /// </summary>
        protected int CurrentRow;
        /// <summary>
        /// 数据块大小
        /// </summary>
        protected int BlockSize;
        /// <summary>
        /// 是否已完成
        /// </summary>
        protected bool Completed;
        /// <summary>
        /// 数据块读取器
        /// </summary>
        protected readonly BlockReader BlockReader;

        /// <summary>
        /// 构造函数（用于更新操作）
        /// </summary>
        /// <param name="affectedRows">影响行数</param>
        // update
        protected AbstractRows(int affectedRows)
        {
            _isUpdate = true;
            AffectRows = affectedRows;
        }

        /// <summary>
        /// 构造函数（用于WebSocket查询）
        /// </summary>
        /// <param name="blockOffset">数据块偏移量</param>
        /// <param name="fieldCount">字段数量</param>
        /// <param name="metas">元数据列表</param>
        /// <param name="types">类型数组</param>
        /// <param name="scales">精度数组</param>
        /// <param name="tz">时区信息</param>
        /// <param name="precision">精度</param>
        // ws query
        protected AbstractRows(int blockOffset, int fieldCount, List<TDengineMeta> metas, byte[] types, byte[] scales,
            TimeZoneInfo tz,
            int precision)
        {
            _isUpdate = false;
            AffectRows = -1;
            FieldCount = fieldCount;
            _metas = metas;
            BlockReader = new BlockReader(blockOffset, FieldCount, precision, types, scales, tz);
        }

        /// <summary>
        /// 构造函数（用于Native查询）
        /// </summary>
        /// <param name="fieldCount">字段数量</param>
        /// <param name="metas">元数据列表</param>
        /// <param name="tz">时区信息</param>
        /// <param name="precision">精度</param>
        // native query
        protected AbstractRows(int fieldCount, List<TDengineMeta> metas, TimeZoneInfo tz, int precision)
            : this(0, fieldCount, metas, ExtractTypes(metas), ExtractScales(metas), tz, precision)
        {
        }

        /// <summary>
        /// 从元数据中提取类型数组
        /// </summary>
        /// <param name="metas">元数据列表</param>
        /// <returns>类型数组</returns>
        private static byte[] ExtractTypes(List<TDengineMeta> metas)
        {
            var types = new byte[metas.Count];
            for (int i = 0; i < metas.Count; i++)
            {
                types[i] = metas[i].type;
            }

            return types;
        }

        /// <summary>
        /// 从元数据中提取精度数组
        /// </summary>
        /// <param name="metas">元数据列表</param>
        /// <returns>精度数组</returns>
        private static byte[] ExtractScales(List<TDengineMeta> metas)
        {
            var scales = new byte[metas.Count];
            for (int i = 0; i < metas.Count; i++)
            {
                scales[i] = metas[i].scale;
            }

            return scales;
        }

        /// <summary>
        /// 释放资源
        /// </summary>
        public abstract void Dispose();

        /// <summary>
        /// 是否有数据行
        /// </summary>
        public bool HasRows => _isUpdate == false;
        /// <summary>
        /// 影响行数
        /// </summary>
        public int AffectRows { get; }
        /// <summary>
        /// 字段数量
        /// </summary>
        public int FieldCount { get; }

        /// <summary>
        /// 获取字节数据
        /// </summary>
        public long GetBytes(int ordinal, long dataOffset, byte[] buffer, int bufferOffset, int length)
        {
            return BlockReader.GetBytes(CurrentRow, ordinal, dataOffset, buffer, bufferOffset, length);
        }

        /// <summary>
        /// 获取字符
        /// </summary>
        public char GetChar(int ordinal)
        {
            return BlockReader.GetChar(CurrentRow, ordinal);
        }

        /// <summary>
        /// 获取字符数据
        /// </summary>
        public long GetChars(int ordinal, long dataOffset, char[] buffer, int bufferOffset, int length)
        {
            return BlockReader.GetChars(CurrentRow, ordinal, dataOffset, buffer, bufferOffset, length);
        }

        /// <summary>
        /// 获取数据类型名称
        /// </summary>
        public string GetDataTypeName(int ordinal) => _metas[ordinal].TypeName();

        /// <summary>
        /// 获取值
        /// </summary>
        public object? GetValue(int ordinal)
        {
            return BlockReader.Read(CurrentRow, ordinal);
        }

        /// <summary>
        /// 获取字段类型
        /// </summary>
        [return: DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)]
        public Type GetFieldType(int ordinal) => _metas[ordinal].ScanType();

        /// <summary>
        /// 获取字段大小
        /// </summary>
        public int GetFieldSize(int ordinal) => _metas[ordinal].size;

        /// <summary>
        /// 获取字段名称
        /// </summary>
        public string GetName(int ordinal) => _metas[ordinal].name;

        /// <summary>
        /// 获取字段精度
        /// </summary>
        public int GetFieldPrecision(int ordinal)
        {
            return _metas[ordinal].precision;
        }

        /// <summary>
        /// 获取字段小数位数
        /// </summary>
        public int GetFieldScale(int ordinal)
        {
            return _metas[ordinal].scale;
        }

        /// <summary>
        /// 根据名称获取列序号
        /// </summary>
        public int GetOrdinal(string name) => _metas.FindIndex(m => m.name == name);

        /// <summary>
        /// 读取下一行
        /// </summary>
        public bool Read()
        {
            if (TryReadBuffered(out var hasRow))
                return hasRow;
            FetchBlock();
            return !Completed;
        }

        /// <summary>尝试前移到缓冲区的下一行，返回 <see langword="false"/> 时需要取得下一块。</summary>
        protected bool TryReadBuffered(out bool hasRow)
        {
            hasRow = false;
            if (Completed)
                return true;
            if (!HasBlockData())
                return false;
            CurrentRow++;
            hasRow = CurrentRow != BlockSize;
            return hasRow;
        }

        /// <summary>
        /// 判断是否为DBNull
        /// </summary>
        public bool IsDBNull(int ordinal)
        {
            return BlockReader.IsDBNull(CurrentRow, ordinal);
        }

        /// <summary>
        /// 获取字节值
        /// </summary>
        public byte GetByte(int ordinal)
        {
            return BlockReader.GetByte(CurrentRow, ordinal);
        }

        /// <summary>
        /// 获取16位整数
        /// </summary>
        public short GetInt16(int ordinal)
        {
            return BlockReader.GetInt16(CurrentRow, ordinal);
        }

        /// <summary>
        /// 获取32位整数
        /// </summary>
        public int GetInt32(int ordinal)
        {
            return BlockReader.GetInt32(CurrentRow, ordinal);
        }

        /// <summary>
        /// 获取64位整数
        /// </summary>
        public long GetInt64(int ordinal)
        {
            return BlockReader.GetInt64(CurrentRow, ordinal);
        }

        /// <summary>
        /// 获取布尔值
        /// </summary>
        public bool GetBoolean(int ordinal)
        {
            return BlockReader.GetBoolean(CurrentRow, ordinal);
        }

        /// <summary>
        /// 获取日期时间
        /// </summary>
        public DateTime GetDateTime(int ordinal)
        {
            return BlockReader.GetDateTime(CurrentRow, ordinal);
        }

        /// <summary>
        /// 获取十进制数
        /// </summary>
        public decimal GetDecimal(int ordinal)
        {
            return BlockReader.GetDecimal(CurrentRow, ordinal);
        }

        /// <summary>
        /// 获取双精度浮点数
        /// </summary>
        public double GetDouble(int ordinal)
        {
            return BlockReader.GetDouble(CurrentRow, ordinal);
        }

        /// <summary>
        /// 获取单精度浮点数
        /// </summary>
        public float GetFloat(int ordinal)
        {
            return BlockReader.GetFloat(CurrentRow, ordinal);
        }

        /// <summary>
        /// 获取字符串
        /// </summary>
        public string GetString(int ordinal)
        {
            return BlockReader.GetString(CurrentRow, ordinal);
        }

        /// <summary>
        /// 获取所有值
        /// </summary>
        public int GetValues(object[] values)
        {
            return BlockReader.GetValues(CurrentRow, values);
        }

        /// <summary>
        /// 获取日期时间偏移量
        /// </summary>
        public DateTimeOffset GetDateTimeOffset(int ordinal)
        {
            return BlockReader.GetDateTimeOffset(CurrentRow, ordinal);
        }

        /// <summary>
        /// 是否有数据块数据
        /// </summary>
        /// <returns>是否有数据</returns>
        protected abstract bool HasBlockData();
        /// <summary>
        /// 获取数据块
        /// </summary>
        protected abstract void FetchBlock();
    }
}
