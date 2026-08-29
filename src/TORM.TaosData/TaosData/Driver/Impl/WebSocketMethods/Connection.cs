using System.Text;

using TDengine.Driver.Impl.WebSocketMethods.Protocol;

namespace TDengine.Driver.Impl.WebSocketMethods
{
    /// <summary>
    /// WebSocket连接类
    /// </summary>
    public partial class Connection : BaseConnection
    {
        private readonly string _user;
        private readonly string _password;
        private readonly string _db;
        private readonly string _bearerToken;
        private readonly string _timezone = string.Empty;

        /// <summary>
        /// 构造函数
        /// </summary>
        /// <param name="addr">服务器地址</param>
        /// <param name="user">用户名</param>
        /// <param name="password">密码</param>
        /// <param name="db">数据库名</param>
        /// <param name="bearerToken">Bearer令牌</param>
        /// <param name="connectTimeout">连接超时时间</param>
        /// <param name="readTimeout">读取超时时间</param>
        /// <param name="writeTimeout">写入超时时间</param>
        /// <param name="enableCompression">是否启用压缩</param>
        /// <param name="connectionTimezone">连接时区</param>
        public Connection(string addr, string user, string password, string db, string bearerToken,
            TimeSpan connectTimeout = default,
            TimeSpan readTimeout = default, TimeSpan writeTimeout = default, bool enableCompression = false,
            TimeZoneInfo connectionTimezone = null) : base(
            addr, connectTimeout, readTimeout, writeTimeout, enableCompression)
        {
            _user = user;
            _password = password;
            _db = db;
            _bearerToken = bearerToken;
            if (connectionTimezone != null)
            {
                _timezone = connectionTimezone.Id;
            }
        }

        /// <summary>
        /// 连接到服务器
        /// </summary>
        public void Connect()
        {
            Connect(false);
        }

        /// <summary>
        /// 连接到服务器并按需请求taosAdapter实例列表。
        /// </summary>
        /// <param name="listInstances">是否请求实例列表</param>
        /// <returns>连接响应</returns>
        public WSConnResp Connect(bool listInstances)
        {
            var reqId = _GetReqId();
            return SendJsonBackJson<WSConnReq, WSConnResp>(WSAction.Conn, new WSConnReq
            {
                ReqId = reqId,
                User = _user,
                Password = _password,
                Db = _db,
                Timezone = _timezone,
                App = TDengineConstant.ProcessName,
                Connector = TDengineConstant.WsConnectorInfo,
                BearerToken = _bearerToken,
                ListInstances = listInstances ? true : null
            }, reqId);
        }

        /// <summary>
        /// 执行二进制查询
        /// </summary>
        /// <param name="sql">SQL语句</param>
        /// <param name="reqid">请求ID</param>
        /// <returns>查询响应</returns>
        public WSQueryResp BinaryQuery(string sql, ulong reqid = 0)
        {
            if (reqid == 0)
            {
                reqid = _GetReqId();
            }

            //p0 uin64  req_id
            //p0+8 uint64  message_id
            //p0+16 uint64 action
            //p0+24 uint16 version
            //p0+26 uint32 sql_len
            //p0+30 raw sql
            var src = Encoding.UTF8.GetBytes(sql);
            var req = new byte[30 + src.Length];
            WriteUInt64ToBytes(req, reqid, 0);
            WriteUInt64ToBytes(req, 0, 8);
            WriteUInt64ToBytes(req, WSActionBinary.BinaryQueryMessage, 16);
            WriteUInt16ToBytes(req, 1, 24);
            WriteUInt32ToBytes(req, (uint)src.Length, 26);
            Buffer.BlockCopy(src, 0, req, 30, src.Length);

            return SendBinaryBackJson<WSQueryResp>(req, reqid);
        }

        /// <summary>
        /// 获取原始数据块
        /// </summary>
        /// <param name="resultId">结果ID</param>
        /// <returns>数据块</returns>
        public byte[] FetchRawBlockBinary(ulong resultId)
        {
            //p0 uin64  req_id
            //p0+8 uint64  message_id
            //p0+16 uint64 action
            //p0+24 uint16 version
            var req = new byte[32];
            var reqId = _GetReqId();
            WriteUInt64ToBytes(req, reqId, 0);
            WriteUInt64ToBytes(req, resultId, 8);
            WriteUInt64ToBytes(req, WSActionBinary.FetchRawBlockMessage, 16);
            WriteUInt64ToBytes(req, 1, 24);
            return SendBinaryBackBytes(req, reqId);
        }

        /// <summary>
        /// 释放结果
        /// </summary>
        /// <param name="resultId">结果ID</param>
        public void FreeResult(ulong resultId)
        {
            var reqId = _GetReqId();
            SendJson(WSAction.FreeResult, new WSFreeResultReq
            {
                ReqId = reqId,
                ResultId = resultId
            }, reqId);
        }
    }
}
