

namespace TDengine.Driver
{
    /// <summary>
    /// TDengine客户端接口
    /// </summary>
    public interface ITDengineClient : IDisposable
    {
        /// <summary>
        /// 执行查询
        /// </summary>
        /// <param name="query">查询语句</param>
        /// <returns>数据行接口</returns>
        IRows Query(string query);

        /// <summary>
        /// 执行查询
        /// </summary>
        /// <param name="query">查询语句</param>
        /// <param name="reqId">请求ID</param>
        /// <returns>数据行接口</returns>
        IRows Query(string query, long reqId);

        /// <summary>
        /// 执行SQL语句
        /// </summary>
        /// <param name="query">SQL语句</param>
        /// <returns>影响行数</returns>
        long Exec(string query);

        /// <summary>
        /// 执行SQL语句
        /// </summary>
        /// <param name="query">SQL语句</param>
        /// <param name="reqId">请求ID</param>
        /// <returns>影响行数</returns>
        long Exec(string query, long reqId);

        /// <summary>
        /// 无模式插入
        /// </summary>
        /// <param name="lines">数据行</param>
        /// <param name="protocol">协议类型</param>
        /// <param name="precision">精度</param>
        /// <param name="ttl">TTL</param>
        /// <param name="reqId">请求ID</param>
        void SchemalessInsert(string[] lines, TDengineSchemalessProtocol protocol,
            TDengineSchemalessPrecision precision, int ttl, long reqId);

        /// <summary>
        /// 检查连接是否可用
        /// </summary>
        /// <returns>是否可用</returns>
        bool ConnectionAvailable();
    }


}