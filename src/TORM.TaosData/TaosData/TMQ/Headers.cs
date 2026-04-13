using System.Collections;

namespace TDengine.TMQ
{
    /// <summary>
    /// TMQ消息头集合类
    /// </summary>
    public class Headers : IEnumerable<IHeader>
    {
        private readonly List<IHeader> headers = new List<IHeader>();

        /// <summary>
        /// 获取底层列表
        /// </summary>
        public IReadOnlyList<IHeader> BackingList => headers;

        /// <summary>
        /// 添加消息头
        /// </summary>
        /// <param name="key">消息头键</param>
        /// <param name="val">消息头值</param>
        public void Add(string key, byte[] val)
        {
            ArgumentNullException.ThrowIfNull(key, "tmq message header key cannot be null.");

            headers.Add(new Header(key, val));
        }

        /// <summary>
        /// 消息头枚举器内部类
        /// </summary>
        internal class HeadersEnumerator : IEnumerator<IHeader>
        {
            private Headers headers;

            private int location = -1;

            /// <summary>
            /// 构造函数
            /// </summary>
            /// <param name="headers">消息头集合</param>
            public HeadersEnumerator(Headers headers)
            {
                this.headers = headers;
            }

            /// <summary>
            /// 获取当前对象
            /// </summary>
            public object Current
                => ((IEnumerator<IHeader>)this).Current;

            /// <summary>
            /// 获取当前消息头
            /// </summary>
            IHeader IEnumerator<IHeader>.Current
                => headers.headers[location];

            /// <summary>
            /// 释放资源
            /// </summary>
            public void Dispose() { }

            /// <summary>
            /// 移动到下一个元素
            /// </summary>
            /// <returns>是否成功移动</returns>
            public bool MoveNext()
            {
                location += 1;
                if (location >= headers.headers.Count)
                {
                    return false;
                }

                return true;
            }

            /// <summary>
            /// 重置枚举器
            /// </summary>
            public void Reset()
            {
                this.location = -1;
            }
        }

        /// <summary>
        /// 获取枚举器
        /// </summary>
        /// <returns>消息头枚举器</returns>
        public IEnumerator<IHeader> GetEnumerator()
            => new HeadersEnumerator(this);

        /// <summary>
        /// 获取枚举器
        /// </summary>
        /// <returns>枚举器</returns>
        IEnumerator IEnumerable.GetEnumerator()
            => new HeadersEnumerator(this);

        /// <summary>
        /// 根据索引获取消息头
        /// </summary>
        /// <param name="index">索引</param>
        /// <returns>消息头</returns>
        public IHeader this[int index]
            => headers[index];

        /// <summary>
        /// 获取消息头数量
        /// </summary>
        public int Count
            => headers.Count;
    }
}
