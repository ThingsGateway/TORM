namespace TDengine.TMQ
{
    /// <summary>
    /// TMQ消息头实现类
    /// </summary>
    public class Header : IHeader
    {
        private byte[] val;

        /// <summary>
        /// 消息头键
        /// </summary>
        public string Key { get; private set; }

        /// <summary>
        /// 获取消息头值字节数组
        /// </summary>
        /// <returns>字节数组</returns>
        public byte[] GetValueBytes()
        {
            return val;
        }

        /// <summary>
        /// 构造函数
        /// </summary>
        /// <param name="key">消息头键</param>
        /// <param name="value">消息头值</param>
        public Header(string key, byte[] value)
        {
            ArgumentNullException.ThrowIfNull(key, "tmq message header key cannot be null.");

            Key = key;
            val = value;
        }
    }
}
