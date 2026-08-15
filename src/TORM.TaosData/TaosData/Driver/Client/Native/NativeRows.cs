using System.Runtime.InteropServices;

using TDengine.Driver.Impl.NativeMethods;

namespace TDengine.Driver.Client.Native
{
    /// <summary>
    /// 原生数据行实现
    /// </summary>
    public class NativeRows : AbstractRows, IRows
    {
        private IntPtr _result;
        private IntPtr _block = IntPtr.Zero;
        private readonly bool _disableFreeResult;

        /// <summary>
        /// 构造函数（用于更新操作）
        /// </summary>
        /// <param name="affectedRows">影响行数</param>
        public NativeRows(int affectedRows) : base(affectedRows)
        {
        }

        /// <summary>
        /// 构造函数（用于查询操作）
        /// </summary>
        /// <param name="result">结果指针</param>
        /// <param name="tz">时区信息</param>
        /// <param name="disableFreeResult">是否禁用释放结果</param>
        public NativeRows(IntPtr result, TimeZoneInfo tz, bool disableFreeResult)
            : base(NativeMethods.FieldCount(result), NativeMethods.FetchFields(result), tz,
                NativeMethods.ResultPrecision(result))
        {
            _disableFreeResult = disableFreeResult;
            _result = result;
        }

        /// <summary>
        /// 释放资源
        /// </summary>
        public override void Dispose()
        {
            if (_disableFreeResult)
            {
                return;
            }

            if (_result != IntPtr.Zero)
            {
                NativeMethods.FreeResult(_result);
                _result = IntPtr.Zero;
            }
        }

        /// <summary>
        /// 是否有数据块数据
        /// </summary>
        /// <returns>是否有数据</returns>
        protected override bool HasBlockData() => _block != IntPtr.Zero;

        /// <summary>
        /// 获取数据块
        /// </summary>
        protected override void FetchBlock()
        {
            IntPtr numOfRowsPrt = Marshal.AllocHGlobal(sizeof(Int32));
            IntPtr pDataPtr = Marshal.AllocHGlobal(IntPtr.Size);
            try
            {
                int code = NativeMethods.FetchRawBlock(_result, numOfRowsPrt, pDataPtr);
                if (code != 0)
                {
                    throw new TDengineError(code, NativeMethods.Error(_result));
                }

                int numOfRows = Marshal.ReadInt32(numOfRowsPrt);
                if (numOfRows == 0)
                {
                    Completed = true;
                }
                else if (numOfRows < 0)
                {
                    throw new TDengineError(NativeMethods.ErrorNo(_result), NativeMethods.Error(_result));
                }
                else
                {
                    BlockSize = numOfRows;
                    CurrentRow = 0;
                    var dataPtr = Marshal.ReadIntPtr(pDataPtr);
                    _block = dataPtr;
                    BlockReader.SetBlockPtr(dataPtr, BlockSize);
                }
            }
            catch
            {
                _block = IntPtr.Zero;
                Completed = true;
                throw;
            }
            finally
            {
                Marshal.FreeHGlobal(numOfRowsPrt);
                Marshal.FreeHGlobal(pDataPtr);
            }
        }
    }
}