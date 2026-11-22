using System.Data.Common;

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

    /// <summary>已知参数数量时直接填充最终数组；静态工厂保留执行器的虚方法和列类型绑定，不创建闭包或中间数组。</summary>
    internal static DbParameter[] CreateParameters<TState>(Dictionary<string, object?> parameters, TState state,
        Func<TState, string, object, EntityColumnInfo?, DbParameter> factory)
    {
        if (parameters.Count == 0)
            return [];
        var result = new DbParameter[parameters.Count];
        var columns = parameters as SqlParameterValues;
        var index = 0;
        foreach (var parameter in parameters)
            result[index++] = factory(state, parameter.Key, parameter.Value ?? DBNull.Value, columns?.GetColumn(parameter.Key));
        return result;
    }
}
