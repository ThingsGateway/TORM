using TDengine.Driver.Impl.WebSocketMethods.Protocol;

namespace TDengine.Driver.Impl.WebSocketMethods
{
    /// <summary>
    /// Connection类的无模式插入扩展
    /// </summary>
    public partial class Connection
    {
        /// <summary>
        /// 无模式插入
        /// </summary>
        /// <param name="lines">数据行</param>
        /// <param name="protocol">协议类型</param>
        /// <param name="precision">精度</param>
        /// <param name="ttl">TTL</param>
        /// <param name="reqId">请求ID</param>
        /// <returns>响应对象</returns>
        public WSSchemalessResp SchemalessInsert(string lines, TDengineSchemalessProtocol protocol,
            TDengineSchemalessPrecision precision,
            int ttl, long reqId)
        {
            var uReqId = (ulong)reqId;
            return SendJsonBackJson<WSSchemalessReq, WSSchemalessResp>(WSAction.SchemalessWrite, new WSSchemalessReq
            {
                ReqId = uReqId,
                Protocol = (int)protocol,
                Precision = TDengineConstant.SchemalessPrecisionString(precision),
                TTL = ttl,
                Data = lines,
            }, uReqId);
        }
    }
}