namespace TDengine.TMQ
{
    /// <summary>
    /// 序列化上下文类
    /// </summary>
    public class SerializationContext
    {
        /// <summary>
        /// 获取或设置消息组件类型
        /// </summary>
        public MessageComponentType Component { get; set; }

        /// <summary>
        /// 获取或设置主题
        /// </summary>
        public string Topic { get; set; }

        /// <summary>
        /// 获取或设置分区
        /// </summary>
        public Partition Partition { get; set; }

        /// <summary>
        /// 获取或设置偏移量
        /// </summary>
        public Offset Offset { get; set; }

        /// <summary>
        /// 获取或设置时间戳
        /// </summary>
        public long Timestamp { get; set; }

        /// <summary>
        /// 获取或设置消息头
        /// </summary>
        public Headers Headers { get; set; }

        /// <summary>
        /// 构造函数
        /// </summary>
        public SerializationContext()
        {
            Topic = "";
            Headers = new Headers();
        }
    }
}
