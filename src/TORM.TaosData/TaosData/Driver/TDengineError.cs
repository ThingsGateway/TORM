//------------------------------------------------------------------------------
//  此代码版权声明为全文件覆盖，如有原作者特别声明，会在下方手动补充
//  此代码版权（除特别声明外的代码）归作者本人Diego所有
//  源代码使用协议遵循本仓库的开源协议及附加协议
//  Gitee源代码仓库：https://gitee.com/diego2098/ThingsGateway
//  Github源代码仓库：https://github.com/kimdiego2098/ThingsGateway
//  使用文档：https://runtime.thingsgateway.cn/
//  QQ群：605534569
//------------------------------------------------------------------------------

namespace TDengine.Driver
{
    /// <summary>
    /// TDengine错误异常
    /// </summary>
    public class TDengineError : Exception
    {
        /// <summary>
        /// 错误码
        /// </summary>
        public int Code { get; }

        /// <summary>
        /// 错误信息
        /// </summary>
        public string Error { get; }

        /// <summary>
        /// 扩展错误字节
        /// </summary>
        public ICollection<Byte> ExtendedErrorBytes { get; }

        /// <summary>
        /// 扩展错误字符串
        /// </summary>
        public string ExtendedErrorString { get; }

        /// <summary>
        /// 内部错误码
        /// </summary>
        public enum InternalErrorCode
        {
            /// <summary>
            /// WebSocket重连失败
            /// </summary>
            WS_RECONNECT_FAILED = 0xf001,

            /// <summary>
            /// WebSocket意外消息
            /// </summary>
            WS_UNEXPECTED_MESSAGE = 0xf002,

            /// <summary>
            /// WebSocket连接关闭
            /// </summary>
            WS_CONNECTION_CLOSED = 0xf003,

            /// <summary>
            /// WebSocket写入超时
            /// </summary>
            WS_WRITE_TIMEOUT = 0xf004,

            /// <summary>
            /// WebSocket连接失败
            /// </summary>
            WS_CONNECT_FAILED = 0xf005,

            /// <summary>
            /// WebSocket接收到关闭帧
            /// </summary>
            WS_RECEIVE_CLOSE_FRAME = 0xf006,
        }

        /// <summary>
        /// 构造函数
        /// </summary>
        /// <param name="code">错误码</param>
        /// <param name="error">错误信息</param>
        public TDengineError(int code, string error) : base($"code:[0x{(code & 0xffff):x}],error:{error}")
        {
            Code = code & 0xffff;
            Error = error;
        }

        /// <summary>
        /// 构造函数
        /// </summary>
        /// <param name="code">错误码</param>
        /// <param name="error">错误信息</param>
        /// <param name="extendedErrorBytes">扩展错误字节</param>
        /// <param name="extendedErrorString">扩展错误字符串</param>
        public TDengineError(int code, string error, byte[] extendedErrorBytes, string extendedErrorString) : base(
            $"code:[0x{(code & 0xffff):x}],error:{error},extendedBytes:{Format(extendedErrorBytes)},extendedString:{extendedErrorString}")
        {
            Code = code & 0xffff;
            Error = error;
            ExtendedErrorBytes = extendedErrorBytes;
            ExtendedErrorString = extendedErrorString;
        }

        /// <summary>
        /// 构造函数
        /// </summary>
        /// <param name="code">错误码</param>
        /// <param name="error">错误信息</param>
        /// <param name="extendedErrorString">扩展错误字符串</param>
        public TDengineError(int code, string error, string extendedErrorString) : base(
            $"code:[0x{(code & 0xffff):x}],error:{error},extendedString:{extendedErrorString}")
        {
            Code = code & 0xffff;
            Error = error;
            ExtendedErrorString = extendedErrorString;
        }

        private static string Format(byte[] extendedError)
        {
            string hexString = "";
            for (int i = 0; i < extendedError.Length; i++)
            {
                hexString += $"0x{extendedError[i]:X2},";
            }

            return hexString;
        }
    }
}