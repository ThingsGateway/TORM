namespace TORM;

/// <summary>容量键沿用实现库提供的标识符比较规则，避免对每次写入分配大小写规范化字符串。</summary>
internal sealed class RowCountTableKeyComparer : IEqualityComparer<(string Table, int Limit)>
{
    /// <summary>比较器在协调域创建时固定，不随单次写入变化。</summary>
    private readonly StringComparer _tableComparer;

    /// <summary>仅接受实现方的名称语义，公共层不判断数据库类型。</summary>
    internal RowCountTableKeyComparer(StringComparison comparison) => _tableComparer = StringComparer.FromComparison(comparison);

    /// <summary>同一物理逻辑表和同一容量上限才可复用在途额度。</summary>
    public bool Equals((string Table, int Limit) x, (string Table, int Limit) y)
        => x.Limit == y.Limit && _tableComparer.Equals(x.Table, y.Table);

    /// <summary>散列与实现方的名称等值规则保持一致，不创建临时字符串。</summary>
    public int GetHashCode((string Table, int Limit) key) => HashCode.Combine(_tableComparer.GetHashCode(key.Table), key.Limit);
}
