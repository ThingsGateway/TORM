namespace TDengine.TMQ
{
    /// <summary>
    /// 主题分区类
    /// </summary>
    public class TopicPartition : IEquatable<TopicPartition>
    {
        /// <summary>
        /// 初始化TopicPartition类的新实例
        /// </summary>
        /// <param name="topic">主题</param>
        /// <param name="partition">分区</param>
        public TopicPartition(string topic, Partition partition)
        {
            Topic = topic;
            Partition = partition;
        }

        /// <summary>
        /// 获取主题
        /// </summary>
        public string Topic { get; }

        /// <summary>
        /// 获取分区
        /// </summary>
        public Partition Partition { get; }

        /// <summary>
        /// 测试此TopicPartition是否等于指定对象
        /// </summary>
        /// <param name="obj">要测试的对象</param>
        /// <returns>如果obj是TopicPartition且具有相同的值则返回true，否则返回false</returns>
        public override bool Equals(object obj)
        {
            if (obj is TopicPartition other)
            {
                return Equals(other);
            }

            return false;
        }

        /// <summary>
        /// 测试此TopicPartition是否等于指定的TopicPartition
        /// </summary>
        /// <param name="other">要测试的TopicPartition</param>
        /// <returns>如果other具有相同的值则返回true，否则返回false</returns>
        public bool Equals(TopicPartition? other)
            => other is not null && Partition == other.Partition && Topic == other.Topic;

        /// <summary>
        /// 测试TopicPartition值a是否等于TopicPartition值b
        /// </summary>
        /// <param name="a">要比较的第一个TopicPartition值</param>
        /// <param name="b">要比较的第二个TopicPartition值</param>
        /// <returns>如果TopicPartition值a和b相等则返回true，否则返回false</returns>
        public static bool operator ==(TopicPartition a, TopicPartition b)
            => a.Equals(b);

        /// <summary>
        /// 测试TopicPartition值a是否不等于TopicPartition值b
        /// </summary>
        /// <param name="a">要比较的第一个TopicPartition值</param>
        /// <param name="b">要比较的第二个TopicPartition值</param>
        /// <returns>如果TopicPartition值a和b不相等则返回true，否则返回false</returns>
        public static bool operator !=(TopicPartition a, TopicPartition b)
            => !(a == b);

        /// <summary>
        /// 返回此TopicPartition的哈希代码
        /// </summary>
        /// <returns>指定此TopicPartition哈希值的整数</returns>
        public override int GetHashCode()
            => Topic.GetHashCode() * 17 + Partition.GetHashCode();

        /// <summary>
        /// 返回TopicPartition对象的字符串表示形式
        /// </summary>
        /// <returns>表示TopicPartition对象的字符串</returns>
        public override string ToString()
            => $"{Topic} [{Partition}]";
    }
}
