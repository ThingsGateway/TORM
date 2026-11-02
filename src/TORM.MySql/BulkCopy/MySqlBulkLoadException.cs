using MySqlConnector;

using System.Data.Common;

namespace TORM;

/// <summary>原生批量加载的重复键或值截断警告会造成数据丢失，通过数据库异常交给事务调用方处理。</summary>
public sealed class MySqlBulkLoadException : DbException
{
    /// <summary>保留服务端的结构化错误码和消息，调用方无需解析组合消息。</summary>
    public IReadOnlyList<MySqlError> Warnings { get; }

    /// <summary>只在加载完成并收集到数据警告后创建异常，保留本次加载的独立警告快照。</summary>
    internal MySqlBulkLoadException(IReadOnlyList<MySqlError> warnings)
        : base("MySQL bulk load failed: " + string.Join("; ", warnings.Select(warning => $"{warning.ErrorCode}: {warning.Message}")))
        => Warnings = Array.AsReadOnly(warnings.ToArray());
}
