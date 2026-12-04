using System.Data.Common;

namespace TGateway.Test.OrmTest;

/// <summary>通过已有 ADO 虚方法捕获目录查询的成对参数，不创建网络连接。</summary>
internal sealed class MetadataQueryCapture(IDbProvider provider, AdoProvider? executor = null) : AdoProvider(new ConnectionConfig(), provider)
{
    /// <summary>目录生成的 SQL。</summary>
    public string Sql { get; private set; } = string.Empty;

    /// <summary>按绑定次序保存参数值。</summary>
    public object?[] Values { get; private set; } = [];

    /// <summary>传递给读取器的总行数预算。</summary>
    public int MaxRows { get; private set; }

    /// <summary>记录数据库往返次数，避免逐表请求掩盖批量目录开销。</summary>
    public int Calls { get; private set; }

    /// <summary>保留调用参数并返回空目录，测试只关注请求边界。</summary>
    public override Task<DbQueryResult> QueryRowsAsync(string sql, int maxRows, DbParameter[]? parameters = null, CancellationToken cancellationToken = default)
    {
        Sql = sql;
        Values = parameters?.Select(parameter => parameter.Value).ToArray() ?? [];
        MaxRows = maxRows;
        Calls++;
        return executor?.QueryRowsAsync(sql, maxRows, parameters?.Select(parameter => executor.CreateParameter(parameter.ParameterName, parameter.Value ?? DBNull.Value)).ToArray(), cancellationToken)
            ?? Task.FromResult(new DbQueryResult([], []));
    }
}
