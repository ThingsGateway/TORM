namespace TORM;

/// <summary>保留 SQL 参数值及其生成时的实体列来源，自由 SQL 参数可不关联列。</summary>
internal sealed class SqlParameterValues : Dictionary<string, object?>
{
    /// <summary>列来源与参数使用相同的精确名称，避免批量行号参与列身份判断。</summary>
    private readonly Dictionary<string, EntityColumnInfo> _columns;

    /// <summary>按当前批次容量分配参数与列索引，不持有实体或执行器。</summary>
    internal SqlParameterValues(int capacity) : base(capacity)
    {
        _columns = new Dictionary<string, EntityColumnInfo>(capacity);
    }

    /// <summary>在已知列的生成位置同时登记值和列身份。</summary>
    internal void Add(string name, object? value, EntityColumnInfo column)
    {
        base.Add(name, value);
        _columns.Add(name, column);
    }

    /// <summary>只有带显式来源的参数才参与列专用类型绑定。</summary>
    internal EntityColumnInfo? GetColumn(string name) => _columns.GetValueOrDefault(name);
}
