namespace TDengine.TMQ
{
    /// <summary>
    /// 偏移量结构体
    /// </summary>
    public struct Offset : IEquatable<Offset>
    {
        private const long OffsetInvalid = -2147467247;

        /// <summary>
        /// 表示无效、未分配或默认分区偏移量的特殊值
        /// </summary>
        public static readonly Offset Unset = new Offset(OffsetInvalid);

        /// <summary>
        /// 初始化Offset结构的新实例
        /// </summary>
        /// <param name="offset">偏移量值</param>
        public Offset(long offset)
        {
            Value = offset;
        }

        /// <summary>
        /// 获取与此偏移量对应的长整型值
        /// </summary>
        public long Value { get; }

        /// <summary>
        /// 获取此偏移量值是否为特殊偏移量值
        /// </summary>
        public bool IsSpecial => Value == OffsetInvalid;

        /// <summary>
        /// 测试此Offset值是否等于指定对象
        /// </summary>
        /// <param name="obj">要测试的对象</param>
        /// <returns>如果obj是Offset且具有相同的值则返回true，否则返回false</returns>
        public override bool Equals(object obj)
        {
            if (obj is Offset o)
            {
                return Equals(o);
            }

            return false;
        }

        /// <summary>
        /// 测试此Offset值是否等于指定的Offset
        /// </summary>
        /// <param name="other">要测试的偏移量</param>
        /// <returns>如果other具有相同的值则返回true，否则返回false</returns>
        public bool Equals(Offset other)
            => other.Value == Value;

        /// <summary>
        /// 测试Offset值a是否等于Offset值b
        /// </summary>
        /// <param name="a">要比较的第一个Offset值</param>
        /// <param name="b">要比较的第二个Offset值</param>
        /// <returns>如果Offset值a和b相等则返回true，否则返回false</returns>
        public static bool operator ==(Offset a, Offset b)
            => a.Equals(b);

        /// <summary>
        /// 测试Offset值a是否不等于Offset值b
        /// </summary>
        /// <param name="a">要比较的第一个Offset值</param>
        /// <param name="b">要比较的第二个Offset值</param>
        /// <returns>如果Offset值a和b不相等则返回true，否则返回false</returns>
        public static bool operator !=(Offset a, Offset b)
            => !(a == b);

        /// <summary>
        /// 测试Offset值a是否大于Offset值b
        /// </summary>
        /// <param name="a">要比较的第一个Offset值</param>
        /// <param name="b">要比较的第二个Offset值</param>
        /// <returns>如果Offset值a大于Offset值b则返回true，否则返回false</returns>
        public static bool operator >(Offset a, Offset b)
            => a.Value > b.Value;

        /// <summary>
        /// 测试Offset值a是否小于Offset值b
        /// </summary>
        /// <param name="a">要比较的第一个Offset值</param>
        /// <param name="b">要比较的第二个Offset值</param>
        /// <returns>如果Offset值a小于Offset值b则返回true，否则返回false</returns>
        public static bool operator <(Offset a, Offset b)
            => a.Value < b.Value;

        /// <summary>
        /// 测试Offset值a是否大于或等于Offset值b
        /// </summary>
        /// <param name="a">要比较的第一个Offset值</param>
        /// <param name="b">要比较的第二个Offset值</param>
        /// <returns>如果Offset值a大于或等于Offset值b则返回true，否则返回false</returns>
        public static bool operator >=(Offset a, Offset b)
            => a.Value >= b.Value;

        /// <summary>
        /// 测试Offset值a是否小于或等于Offset值b
        /// </summary>
        /// <param name="a">要比较的第一个Offset值</param>
        /// <param name="b">要比较的第二个Offset值</param>
        /// <returns>如果Offset值a小于或等于Offset值b则返回true，否则返回false</returns>
        public static bool operator <=(Offset a, Offset b)
            => a.Value <= b.Value;

        /// <summary>
        /// 将整数值添加到Offset值
        /// </summary>
        /// <param name="a">要添加整数值的Offset值</param>
        /// <param name="b">要添加到Offset值的整数值</param>
        /// <returns>增加整数值b后的Offset值</returns>
        public static Offset operator +(Offset a, int b)
            => new Offset(a.Value + b);

        /// <summary>
        /// 将长整数值添加到Offset值
        /// </summary>
        /// <param name="a">要添加长整数值的Offset值</param>
        /// <param name="b">要添加到Offset值的长整数值</param>
        /// <returns>增加长整数值b后的Offset值</returns>
        public static Offset operator +(Offset a, long b)
            => new Offset(a.Value + b);

        /// <summary>
        /// 返回此Offset的哈希代码
        /// </summary>
        /// <returns>指定此Offset哈希值的整数</returns>
        public override int GetHashCode()
            => Value.GetHashCode();

        /// <summary>
        /// 将指定的长整型值转换为Offset值
        /// </summary>
        /// <param name="v">要转换的长整型值</param>
        public static implicit operator Offset(long v)
            => new Offset(v);

        /// <summary>
        /// 将指定的Offset值转换为长整型值
        /// </summary>
        /// <param name="o">要转换的Offset值</param>
        public static implicit operator long(Offset o)
            => o.Value;

        /// <summary>
        /// 返回Offset对象的字符串表示形式
        /// </summary>
        /// <returns>表示Offset对象的字符串</returns>
        public override string ToString()
        {
            switch (Value)
            {
                case OffsetInvalid:
                    return $"Unset [{OffsetInvalid}]";
                default:
                    return Value.ToString();
            }
        }
    }
}
