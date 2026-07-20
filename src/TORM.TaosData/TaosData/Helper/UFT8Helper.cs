//------------------------------------------------------------------------------
//  此代码版权声明为全文件覆盖，如有原作者特别声明，会在下方手动补充
//  此代码版权（除特别声明外的代码）归作者本人Diego所有
//  源代码使用协议遵循本仓库的开源协议及附加协议
//  Gitee源代码仓库：https://gitee.com/diego2098/ThingsGateway
//  Github源代码仓库：https://github.com/kimdiego2098/ThingsGateway
//  使用文档：https://runtime.thingsgateway.cn/
//  QQ群：605534569
//------------------------------------------------------------------------------

using System.Runtime.InteropServices;
using System.Text;

namespace TDengineHelper
{
    /// <summary>
    /// UTF8指针结构体
    /// </summary>
    public struct UTF8PtrStruct
    {
        /// <summary>
        /// 指向非托管内存中UTF-8编码字符串的指针
        /// </summary>
        public IntPtr utf8Ptr { get; set; }

        /// <summary>
        /// UTF-8编码字符串的长度
        /// </summary>
        public int utf8StrLength { get; set; }

        /// <summary>
        /// 为输入字符串分配非托管内存（UTF-8编码）
        /// </summary>
        /// <param name="str">输入字符串</param>
        public UTF8PtrStruct(string str)
        {
#if NETSTANDARD2_1_OR_GREATER ||NET5_0_OR_GREATER||NETCOREAPP1_1_OR_GREATER
            utf8StrLength = Encoding.UTF8.GetByteCount(str);
            utf8Ptr = Marshal.StringToCoTaskMemUTF8(str);

#else

            var utf8Bytes = Encoding.UTF8.GetBytes(str);
            utf8StrLength = utf8Bytes.Length;
            byte[] targetUtf8Bytes = new byte[utf8StrLength + 1];
            utf8Bytes.CopyTo(targetUtf8Bytes, 0);

            utf8Ptr = Marshal.AllocHGlobal(utf8StrLength + 1);
            Marshal.Copy(targetUtf8Bytes, 0, utf8Ptr, utf8StrLength + 1);
#endif
        }

        /// <summary>
        /// 释放非托管内存
        /// </summary>
        public void UTF8FreePtr()
        {
#if NETSTANDARD2_1_OR_GREATER ||NET5_0_OR_GREATER||NETCOREAPP1_1_OR_GREATER
            Marshal.FreeCoTaskMem(utf8Ptr);
#else 
            Marshal.FreeHGlobal(utf8Ptr);
#endif
        }

    }

    /// <summary>
    /// 字符串帮助类
    /// </summary>
    public static class StringHelper
    {
        /// <summary>
        /// 将UTF-8指针转换为字符串
        /// </summary>
        /// <param name="ptr">UTF-8指针</param>
        /// <returns>字符串</returns>
        public static string PtrToStringUTF8(IntPtr ptr)
        {
            if (ptr == IntPtr.Zero)
            {
                return string.Empty;
            }
#if NETSTANDARD2_1_OR_GREATER ||NET5_0_OR_GREATER||NETCOREAPP1_1_OR_GREATER
            return Marshal.PtrToStringUTF8(ptr)!;
#else
            int len = 0;
            while (Marshal.ReadByte(ptr, len) != 0)
                len++;

            byte[] buffer = new byte[len];
            Marshal.Copy(ptr, buffer, 0, len);

            return Encoding.UTF8.GetString(buffer);
#endif
        }

        /// <summary>
        /// 将UTF-8指针转换为字符串（指定长度）
        /// </summary>
        /// <param name="ptr">UTF-8指针</param>
        /// <param name="byteLen">字节长度</param>
        /// <returns>字符串</returns>
        public static string PtrToStringUTF8(IntPtr ptr, int byteLen)
        {
#if NETSTANDARD2_1_OR_GREATER ||NET5_0_OR_GREATER||NETCOREAPP1_1_OR_GREATER
            return Marshal.PtrToStringUTF8(ptr, byteLen);
#else
            byte[] buffer = new byte[byteLen];
            Marshal.Copy(ptr, buffer, 0, byteLen);

            return Encoding.UTF8.GetString(buffer);
#endif
        }
    }


}
