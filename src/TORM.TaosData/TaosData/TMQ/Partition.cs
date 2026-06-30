namespace TDengine.TMQ
{
    /// <summary>
    /// 分区结构体
    /// </summary>
    public struct Partition : IEquatable<Partition>
    {
        private const int Unavailable = -1;

        /// <summary>
        /// 表示未指定/未知分区的特殊值
        /// </summary>
        public static readonly Partition Any = new Partition(Unavailable);

        /// <summary>
        /// 初始化Partition结构的新实例
        /// </summary>
        /// <param name="partition">分区值</param>
        public Partition(int partition)
        {
            Value = partition;
        }

        /// <summary>
        /// 获取与此分区对应的整型值
        /// </summary>
        public int Value { get; }

        /// <summary>
        /// 获取此分区值是否为特殊分区值
        /// </summary>
        public bool IsSpecial => Value == Unavailable;

        /// <summary>
        /// 测试此Partition值是否等于指定对象
        /// </summary>
        /// <param name="obj">要测试的对象</param>
        /// <returns>如果obj是Partition且具有相同的值则返回true，否则返回false</returns>
        public override bool Equals(object obj)
        {
            if (obj is Partition p)
            {
                return Equals(p);
            }

            return false;
        }

        /// <summary>
        /// 测试此Partition值是否等于指定的Partition
        /// </summary>
        /// <param name="other">要测试的分区</param>
        /// <returns>如果other具有相同的值则返回true，否则返回false</returns>
        public bool Equals(Partition other)
            => other.Value == Value;

        /// <summary>
        /// 测试Partition值a是否等于Partition值b
        /// </summary>
        /// <param name="a">要比较的第一个Partition值</param>
        /// <param name="b">要比较的第二个Partition值</param>
        /// <returns>如果Partition值a和b相等则返回true，否则返回false</returns>
        public static bool operator ==(Partition a, Partition b)
            => a.Equals(b);

        /// <summary>
        /// 测试Partition值a是否不等于Partition值b
        /// </summary>
        /// <param name="a">要比较的第一个Partition值</param>
        /// <param name="b">要比较的第二个Partition值</param>
        /// <returns>如果Partition值a和b不相等则返回true，否则返回false</returns>
        public static bool operator !=(Partition a, Partition b)
            => !(a == b);

        /// <summary>
        /// 返回此Partition的哈希代码
        /// </summary>
        /// <returns>指定此Partition哈希值的整数</returns>
        public override int GetHashCode()
            => Value.GetHashCode();

        /// <summary>
        /// 将指定的整型值转换为Partition值
        /// </summary>
        /// <param name="v">要转换的整型值</param>
        public static implicit operator Partition(int v)
            => new Partition(v);

        /// <summary>
        /// 将指定的Partition值转换为整型值
        /// </summary>
        /// <param name="p">要转换的Partition值</param>
        public static implicit operator int(Partition p)
            => p.Value;

        /// <summary>
        /// 返回Partition对象的字符串表示形式
        /// </summary>
        /// <returns>表示Partition对象的字符串</returns>
        public override string ToString()
        {
            switch (Value)
            {
                case Unavailable:
                    return $"Any [{Unavailable}]";
                default:
                    return Value.ToString();
            }
        }
    }
}
