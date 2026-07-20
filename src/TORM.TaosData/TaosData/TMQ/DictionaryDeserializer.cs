//------------------------------------------------------------------------------
//  此代码版权声明为全文件覆盖，如有原作者特别声明，会在下方手动补充
//  此代码版权（除特别声明外的代码）归作者本人Diego所有
//  源代码使用协议遵循本仓库的开源协议及附加协议
//  Gitee源代码仓库：https://gitee.com/diego2098/ThingsGateway
//  Github源代码仓库：https://github.com/kimdiego2098/ThingsGateway
//  使用文档：https://runtime.thingsgateway.cn/
//  QQ群：605534569
//------------------------------------------------------------------------------

using TDengine.TMQ;

namespace TDengineHelper
{
    /// <summary>
    /// 字典反序列化器
    /// </summary>
    public class DictionaryDeserializer : IDeserializer<Dictionary<string, object>>
    {
        /// <summary>
        /// 默认字典反序列化器实例
        /// </summary>
        public static IDeserializer<Dictionary<string, object>> Dictionary = new DictionaryDeserializer();

        /// <summary>
        /// 反序列化数据
        /// </summary>
        /// <param name="result">TMQ数据行</param>
        /// <param name="isNull">是否为空</param>
        /// <param name="context">序列化上下文</param>
        /// <returns>反序列化后的字典</returns>
        public Dictionary<string, object>? Deserialize(ITMQRows result, bool isNull, SerializationContext context)
        {
            if (isNull) return null;

            var obj = new Dictionary<string, object>();
            for (int col = 0; col < result.FieldCount; col++)
            {
                var name = result.GetName(col);
                obj[name] = result.GetValue(col);
            }
            return obj;
        }
    }
}