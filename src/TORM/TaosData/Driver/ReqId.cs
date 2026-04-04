using System.Security.Cryptography;

namespace TDengine.Driver
{
    /// <summary>
    /// 请求ID生成器
    /// </summary>
    public static class ReqId
    {
        private static readonly long UuidHashId;
        private static long _serialNo;
        private static readonly long Pid;
        static ReqId()
        {
            var tUuidBytes = Guid.NewGuid().ToByteArray();
            var hashBytes = MD5.HashData(tUuidBytes);
            UuidHashId = ((long)BitConverter.ToUInt32(hashBytes, 0) & 0x07ff) << 52;

            Pid = ((long)(Environment.ProcessId & 0x0f)) << 48;
        }

        /// <summary>
        /// 获取请求ID
        /// </summary>
        /// <returns>请求ID</returns>
        public static long GetReqId()
        {
            long timeSpan = ((DateTime.UtcNow.Ticks - TDengineConstant.TimeZero.Ticks) / 10000) >> 8;
            long val = Interlocked.Increment(ref _serialNo);
            return UuidHashId | Pid | ((timeSpan & 0x3ffffff) << 20) | (val & 0xfffff);
        }

        private const uint C1 = 0xcc9e2d51;
        private const uint C2 = 0x1b873593;

        /// <summary>
        /// MurmurHash32哈希算法
        /// </summary>
        /// <param name="data">数据字节数组</param>
        /// <param name="seed">种子值</param>
        /// <returns>哈希值</returns>
        public static uint MurmurHash32(byte[] data, uint seed)
        {
            uint h1 = seed;

            int nBlocks = data.Length / 4;
            int p = 0;
            uint k1;
            for (int i = 0; i < nBlocks; i++)
            {
                k1 = BitConverter.ToUInt32(data, p);

                k1 *= C1;
                k1 = (k1 << 15) | (k1 >> 17);
                k1 *= C2;

                h1 ^= k1;
                h1 = (h1 << 13) | (h1 >> 19);
                h1 = h1 * 5 + 0xe6546b64;

                p += 4;
            }

            byte[] tail = new byte[data.Length - nBlocks * 4];
            Buffer.BlockCopy(data, nBlocks * 4, tail, 0, tail.Length);

            k1 = 0;
            switch (tail.Length & 3)
            {
                case 3:
                    k1 ^= (uint)tail[2] << 16;
                    goto case 2;
                case 2:
                    k1 ^= (uint)tail[1] << 8;
                    goto case 1;
                case 1:
                    k1 ^= (uint)tail[0];
                    k1 *= C1;
                    k1 = (k1 << 15) | (k1 >> 17);
                    k1 *= C2;
                    h1 ^= k1;
                    break;
            }

            h1 ^= (uint)data.Length;

            h1 ^= h1 >> 16;
            h1 *= 0x85ebca6b;
            h1 ^= h1 >> 13;
            h1 *= 0xc2b2ae35;
            h1 ^= h1 >> 16;

            return h1;
        }

    }
}