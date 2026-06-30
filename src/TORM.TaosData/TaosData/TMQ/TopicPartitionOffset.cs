namespace TDengine.TMQ
{
    /// <summary>
    /// 主题分区偏移量类
    /// </summary>
    public class TopicPartitionOffset : IEquatable<TopicPartitionOffset>
    {
        /// <summary>
        /// 初始化TopicPartitionOffset类的新实例
        /// </summary>
        /// <param name="topic">主题</param>
        /// <param name="partition">分区</param>
        /// <param name="offset">偏移量</param>
        public TopicPartitionOffset(string topic, Partition partition, Offset offset)
        {
            Topic = topic;
            Partition = partition;
            Offset = offset;
        }

        /// <summary>
        /// 初始化TopicPartitionOffset类的新实例
        /// </summary>
        /// <param name="topicPartition">主题分区</param>
        /// <param name="offset">偏移量</param>
        public TopicPartitionOffset(TopicPartition topicPartition, Offset offset)
        {
            Topic = topicPartition.Topic;
            Partition = topicPartition.Partition;
            Offset = offset;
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
        /// 获取偏移量
        /// </summary>
        public Offset Offset { get; }

        /// <summary>
        /// 获取TopicPartition
        /// </summary>
        public TopicPartition TopicPartition
            => new TopicPartition(Topic, Partition);

        /// <summary>
        /// 测试此TopicPartitionOffset是否等于指定对象
        /// </summary>
        /// <param name="obj">要测试的对象</param>
        /// <returns>如果obj是TopicPartitionOffset且具有相同的值则返回true，否则返回false</returns>
        public override bool Equals(object obj)
        {
            if (obj is TopicPartitionOffset other)
            {
                return Equals(other);
            }

            return false;
        }

        /// <summary>
        /// 测试此TopicPartitionOffset是否等于指定的TopicPartitionOffset
        /// </summary>
        /// <param name="other">要测试的TopicPartitionOffset</param>
        /// <returns>如果other具有相同的值则返回true，否则返回false</returns>
        public bool Equals(TopicPartitionOffset? other)
            => other is not null && Partition == other.Partition && Offset == other.Offset && Topic == other.Topic;

        /// <summary>
        /// 测试TopicPartitionOffset值a是否等于TopicPartitionOffset值b
        /// </summary>
        /// <param name="a">要比较的第一个TopicPartitionOffset值</param>
        /// <param name="b">要比较的第二个TopicPartitionOffset值</param>
        /// <returns>如果TopicPartitionOffset值a和b相等则返回true，否则返回false</returns>
        public static bool operator ==(TopicPartitionOffset a, TopicPartitionOffset b)
            => a.Equals(b);

        /// <summary>
        /// 测试TopicPartitionOffset值a是否不等于TopicPartitionOffset值b
        /// </summary>
        /// <param name="a">要比较的第一个TopicPartitionOffset值</param>
        /// <param name="b">要比较的第二个TopicPartitionOffset值</param>
        /// <returns>如果TopicPartitionOffset值a和b不相等则返回true，否则返回false</returns>
        public static bool operator !=(TopicPartitionOffset a, TopicPartitionOffset b)
            => !(a == b);

        /// <summary>
        /// 返回此TopicPartitionOffset的哈希代码
        /// </summary>
        /// <returns>指定此TopicPartitionOffset哈希值的整数</returns>
        public override int GetHashCode()
            => Topic.GetHashCode() * 17 + Partition.GetHashCode() * 31 + Offset.GetHashCode();

        /// <summary>
        /// 返回TopicPartitionOffset对象的字符串表示形式
        /// </summary>
        /// <returns>表示TopicPartitionOffset对象的字符串</returns>
        public override string ToString()
            => $"{Topic} [{Partition}] @{Offset}";
    }
}
