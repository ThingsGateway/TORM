using System.Collections;

namespace TGateway.Test.OrmTest;

/// <summary>一次性输入能揭示额外计数枚举和未释放枚举器的问题。</summary>
internal sealed class SingleUseBulkEnumerable<T>(IEnumerable<T> source) : IEnumerable<T>
{
    /// <summary>生产者被获取枚举器的次数。</summary>
    public int EnumerationCount { get; private set; }
    /// <summary>枚举器在正常或异常路径完成释放的次数。</summary>
    public int DisposeCount { get; private set; }
    /// <summary>重复枚举立即失败，不能依赖可重放列表掩盖双重消费。</summary>
    public IEnumerator<T> GetEnumerator()
    {
        if (++EnumerationCount != 1) throw new InvalidOperationException("The input can only be enumerated once.");
        return Enumerate().GetEnumerator();
    }
    /// <summary>非泛型入口遵守相同的一次性输入契约。</summary>
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    /// <summary>真实迭代器退出时记录释放，不依赖驱动内部类型或反射。</summary>
    private IEnumerable<T> Enumerate()
    {
        try
        {
            foreach (var item in source) yield return item;
        }
        finally { DisposeCount++; }
    }
}
