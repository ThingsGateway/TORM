using TDengine.Driver.Client.Native;
using TDengine.Driver.Client.Websocket;

namespace TDengine.Driver.Client
{
    /// <summary>
    /// 数据库驱动工厂类
    /// </summary>
    public static class DbDriver
    {
        /// <summary>
        /// 打开TDengine客户端连接
        /// </summary>
        /// <param name="builder">连接字符串构建器</param>
        /// <returns>TDengine客户端接口</returns>
        public static ITDengineClient Open(ConnectionStringBuilder builder)
        {
            if (builder.Protocol == TDengineConstant.ProtocolWebSocket)
            {
                return new WSClient(builder);
            }
            return new NativeClient(builder);
        }
    }
}