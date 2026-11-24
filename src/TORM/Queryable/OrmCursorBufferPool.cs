using System.Buffers;

using TUtility.Collections;

namespace TORM;

/// <summary>为游标序列化复用写入缓冲区，限制池内对象数及单个缓冲区保留容量。</summary>
internal sealed class OrmCursorBufferPool : Pool<ArrayBufferWriter<byte>>
{
    /// <summary>所有实体查询共享同一组游标缓冲区，避免按实体类型各自保留数组。</summary>
    internal static OrmCursorBufferPool Shared { get; } = new();

    /// <summary>沿用基础对象池的容量限制和二代 GC 清理机制。</summary>
    private OrmCursorBufferPool() : base(0, true) { }

    /// <summary>仅在池为空时创建写入器和初始一千零二十四字节数组。</summary>
    protected override ArrayBufferWriter<byte> OnCreate() => new(1024);

    /// <summary>归还前重置有效长度，超过六十四 KiB 的数组交由 GC 回收。</summary>
    public override bool Return(ArrayBufferWriter<byte> value)
    {
        if (value.Capacity > 64 * 1024) return false;

        value.ResetWrittenCount();
        return base.Return(value);
    }
}
