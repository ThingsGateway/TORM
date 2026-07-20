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
    /// TMQ数据块读取器
    /// </summary>
    public class TMQBlockReader
    {
        /// <summary>
        /// TMQ原始数据架构
        /// </summary>
        public struct TMQRawDataSchema
        {
            /// <summary>
            /// 列类型
            /// </summary>
            public byte colType;

            /// <summary>
            /// 标志
            /// </summary>
            public sbyte flag;

            /// <summary>
            /// 字节数
            /// </summary>
            public int bytes;

            /// <summary>
            /// 列ID
            /// </summary>
            public int colId;

            /// <summary>
            /// 列名
            /// </summary>
            public string name;
        }

        /// <summary>
        /// TMQ数据块信息
        /// </summary>
        public struct TMQBlockInfo
        {
            /// <summary>
            /// 表名
            /// </summary>
            public string tableName;

            /// <summary>
            /// 精度
            /// </summary>
            public int precision;

            /// <summary>
            /// 原始数据块偏移
            /// </summary>
            public int rawBlockOffset;

            /// <summary>
            /// 架构数组
            /// </summary>
            public TMQRawDataSchema[] schemas;
        }

        private readonly int _offset;

        private byte[] _block;
        private int _currentPos;

        /// <summary>
        /// 构造函数
        /// </summary>
        /// <param name="offset">偏移量</param>
        public TMQBlockReader(int offset)
        {
            _offset = offset;
        }

        /// <summary>
        /// 解析数据块
        /// </summary>
        /// <param name="block">数据块</param>
        /// <returns>数据块信息数组</returns>
        public TMQBlockInfo[] Parse(byte[] block)
        {
            _block = block;
            _currentPos = _offset;
            SkipHeader();
            return ParseBlockInfo();
        }

        private void SkipHeader()
        {
            var v = ParseInt8();
            if (v >= 100)
            {
                var skipCount = ParseInt32();
                Skip(skipCount);
            }
            else
            {
                var skipCount = GetTypeSkip(v);
                Skip(skipCount);
                v = ParseInt8();
                skipCount = GetTypeSkip(v);
                Skip(skipCount);
            }
        }

        private static int GetTypeSkip(sbyte t)
        {
            int skip;
            switch (t)
            {
                case 1:
                    skip = 8;
                    break;
                case 2:
                case 3:
                    skip = 16;
                    break;
                default:
                    throw new Exception("unknown type");
            }

            return skip;
        }

        private void Skip(int count)
        {
            _currentPos += count;
        }

        private byte ParseUint8()
        {
            var v = _block[_currentPos];
            Skip(1);
            return v;
        }

        private sbyte ParseInt8()
        {
            var v = _block[_currentPos];
            Skip(1);
            return (sbyte)v;
        }

        private int ParseInt32()
        {
            var v = BitConverter.ToInt32(_block, _currentPos);
            Skip(4);
            return v;
        }

        private bool ParseBool()
        {
            var v = BitConverter.ToBoolean(_block, _currentPos);
            Skip(1);
            return v;
        }

        private TMQBlockInfo[] ParseBlockInfo()
        {
            var blockNum = ParseInt32();
            var multiBlockInfo = new TMQBlockInfo[blockNum];
            var withTableName = ParseBool();
            var withSchema = ParseBool();
            for (var i = 0; i < blockNum; i++)
            {
                var blockInfo = new TMQBlockInfo();
                var blockTotalLen = ParseVariableByteInteger();
                Skip(17);
                blockInfo.precision = ParseUint8();
                blockInfo.rawBlockOffset = _currentPos;
                Skip(blockTotalLen - 18);
                if (withSchema)
                {
                    var cols = ParseZigzagVariableByteInteger();
                    _ = ParseZigzagVariableByteInteger();
                    blockInfo.schemas = new TMQRawDataSchema[cols];
                    for (var j = 0; j < cols; j++)
                    {
                        var schema = new TMQRawDataSchema();
                        schema.colType = ParseUint8();
                        schema.flag = ParseInt8();
                        schema.bytes = ParseZigzagVariableByteInteger();
                        schema.colId = ParseZigzagVariableByteInteger();
                        schema.name = ParseName();
                        blockInfo.schemas[j] = schema;
                    }
                }

                if (withTableName)
                {
                    blockInfo.tableName = ParseName();
                }

                multiBlockInfo[i] = blockInfo;
            }

            return multiBlockInfo;
        }

        private string ParseName()
        {
            var nameLen = ParseVariableByteInteger();
            var name = System.Text.Encoding.UTF8.GetString(_block, _currentPos, nameLen - 1);
            Skip(nameLen);
            return name;
        }

        private int ParseZigzagVariableByteInteger()
        {
            return TMQBlockReader.ZigzagDecode(ParseVariableByteInteger());
        }

        private static int ZigzagDecode(int n)
        {
            return (n >> 1) ^ (-(n & 1));
        }

        private int ParseVariableByteInteger()
        {
            var multiplier = 1;
            var value = 0;
            while (true)
            {
                var encodedByte = ParseUint8();
                value += (encodedByte & 127) * multiplier;
                if ((encodedByte & 128) == 0)
                {
                    break;
                }

                multiplier *= 128;
            }

            return value;
        }
    }
}