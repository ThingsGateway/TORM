using TDengine.Driver;

namespace TDengine.TMQ
{
    /// <summary>
    /// TMQ消息类
    /// </summary>
    /// <typeparam name="TValue">消息值类型</typeparam>
    public class TmqMessage<TValue>
    {
        /// <summary>
        /// 表名
        /// </summary>
        public string TableName { get; set; }
        /// <summary>
        /// 消息值
        /// </summary>
        public TValue Value { get; set; }
    }

    /// <summary>
    /// 消费结果类
    /// </summary>
    /// <typeparam name="TValue">消息值类型</typeparam>
    public class ConsumeResult<TValue>
    {
        /// <summary>
        /// 消息关联的主题
        /// </summary>
        public string Topic { get; set; }

        /// <summary>
        /// 消息关联的分区
        /// </summary>
        public Partition Partition { get; set; }

        /// <summary>
        /// 消息关联的分区偏移量
        /// </summary>
        public Offset Offset { get; set; }

        /// <summary>
        /// 消息ID
        /// </summary>
        public ulong MessageId { get; }

        /// <summary>
        /// 消息类型
        /// </summary>
        public TMQ_RES Type { get; set; }

        /// <summary>
        /// 消息关联的TopicPartition
        /// </summary>
        public TopicPartition TopicPartition
            => new TopicPartition(Topic, Partition);

        /// <summary>
        /// 消息关联的TopicPartitionOffset
        /// </summary>
        public TopicPartitionOffset TopicPartitionOffset
        {
            get => new TopicPartitionOffset(Topic, Partition, Offset);
            set
            {
                Topic = value.Topic;
                Partition = value.Partition;
                Offset = value.Offset;
            }
        }

        /// <summary>
        /// 消息列表
        /// </summary>
        public List<TmqMessage<TValue>> Message { get; set; }

        /// <summary>
        /// 构造函数
        /// </summary>
        /// <param name="topic">主题</param>
        /// <param name="partition">分区</param>
        /// <param name="offset">偏移量</param>
        /// <param name="type">消息类型</param>
        public ConsumeResult(string topic, Partition partition, Offset offset, TMQ_RES type)
        {
            Topic = topic;
            Partition = partition;
            Offset = offset;
            Type = type;
            Message = new List<TmqMessage<TValue>>();
        }

        /// <summary>
        /// 构造函数
        /// </summary>
        /// <param name="messageId">消息ID</param>
        /// <param name="topic">主题</param>
        /// <param name="partition">分区</param>
        /// <param name="offset">偏移量</param>
        /// <param name="type">消息类型</param>
        public ConsumeResult(ulong messageId, string topic, Partition partition, Offset offset, TMQ_RES type) : this(topic, partition, offset, type)
        {
            MessageId = messageId;
        }

    }
}
