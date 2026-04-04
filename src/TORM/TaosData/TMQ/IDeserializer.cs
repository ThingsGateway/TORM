namespace TDengine.TMQ
{
    /// <summary>
    /// 反序列化器接口
    /// </summary>
    /// <typeparam name="T">目标类型</typeparam>
    public interface IDeserializer<T>
    {
        /// <summary>
        /// 反序列化数据
        /// </summary>
        /// <param name="data">TMQ数据行</param>
        /// <param name="isNull">是否为空</param>
        /// <param name="context">序列化上下文</param>
        /// <returns>反序列化后的对象</returns>
        T? Deserialize(ITMQRows data, bool isNull, SerializationContext context);
    }
}
