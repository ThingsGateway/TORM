using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Text;

using TDengine.Driver.Impl.WebSocketMethods.Protocol;

using TUtility.Json.Extension;

namespace TDengine.Driver.Impl.WebSocketMethods
{
    /// <summary>
    /// WebSocket消息
    /// </summary>
    internal class WsMessage
    {
        /// <summary>
        /// 消息内容
        /// </summary>
        internal readonly byte[] Message;

        /// <summary>
        /// 消息类型
        /// </summary>
        internal readonly WebSocketMessageType MessageType;

        /// <summary>
        /// 异常信息
        /// </summary>
        internal readonly Exception Exception;

        /// <summary>
        /// 构造函数
        /// </summary>
        /// <param name="message">消息内容</param>
        /// <param name="messageType">消息类型</param>
        /// <param name="exception">异常信息</param>
        internal WsMessage(byte[] message, WebSocketMessageType messageType, Exception exception)
        {
            Message = message;
            MessageType = messageType;
            Exception = exception;
        }
    }

    /// <summary>
    /// 基础WebSocket连接类
    /// </summary>
    public class BaseConnection
    {
        private readonly ClientWebSocket _client;

        /// <summary>WebSocket 握手的独立超时预算。</summary>
        private readonly TimeSpan _connectTimeout;
        private readonly TimeSpan _readTimeout;
        private readonly TimeSpan _writeTimeout;

        private readonly TimeSpan _defaultConnTimeout = TimeSpan.FromMinutes(1);
        private readonly TimeSpan _defaultReadTimeout = TimeSpan.FromMinutes(5);
        private readonly TimeSpan _defaultWriteTimeout = TimeSpan.FromSeconds(10);

        private readonly ConcurrentDictionary<ulong, TaskCompletionSource<WsMessage>> _pendingRequests =
            new ConcurrentDictionary<ulong, TaskCompletionSource<WsMessage>>();

        private readonly SemaphoreSlim _sendSemaphore = new SemaphoreSlim(1, 1);
        private readonly CancellationTokenSource _closeCts = new CancellationTokenSource();

        /// <summary>关闭和接收退出并发时共用的套接字退场信号。</summary>
        private TaskCompletionSource? _closeCompletion;
        private bool _exit = false;
        private readonly ReaderWriterLockSlim _exitLock = new ReaderWriterLockSlim();

        private bool IsExit
        {
            get
            {
                _exitLock.EnterReadLock();
                try
                {
                    return _exit;
                }
                finally
                {
                    _exitLock.ExitReadLock();
                }
            }
        }

        /// <summary>
        /// 构造函数
        /// </summary>
        /// <param name="addr">服务器地址</param>
        /// <param name="connectTimeout">连接超时时间</param>
        /// <param name="readTimeout">读取超时时间</param>
        /// <param name="writeTimeout">写入超时时间</param>
        /// <param name="enableCompression">是否启用压缩</param>
        protected BaseConnection(string addr, TimeSpan connectTimeout = default,
            TimeSpan readTimeout = default, TimeSpan writeTimeout = default, bool enableCompression = false)
            : this(connectTimeout, readTimeout, writeTimeout, enableCompression)
        {
            RunSync(OpenAsync(addr, CancellationToken.None));
        }

        /// <summary>配置套接字与传输期限，供异步入口在发送登录请求前完成握手。</summary>
        protected BaseConnection(TimeSpan connectTimeout, TimeSpan readTimeout, TimeSpan writeTimeout, bool enableCompression)
        {
            _client = new ClientWebSocket();
            _client.Options.KeepAliveInterval = TimeSpan.FromSeconds(30);
#if NET6_0_OR_GREATER
            if (enableCompression)
            {
                _client.Options.DangerousDeflateOptions = new WebSocketDeflateOptions()
                {
                    ClientMaxWindowBits = 15, // Default value
                    ServerMaxWindowBits = 15, // Default value
                    ClientContextTakeover = true, // Default value
                    ServerContextTakeover = true // Default value
                };
            }
#endif
            if (connectTimeout == default)
            {
                connectTimeout = _defaultConnTimeout;
            }

            if (readTimeout == default)
            {
                readTimeout = _defaultReadTimeout;
            }

            if (writeTimeout == default)
            {
                writeTimeout = _defaultWriteTimeout;
            }

            _connectTimeout = connectTimeout;
            _readTimeout = readTimeout;
            _writeTimeout = writeTimeout;
        }

        /// <summary>等待 WebSocket 握手和版本检查，失败时回收尚未交付的连接。</summary>
        protected async Task OpenAsync(string addr, CancellationToken cancellationToken)
        {
            try
            {
                using (var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
                {
                    cts.CancelAfter(_connectTimeout);
                    try
                    {
                        await _client.ConnectAsync(new Uri(addr), cts.Token).ConfigureAwait(false);
                    }
                    catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
                    {
                        var cause = cts.IsCancellationRequested
                            ? new TimeoutException("The TDengine WebSocket handshake timed out.", ex)
                            : ex;
                        throw new TDengineError((int)TDengineError.InternalErrorCode.WS_CONNECT_FAILED,
                            $"connect to {addr} fail: {ex.Message}", cause);
                    }
                }

                if (_client.State != WebSocketState.Open)
                {
                    throw new TDengineError((int)TDengineError.InternalErrorCode.WS_CONNECT_FAILED,
                        $"connect to {addr} fail");
                }

                _ = ReceiveLoop();
                var versionResp =
                    await AsyncSendJsonBackJson<WSVersionReq, WSVersionResp>(WSAction.Version, new WSVersionReq(), 0,
                        cancellationToken).ConfigureAwait(false);
                TDengineVersion.CheckVersionCompatibility(versionResp.Version);
            }
            catch
            {
                await CloseAsync().ConfigureAwait(false);
                throw;
            }
        }

        /// <summary>
        /// 获取请求ID
        /// </summary>
        /// <returns>请求ID</returns>
        protected static ulong _GetReqId()
        {
            return (ulong)ReqId.GetReqId();
        }


        /// <summary>
        /// 将64位无符号整数写入字节数组
        /// </summary>
        /// <param name="byteArray">字节数组</param>
        /// <param name="value">值</param>
        /// <param name="offset">偏移量</param>
        protected static void WriteUInt64ToBytes(byte[] byteArray, ulong value, int offset)
        {
            byteArray[offset + 0] = (byte)value;
            byteArray[offset + 1] = (byte)(value >> 8);
            byteArray[offset + 2] = (byte)(value >> 16);
            byteArray[offset + 3] = (byte)(value >> 24);
            byteArray[offset + 4] = (byte)(value >> 32);
            byteArray[offset + 5] = (byte)(value >> 40);
            byteArray[offset + 6] = (byte)(value >> 48);
            byteArray[offset + 7] = (byte)(value >> 56);
        }

        /// <summary>
        /// 将32位无符号整数写入字节数组
        /// </summary>
        /// <param name="byteArray">字节数组</param>
        /// <param name="value">值</param>
        /// <param name="offset">偏移量</param>
        protected static void WriteUInt32ToBytes(byte[] byteArray, uint value, int offset)
        {
            byteArray[offset + 0] = (byte)value;
            byteArray[offset + 1] = (byte)(value >> 8);
            byteArray[offset + 2] = (byte)(value >> 16);
            byteArray[offset + 3] = (byte)(value >> 24);
        }

        /// <summary>
        /// 将16位无符号整数写入字节数组
        /// </summary>
        /// <param name="byteArray">字节数组</param>
        /// <param name="value">值</param>
        /// <param name="offset">偏移量</param>
        protected static void WriteUInt16ToBytes(byte[] byteArray, ushort value, int offset)
        {
            byteArray[offset + 0] = (byte)value;
            byteArray[offset + 1] = (byte)(value >> 8);
        }


        /// <summary>
        /// 发送二进制请求并返回二进制响应
        /// </summary>
        /// <param name="request">请求数据</param>
        /// <param name="reqId">请求ID</param>
        /// <returns>响应数据</returns>
        protected byte[] SendBinaryBackBytes(byte[] request, ulong reqId)
        {
            return RunSync(AsyncSendBinaryBackByte(request, reqId));
        }

        /// <summary>供公开同步 SDK 调用等待对应的网络操作。</summary>
        internal static T RunSync<T>(Task<T> task)
        {
            return task.ConfigureAwait(false).GetAwaiter().GetResult();
        }

        /// <summary>供公开同步 SDK 调用等待连接或资源释放。</summary>
        internal static void RunSync(Task task)
        {
            task.ConfigureAwait(false).GetAwaiter().GetResult();
        }

        /// <summary>发送二进制请求并等待匹配的二进制数据块。</summary>
        protected async Task<byte[]> AsyncSendBinaryBackByte(byte[] request, ulong reqId,
            CancellationToken cancellationToken = default)
        {
            var tcs = AddTask(reqId);
            // send request
            try
            {
                await AsyncSendBinary(request, cancellationToken).ConfigureAwait(false);
            }
            catch
            {
                _pendingRequests.TryRemove(new KeyValuePair<ulong, TaskCompletionSource<WsMessage>>(reqId, tcs));
                throw;
            }

            // get response
            var responseMessage = await WaitForResponseWithTimeout(reqId, tcs, cancellationToken).ConfigureAwait(false);
            if (responseMessage.Exception != null) throw responseMessage.Exception;

            var respBytes = responseMessage.Message;
            var messageType = responseMessage.MessageType;
            if (messageType == WebSocketMessageType.Binary)
            {
                return respBytes;
            }

            WSBaseResp resp;
            try
            {
                resp = SystemTextJsonExtension.FromSystemTextJsonString<WSBaseResp>(Encoding.UTF8.GetString(respBytes))!;
            }
            catch (Exception e)
            {
                throw new TDengineError((int)TDengineError.InternalErrorCode.WS_UNEXPECTED_MESSAGE,
                    "receive unexpected message", e.Message);
            }

            throw new TDengineError(resp.Code, resp.Message, request, Encoding.UTF8.GetString(respBytes));
        }

        /// <summary>在读取预算内等待请求完成，取消和超时都移除自己的待完成登记。</summary>
        private async Task<WsMessage> WaitForResponseWithTimeout(ulong reqId, TaskCompletionSource<WsMessage> tcs,
            CancellationToken cancellationToken = default)
        {
            try
            {
                return await tcs.Task.WaitAsync(_readTimeout, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception error) when (error is TimeoutException or OperationCanceledException)
            {
                _pendingRequests.TryRemove(new KeyValuePair<ulong, TaskCompletionSource<WsMessage>>(reqId, tcs));
                if (error is TimeoutException)
                    throw new TimeoutException($"Request timed out. reqId: 0x{reqId:x}", error);
                throw;
            }
        }

        /// <summary>
        /// 发送二进制请求并返回JSON响应
        /// </summary>
        /// <typeparam name="T">响应类型</typeparam>
        /// <param name="request">请求数据</param>
        /// <param name="reqId">请求ID</param>
        /// <returns>响应对象</returns>
        protected T SendBinaryBackJson<T>(byte[] request, ulong reqId) where T : IWSBaseResp
        {
            return RunSync(AsyncSendBinaryBackJson<T>(request, reqId));
        }

        /// <summary>发送二进制请求并解析匹配的 JSON 响应。</summary>
        protected async Task<T> AsyncSendBinaryBackJson<T>(byte[] request, ulong reqId,
            CancellationToken cancellationToken = default) where T : IWSBaseResp
        {
            var tcs = AddTask(reqId);
            // send request
            try
            {
                await AsyncSendBinary(request, cancellationToken).ConfigureAwait(false);
            }
            catch
            {
                _pendingRequests.TryRemove(new KeyValuePair<ulong, TaskCompletionSource<WsMessage>>(reqId, tcs));
                throw;
            }

            // get response
            var responseMessage = await WaitForResponseWithTimeout(reqId, tcs, cancellationToken).ConfigureAwait(false);
            if (responseMessage.Exception != null)
            {
                throw responseMessage.Exception;
            }

            var respBytes = responseMessage.Message;
            var messageType = responseMessage.MessageType;
            if (messageType != WebSocketMessageType.Text)
            {
                throw new TDengineError((int)TDengineError.InternalErrorCode.WS_UNEXPECTED_MESSAGE,
                    "receive unexpected binary message");
            }

            var resp = SystemTextJsonExtension.FromSystemTextJsonString<T>(Encoding.UTF8.GetString(respBytes));
            if (resp.Code == 0) return resp;
            throw new TDengineError(resp.Code, resp.Message);
        }

        /// <summary>
        /// 发送JSON请求并返回JSON响应
        /// </summary>
        /// <typeparam name="T1">请求类型</typeparam>
        /// <typeparam name="T2">响应类型</typeparam>
        /// <param name="action">操作名称</param>
        /// <param name="req">请求对象</param>
        /// <param name="reqId">请求ID</param>
        /// <returns>响应对象</returns>
        protected T2 SendJsonBackJson<T1, T2>(string action, T1 req, ulong reqId) where T2 : IWSBaseResp
        {
            return RunSync(AsyncSendJsonBackJson<T1, T2>(action, req, reqId));
        }

        /// <summary>发送 JSON 请求并解析匹配的登录或操作响应。</summary>
        protected async Task<T2> AsyncSendJsonBackJson<T1, T2>(string action, T1 req, ulong reqId,
            CancellationToken cancellationToken = default) where T2 : IWSBaseResp
        {
            var tcs = AddTask(reqId);
            // send request
            string reqStr;
            try
            {
                reqStr = await AsyncSendJson(action, req, cancellationToken).ConfigureAwait(false);
            }
            catch
            {
                _pendingRequests.TryRemove(new KeyValuePair<ulong, TaskCompletionSource<WsMessage>>(reqId, tcs));
                throw;
            }

            // get response
            var responseMessage = await WaitForResponseWithTimeout(reqId, tcs, cancellationToken).ConfigureAwait(false);
            if (responseMessage.Exception != null)
            {
                throw responseMessage.Exception;
            }

            var respBytes = responseMessage.Message;
            var messageType = responseMessage.MessageType;
            if (messageType != WebSocketMessageType.Text)
            {
                throw new TDengineError((int)TDengineError.InternalErrorCode.WS_UNEXPECTED_MESSAGE,
                    "receive unexpected binary message", respBytes, reqStr);
            }

            T2 resp;
            try
            {
                resp = SystemTextJsonExtension.FromSystemTextJsonString<T2>(Encoding.UTF8.GetString(respBytes));
            }
            catch (Exception e)
            {
                throw new TDengineError((int)TDengineError.InternalErrorCode.WS_UNEXPECTED_MESSAGE,
                    $"receive unexpected message: {e}",
                    "req:" + reqStr + ";resp:" + Encoding.UTF8.GetString(respBytes));
            }

            if (resp.Action != action)
            {
                throw new TDengineError((int)TDengineError.InternalErrorCode.WS_UNEXPECTED_MESSAGE,
                    $"receive unexpected action {resp.Action},req:{reqStr}",
                    Encoding.UTF8.GetString(respBytes));
            }

            if (resp.Code == 0) return resp;
            throw new TDengineError(resp.Code, resp.Message);
        }


        /// <summary>
        /// 发送JSON请求并返回二进制响应
        /// </summary>
        /// <typeparam name="T">请求类型</typeparam>
        /// <param name="action">操作名称</param>
        /// <param name="req">请求对象</param>
        /// <param name="reqId">请求ID</param>
        /// <returns>响应数据</returns>
        protected byte[] SendJsonBackBytes<T>(string action, T req, ulong reqId)
        {
            return RunSync(AsyncSendJsonBackBytes(action, req, reqId));
        }

        private async Task<byte[]> AsyncSendJsonBackBytes<T>(string action, T req, ulong reqId)
        {
            var tcs = AddTask(reqId);
            // send request
            string reqStr;
            try
            {
                reqStr = await AsyncSendJson(action, req).ConfigureAwait(false);
            }
            catch
            {
                _pendingRequests.TryRemove(new KeyValuePair<ulong, TaskCompletionSource<WsMessage>>(reqId, tcs));
                throw;
            }

            // get response
            var responseMessage = await WaitForResponseWithTimeout(reqId, tcs).ConfigureAwait(false);
            if (responseMessage.Exception != null)
            {
                throw responseMessage.Exception;
            }

            var respBytes = responseMessage.Message;
            var messageType = responseMessage.MessageType;
            if (messageType == WebSocketMessageType.Binary)
            {
                return respBytes;
            }

            WSBaseResp resp;
            try
            {
                resp = SystemTextJsonExtension.FromSystemTextJsonString<WSBaseResp>(Encoding.UTF8.GetString(respBytes));
            }
            catch
            {
                throw new TDengineError((int)TDengineError.InternalErrorCode.WS_UNEXPECTED_MESSAGE,
                    "receive unexpected message", "req:" + reqStr + ";resp:" + Encoding.UTF8.GetString(respBytes));
            }

            throw new TDengineError(resp.Code, resp.Message, Encoding.UTF8.GetString(respBytes));
        }

        /// <summary>
        /// 发送JSON请求
        /// </summary>
        /// <typeparam name="T">请求类型</typeparam>
        /// <param name="action">操作名称</param>
        /// <param name="req">请求对象</param>
        /// <param name="reqId">请求ID</param>
        /// <returns>请求字符串</returns>
        protected string SendJson<T>(string action, T req, ulong reqId)
        {
            return RunSync(AsyncSendJson(action, req));
        }

        private TaskCompletionSource<WsMessage> AddTask(ulong reqId)
        {
            _exitLock.EnterReadLock();
            try
            {
                if (_exit)
                {
                    throw new TDengineError((int)TDengineError.InternalErrorCode.WS_CONNECTION_CLOSED,
                        "websocket connection is closed");
                }

                var tcs = new TaskCompletionSource<WsMessage>(TaskCreationOptions.RunContinuationsAsynchronously);
                if (!_pendingRequests.TryAdd(reqId, tcs))
                {
                    throw new InvalidOperationException($"Request with reqId '0x{reqId:x}' already exists.");
                }

                return tcs;
            }
            finally
            {
                _exitLock.ExitReadLock();
            }
        }

        private async Task SendAsync(ArraySegment<byte> data, WebSocketMessageType messageType,
            CancellationToken cancellationToken)
        {
            if (!IsAvailable())
            {
                throw new TDengineError((int)TDengineError.InternalErrorCode.WS_CONNECTION_CLOSED,
                    "websocket connection is closed");
            }

            using (var cts = CancellationTokenSource.CreateLinkedTokenSource(_closeCts.Token, cancellationToken))
            {
                cts.CancelAfter(_writeTimeout);
                try
                {
                    await _client.SendAsync(data, messageType, true, cts.Token).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (_closeCts.IsCancellationRequested)
                    {
                        throw new TDengineError((int)TDengineError.InternalErrorCode.WS_CONNECTION_CLOSED,
                            "websocket connection is closed");
                    }
                    throw new TDengineError((int)TDengineError.InternalErrorCode.WS_WRITE_TIMEOUT,
                        "write message timeout");
                }
            }
        }

        /// <summary>将无需回复的 JSON 操作交给传输层发送。</summary>
        protected async Task<string> AsyncSendJson<T>(string action, T req, CancellationToken cancellationToken = default)
        {
            var request = SystemTextJsonExtension.ToSystemTextJsonString(new WSActionReq<T>
            {
                Action = action,
                Args = req
            });
            await AsyncSendText(request, cancellationToken).ConfigureAwait(false);
            return request;
        }

        private async Task AsyncSendText(string request, CancellationToken cancellationToken)
        {
            await _sendSemaphore.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                var data = new ArraySegment<byte>(Encoding.UTF8.GetBytes(request));
                await SendAsync(data, WebSocketMessageType.Text, cancellationToken).ConfigureAwait(false);
            }
            finally
            {
                _sendSemaphore.Release();
            }
        }

        private async Task AsyncSendBinary(byte[] request, CancellationToken cancellationToken)
        {
            await _sendSemaphore.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                var data = new ArraySegment<byte>(request);
                await SendAsync(data, WebSocketMessageType.Binary, cancellationToken).ConfigureAwait(false);
            }
            finally
            {
                _sendSemaphore.Release();
            }
        }

        private async Task ReceiveLoop()
        {
            Exception exception = null;
            try
            {
                var buffer = new byte[1024 * 8];
                while (_client.State == WebSocketState.Open)
                {
                    WebSocketReceiveResult result;
                    using (MemoryStream memoryStream = new MemoryStream())
                    {
                        do
                        {
                            result = await _client.ReceiveAsync(new ArraySegment<byte>(buffer), _closeCts.Token)
                                .ConfigureAwait(false);
                            if (result.MessageType == WebSocketMessageType.Close)
                            {
                                throw new TDengineError((int)TDengineError.InternalErrorCode.WS_RECEIVE_CLOSE_FRAME,
                                    "receive websocket close frame");
                            }

#pragma warning disable CA1849 // 当在异步方法中时，调用异步方法
                            memoryStream.Write(buffer, 0, result.Count);
#pragma warning restore CA1849 // 当在异步方法中时，调用异步方法
                        } while (!result.EndOfMessage);

                        var bs = memoryStream.ToArray();
                        TaskCompletionSource<WsMessage> tcs;
                        switch (result.MessageType)
                        {
                            case WebSocketMessageType.Binary:
                                if (bs.Length < 16)
                                {
                                    throw new TDengineError((int)TDengineError.InternalErrorCode.WS_UNEXPECTED_MESSAGE,
                                        $"binary message length is less than 16, length:{bs.Length}");
                                }

                                var flag = BitConverter.ToUInt64(bs, 0);
                                var reqId = BitConverter.ToUInt64(bs, 8);
                                // new query response
                                if (flag == 0xffffffffffffffff)
                                {
                                    reqId = BitConverter.ToUInt64(bs, 26);
                                }

                                if (_pendingRequests.TryRemove(reqId, out tcs))
                                {
                                    tcs.TrySetResult(new WsMessage(bs, result.MessageType, null));
                                }

                                break;

                            case WebSocketMessageType.Text:
                                WSBaseResp resp;
                                try
                                {
                                    resp = SystemTextJsonExtension.FromSystemTextJsonString<WSBaseResp>(
                                        Encoding.UTF8.GetString(bs));
                                }
                                catch (Exception e)
                                {
                                    throw new TDengineError((int)TDengineError.InternalErrorCode.WS_UNEXPECTED_MESSAGE,
                                        "receive unexpected message", e.Message);
                                }

                                if (_pendingRequests.TryRemove(resp.ReqId, out tcs))
                                {
                                    tcs.TrySetResult(new WsMessage(bs, result.MessageType, null));
                                }

                                break;
                            default:
                                throw new TDengineError((int)TDengineError.InternalErrorCode.WS_UNEXPECTED_MESSAGE,
                                    "receive unexpected message type");
                        }
                    }
                }
            }
            catch (Exception e)
            {
                exception = e;
            }
            finally
            {
                await CloseAsync(exception).ConfigureAwait(false);
            }
        }

        /// <summary>终止待完成请求并在传输预算内关闭套接字；并发关闭共享退场结果。</summary>
        internal async Task CloseAsync(Exception? error = null)
        {
            TaskCompletionSource completion;
            bool ownsClose;
            _exitLock.EnterWriteLock();
            try
            {
                ownsClose = !_exit;
                completion = _closeCompletion ??= new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                if (ownsClose)
                {
                    _exit = true;
                    foreach (var kvp in _pendingRequests)
                    {
                        if (error != null)
                            kvp.Value.TrySetResult(new WsMessage(null, WebSocketMessageType.Close, error));
                        else
                            kvp.Value.TrySetCanceled();
                    }
                    _pendingRequests.Clear();
                }
            }
            finally
            {
                _exitLock.ExitWriteLock();
            }

            if (!ownsClose)
            {
                await completion.Task.ConfigureAwait(false);
                return;
            }

            try
            {
                await _closeCts.CancelAsync().ConfigureAwait(false);
                using (var cts = new CancellationTokenSource(TimeSpan.FromSeconds(3)))
                {
                    await _client.CloseAsync(WebSocketCloseStatus.NormalClosure, "", cts.Token).ConfigureAwait(false);
                }
            }
            catch
            {
            }
            finally
            {
                _client.Dispose();
                completion.TrySetResult();
            }
        }

        /// <summary>
        /// 关闭连接
        /// </summary>
        public void Close()
        {
            RunSync(CloseAsync());
        }

        /// <summary>
        /// 检查连接是否可用
        /// </summary>
        /// <param name="e">异常信息（可选）</param>
        /// <returns>连接是否可用</returns>
        public bool IsAvailable(Exception e = null)
        {
            if (IsExit) return false;
            if (_client.State != WebSocketState.Open)
                return false;

            switch (e)
            {
                case null:
                    return true;
                case WebSocketException _:
                    return false;
                case AggregateException ae:
                    if (ae.InnerException is WebSocketException) return false;
                    if (ae.InnerException is TDengineError tInnerException)
                    {
                        return IsConnectionAvailableByTdengineError(tInnerException);
                    }

                    return true;
                case TDengineError te:
                    return IsConnectionAvailableByTdengineError(te);
                default:
                    return true;
            }
        }

        internal static bool IsConnectionAvailableByTdengineError(TDengineError te)
        {
            return te.Code != (int)TDengineError.InternalErrorCode.WS_CONNECTION_CLOSED &&
                   te.Code != (int)TDengineError.InternalErrorCode.WS_RECEIVE_CLOSE_FRAME &&
                   te.Code != (int)TDengineError.InternalErrorCode.WS_WRITE_TIMEOUT &&
                   te.Code != (int)TDengineError.InternalErrorCode.WS_UNEXPECTED_MESSAGE &&
                   te.Code != (int)TDengineError.InternalErrorCode.WS_RECONNECT_FAILED;
        }
    }
}
