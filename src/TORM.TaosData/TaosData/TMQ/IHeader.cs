namespace TDengine.TMQ
{
    /// <summary>
    /// TMQ消息头接口
    /// </summary>
    public interface IHeader
    {
        /// <summary>
        /// 消息头键
        /// </summary>
        string Key { get; }
        /// <summary>
        /// 获取消息头值字节数组
        /// </summary>
        /// <returns>字节数组</returns>
        byte[] GetValueBytes();
    }
}
