using Microsoft.Data.Sqlite;

using System.Data.Common;

using TORM;

namespace TGateway.Test.OrmTest.SqliteNative;

/// <summary>同一组 ORM SQL 和参数分别交给原生绑定或标准驱动执行，以数据库事实比较行为。</summary>
internal sealed class SqliteComparisonAdo(IDbProvider provider, bool forceDriver, string connectionString = "Data Source=:memory:;Pooling=False")
    : AdoProvider(new ConnectionConfig { DatabaseType = DatabaseType.Sqlite, ConnectionString = connectionString, CommandTimeout = 1 }, provider)
{
    /// <summary>通过现有虚执行入口安排参数变化、事务变化及错误注入。</summary>
    internal Action<DbCommand>? BeforeCommand { get; set; }

    /// <summary>实际成功执行后可核对原生语句状态，不依赖日志文案同步。</summary>
    internal Action<DbCommand>? AfterCommand { get; set; }

    /// <summary>普通参数使对照命令进入现有驱动分支，参数数组同步替换以保持同一命令跨行复用的行为。</summary>
    public override async Task<int> ExecuteNonQueryAsync(DbCommand? command, DbParameter[]? parameters = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (forceDriver && command.Parameters.Count > 0 && !command.Parameters.Cast<DbParameter>().Any(parameter => parameter.GetType() == typeof(SqliteParameter)))
        {
            var parameter = command.Parameters[0];
            var managed = new SqliteParameter(parameter.ParameterName, parameter.Value);
            command.Parameters[0] = managed;
            if (parameters != null)
                for (var index = 0; index < parameters.Length; index++)
                    if (ReferenceEquals(parameters[index], parameter)) parameters[index] = managed;
        }
        BeforeCommand?.Invoke(command);
        var result = await base.ExecuteNonQueryAsync(command, parameters, cancellationToken);
        AfterCommand?.Invoke(command);
        return result;
    }
}
