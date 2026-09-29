

using System.Runtime.InteropServices;

using TDengine.Driver;
using TDengine.Driver.Impl.NativeMethods;

namespace TDengine.TMQ.Native
{
    /// <summary>
    /// TMQ Native数据行实现
    /// </summary>
    public class TMQNativeRows : AbstractRows, ITMQRows
    {
        private readonly IntPtr _result;

        /// <summary>
        /// 构造函数
        /// </summary>
        /// <param name="result">结果指针</param>
        /// <param name="tz">时区信息</param>
        public TMQNativeRows(IntPtr result, TimeZoneInfo tz) : base(0, 0, tz)
        {
            _result = result;
        }

        /// <summary>
        /// 获取数据块
        /// </summary>
        protected override void FetchBlock()
        {
            if (Block == null)
            {
                int structSize = Marshal.SizeOf<TMQRawData>();
                IntPtr raw = Marshal.AllocHGlobal(structSize);
                try
                {
                    var code = NativeMethods.TmqGetRaw(_result, raw);
                    if (code != 0)
                    {
                        throw new TDengineError(code, NativeMethods.Error(_result));
                    }

                    TMQRawData rawData = Marshal.PtrToStructure<TMQRawData>(raw);
                    Block = new byte[rawData.rawLen];
                    Marshal.Copy(rawData.raw, Block, 0, (int)rawData.rawLen);
                    BlockInfo = TmqBlockReader.Parse(Block);
                    BlockIndex = 0;
                }
                finally
                {
                    Marshal.FreeHGlobal(raw);
                }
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