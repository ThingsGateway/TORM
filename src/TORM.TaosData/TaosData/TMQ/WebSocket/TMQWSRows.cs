//------------------------------------------------------------------------------
//  此代码版权声明为全文件覆盖，如有原作者特别声明，会在下方手动补充
//  此代码版权（除特别声明外的代码）归作者本人Diego所有
//  源代码使用协议遵循本仓库的开源协议及附加协议
//  Gitee源代码仓库：https://gitee.com/diego2098/ThingsGateway
//  Github源代码仓库：https://github.com/kimdiego2098/ThingsGateway
//  使用文档：https://runtime.thingsgateway.cn/
//  QQ群：605534569
//------------------------------------------------------------------------------

using TDengine.Driver;
using TDengine.Driver.Impl.WebSocketMethods;
using TDengine.Driver.Impl.WebSocketMethods.Protocol;

namespace TDengine.TMQ.WebSocket
{
    /// <summary>
    /// TMQ WebSocket数据行实现
    /// </summary>
    public class TMQWSRows : AbstractRows
    {
        private readonly TMQConnection _connection;
        private readonly ulong _resultId;

        /// <summary>
        /// 构造函数
        /// </summary>
        /// <param name="result">轮询响应结果</param>
        /// <param name="connection">TMQ连接</param>
        /// <param name="tz">时区信息</param>
        public TMQWSRows(WSTMQPollResp result, TMQConnection connection, TimeZoneInfo tz) : base(24, 38, tz)
        {
            _connection = connection;
            _resultId = result.MessageId;
        }

        /// <summary>
        /// 获取数据块
        /// </summary>
        protected override void FetchBlock()
        {
            if (Block == null)
            {
                var fetchRawResp = _connection.FetchRawBlock(_resultId);
                Block = fetchRawResp;
                BlockInfo = TmqBlockReader.Parse(Block);
                BlockIndex = 0;
            }
            else
            {
                BlockIndex += 1;
            }

            if (BlockIndex == BlockInfo.Length)
            {
                Completed = true;
                return;
            }

            BlockReader.SetTMQBlock(Block, BlockInfo[BlockIndex].precision, BlockInfo[BlockIndex].rawBlockOffset);
            BlockRows = BlockReader.GetRows();
            CurrentRow = 0;

            FieldCount = BlockInfo[BlockIndex].schemas.Length;
            TableName = BlockInfo[BlockIndex].tableName;
            Metas = new List<TDengineMeta>();
            for (int i = 0; i < FieldCount; i++)
            {
                Metas.Add(new TDengineMeta
                {
                    name = BlockInfo[BlockIndex].schemas[i].name,
                    type = BlockInfo[BlockIndex].schemas[i].colType,
                    size = BlockInfo[BlockIndex].schemas[i].bytes,
                });
            }
        }
    }
}