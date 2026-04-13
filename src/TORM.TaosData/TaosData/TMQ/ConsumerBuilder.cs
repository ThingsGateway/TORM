using TDengine.Driver;

namespace TDengine.TMQ
{
    /// <summary>
    /// TMQ消费者构建器
    /// </summary>
    /// <typeparam name="TValue">消息值类型</typeparam>
    public class ConsumerBuilder<TValue>
    {
        /// <summary>
        /// 配置键值对集合
        /// </summary>
        protected internal IEnumerable<KeyValuePair<string, string>> Config { get; set; }

        /// <summary>
        /// 值反序列化器
        /// </summary>
        protected internal IDeserializer<TValue> ValueDeserializer { get; set; }

        /// <summary>
        /// 设置值反序列化器
        /// </summary>
        /// <param name="deserializer">反序列化器</param>
        /// <returns>消费者构建器</returns>
        public ConsumerBuilder<TValue> SetValueDeserializer(IDeserializer<TValue> deserializer)
        {
            if (this.ValueDeserializer != null)
            {
                throw new InvalidOperationException("Value deserializer may not be specified more than once.");
            }
            this.ValueDeserializer = deserializer;
            return this;
        }

        /// <summary>
        /// 构建消费者
        /// </summary>
        /// <returns>消费者接口</returns>
        public IConsumer<TValue> Build()
        {
            var connectType = TDengineConstant.ProtocolNative;
            foreach (var kv in Config)
            {
                if (kv.Key == "td.connect.type")
                {
                    connectType = kv.Value;
                }
            }

            switch (connectType)
            {
                case TDengineConstant.ProtocolWebSocket:
                    return new WebSocket.Consumer<TValue>(this);
                case TDengineConstant.ProtocolNative:
                    return new Native.Consumer<TValue>(this);
                default:
                    throw new ArgumentException($"Unsupported connect type: {connectType}");
            }
        }

        /// <summary>
        /// 构造函数
        /// </summary>
        /// <param name="config">配置键值对集合</param>
        public ConsumerBuilder(IEnumerable<KeyValuePair<string, string>> config)
        {
            Config = config;
        }
    }
}
