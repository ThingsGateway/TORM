using System.Text.Json.Serialization;

namespace TDengine.Driver.Impl.WebSocketMethods.Protocol
{
    /// <summary>
    /// WebSocket操作常量
    /// </summary>
    public static class WSAction
    {
        /// <summary>
        /// 版本查询
        /// </summary>
        public const string Version = "version";

        /// <summary>
        /// 连接
        /// </summary>
        public const string Conn = "conn";

        /// <summary>
        /// 查询
        /// </summary>
        public const string Query = "query";

        /// <summary>
        /// 获取数据
        /// </summary>
        public const string Fetch = "fetch";

        /// <summary>
        /// 获取数据块
        /// </summary>
        public const string FetchBlock = "fetch_block";

        /// <summary>
        /// 释放结果
        /// </summary>
        public const string FreeResult = "free_result";

        /// <summary>
        /// 语句初始化
        /// </summary>
        public const string STMTInit = "init";

        /// <summary>
        /// 语句准备
        /// </summary>
        public const string STMTPrepare = "prepare";

        /// <summary>
        /// 设置表名
        /// </summary>
        public const string STMTSetTableName = "set_table_name";

        /// <summary>
        /// 设置标签
        /// </summary>
        public const string STMTSetTags = "set_tags";

        /// <summary>
        /// 绑定参数
        /// </summary>
        public const string STMTBind = "bind";

        /// <summary>
        /// 添加批处理
        /// </summary>
        public const string STMTAddBatch = "add_batch";

        /// <summary>
        /// 执行语句
        /// </summary>
        public const string STMTExec = "exec";

        /// <summary>
        /// 关闭语句
        /// </summary>
        public const string STMTClose = "close";

        /// <summary>
        /// 获取标签字段
        /// </summary>
        public const string STMTGetTagFields = "get_tag_fields";

        /// <summary>
        /// 获取列字段
        /// </summary>
        public const string STMTGetColFields = "get_col_fields";

        /// <summary>
        /// 使用结果
        /// </summary>
        public const string STMTUseResult = "use_result";

        /// <summary>
        /// 语句2初始化
        /// </summary>
        public const string STMT2Init = "stmt2_init";

        /// <summary>
        /// 语句2准备
        /// </summary>
        public const string STMT2Prepare = "stmt2_prepare";

        /// <summary>
        /// 语句2执行
        /// </summary>
        public const string STMT2Exec = "stmt2_exec";

        /// <summary>
        /// 语句2结果
        /// </summary>
        public const string STMT2Result = "stmt2_result";

        /// <summary>
        /// 语句2关闭
        /// </summary>
        public const string STMT2Close = "stmt2_close";

        /// <summary>
        /// 无模式写入
        /// </summary>
        public const string SchemalessWrite = "insert";
    }

    /// <summary>
    /// WebSocket二进制操作常量
    /// </summary>
    public static class WSActionBinary
    {
        /// <summary>
        /// 设置标签消息
        /// </summary>
        public const int SetTagsMessage = 1;

        /// <summary>
        /// 绑定消息
        /// </summary>
        public const int BindMessage = 2;

        /// <summary>
        /// 二进制查询消息
        /// </summary>
        public const int BinaryQueryMessage = 6;

        /// <summary>
        /// 获取原始数据块消息
        /// </summary>
        public const int FetchRawBlockMessage = 7;

        /// <summary>
        /// 语句2绑定消息
        /// </summary>
        public const int Stmt2BindMessage = 9;
    }

    /// <summary>
    /// TMQ操作常量
    /// </summary>
    public static class WSTMQAction
    {
        /// <summary>
        /// 订阅
        /// </summary>
        public const string TMQSubscribe = "subscribe";

        /// <summary>
        /// 轮询
        /// </summary>
        public const string TMQPoll = "poll";

        /// <summary>
        /// 获取数据
        /// </summary>
        public const string TMQFetch = "fetch";

        /// <summary>
        /// 获取数据块
        /// </summary>
        public const string TMQFetchBlock = "fetch_block";

        /// <summary>
        /// 获取原始数据
        /// </summary>
        public const string TMQFetchRaw = "fetch_raw";

        /// <summary>
        /// 获取JSON元数据
        /// </summary>
        public const string TMQFetchJsonMeta = "fetch_json_meta";

        /// <summary>
        /// 提交
        /// </summary>
        public const string TMQCommit = "commit";

        /// <summary>
        /// 取消订阅
        /// </summary>
        public const string TMQUnsubscribe = "unsubscribe";

        /// <summary>
        /// 获取主题分配
        /// </summary>
        public const string TMQGetTopicAssignment = "assignment";

        /// <summary>
        /// 定位
        /// </summary>
        public const string TMQSeek = "seek";

        /// <summary>
        /// 提交偏移量
        /// </summary>
        public const string TMQCommitOffset = "commit_offset";

        /// <summary>
        /// 获取已提交
        /// </summary>
        public const string TMQCommitted = "committed";

        /// <summary>
        /// 获取位置
        /// </summary>
        public const string TMQPosition = "position";

        /// <summary>
        /// 列出主题
        /// </summary>
        public const string TMQListTopics = "list_topics";
    }

    /// <summary>
    /// WebSocket操作请求类
    /// </summary>
    /// <typeparam name="T">参数类型</typeparam>
    public class WSActionReq<T>
    {
        /// <summary>
        /// 操作名称
        /// </summary>
        [JsonPropertyName("action")] public string Action { get; set; }

        /// <summary>
        /// 参数
        /// </summary>
        [JsonPropertyName("args")] public T Args { get; set; }
    }
}