namespace TDengine.TMQ
{
    /// <summary>
    /// TMQ消费者接口
    /// </summary>
    /// <typeparam name="TValue">消息值类型</typeparam>
    public interface IConsumer<TValue>
    {
        /// <summary>
        /// 消费消息
        /// </summary>
        /// <param name="millisecondsTimeout">超时时间（毫秒）</param>
        /// <returns>消费结果</returns>
        ConsumeResult<TValue> Consume(int millisecondsTimeout);

        /// <summary>
        /// 获取当前分配的分区列表
        /// </summary>
        List<TopicPartition> Assignment { get; }

        /// <summary>
        /// 获取订阅的主题列表
        /// </summary>
        /// <returns>主题列表</returns>
        List<string> Subscription();

        /// <summary>
        /// 订阅主题集合
        /// </summary>
        /// <param name="topic">主题集合</param>
        void Subscribe(IEnumerable<string> topic);

        /// <summary>
        /// 订阅单个主题
        /// </summary>
        /// <param name="topic">主题名称</param>
        void Subscribe(string topic);

        /// <summary>
        /// 取消当前订阅
        /// </summary>
        void Unsubscribe();

        /// <summary>
        /// 提交消费结果
        /// </summary>
        /// <param name="consumerResult">消费结果</param>
        void Commit(ConsumeResult<TValue> consumerResult);

        /// <summary>
        /// 提交所有已消费的偏移量
        /// </summary>
        /// <returns>主题分区偏移量列表</returns>
        List<TopicPartitionOffset> Commit();

        /// <summary>
        /// 提交指定的偏移量
        /// </summary>
        /// <param name="offsets">偏移量集合</param>
        void Commit(IEnumerable<TopicPartitionOffset> offsets);

        /// <summary>
        /// 定位到指定偏移量
        /// </summary>
        /// <param name="tpo">主题分区偏移量</param>
        void Seek(TopicPartitionOffset tpo);

        /// <summary>
        /// 获取已提交的偏移量
        /// </summary>
        /// <param name="timeout">超时时间</param>
        /// <returns>主题分区偏移量列表</returns>
        List<TopicPartitionOffset> Committed(TimeSpan timeout);

        /// <summary>
        /// 获取指定分区的已提交偏移量
        /// </summary>
        /// <param name="partitions">分区集合</param>
        /// <param name="timeout">超时时间</param>
        /// <returns>主题分区偏移量列表</returns>
        List<TopicPartitionOffset> Committed(IEnumerable<TopicPartition> partitions, TimeSpan timeout);

        /// <summary>
        /// 获取指定分区的当前位置
        /// </summary>
        /// <param name="partition">主题分区</param>
        /// <returns>偏移量</returns>
        Offset Position(TopicPartition partition);

        /// <summary>
        /// 关闭消费者
        /// </summary>
        void Close();
    }
}
