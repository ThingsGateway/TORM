

using Npgsql;

using NpgsqlTypes;

using System.Data.Common;

namespace TORM;

/// <summary>
/// PostgreSql数据库提供程序
/// </summary>
public sealed class PostgreSqlProvider : IDbProvider
{
    /// <inheritdoc/>
    public string WithDatabase(string connectionString, string databaseName) => new NpgsqlConnectionStringBuilder(connectionString) { Database = databaseName }.ConnectionString;

    /// <summary>校验 PostgreSQL 的主机列表和端口。</summary>
    public void ValidateConnectionString(string connectionString)
    {
        var builder = new NpgsqlConnectionStringBuilder(connectionString);
        ConnectionStringValidation.ValidateHostList(builder.Host, "localhost");
        ConnectionStringValidation.ValidatePort(builder.Port, 5432);
    }

    /// <summary>PostgreSQL 会话建议锁按数据库、当前 schema 及逻辑表隔离，事务提交前持续持有。</summary>
    public Task<IAsyncDisposable> AcquireSplitTableWriteLockAsync(AdoProvider ado, string baseTableName, CancellationToken cancellationToken)
    {
        const string key = "hashtextextended(current_database() || ':' || current_schema() || ':' || @torm_lock, 0)";
        return SessionSplitTableWriteLock.AcquireAsync(ado, $"SELECT pg_advisory_lock({key})", $"SELECT pg_advisory_unlock({key})",
            [CreateParameter("@torm_lock", baseTableName)], [CreateParameter("@torm_lock", baseTableName)], static _ => true,
            DiscardSplitTableWriteSessionAsync, cancellationToken);
    }

    /// <summary>异常会话不返回池，包含禁用会话重置时可能遗留的建议锁。</summary>
    public async ValueTask DiscardSplitTableWriteSessionAsync(DbConnection connection)
    {
        NpgsqlConnection.ClearPool((NpgsqlConnection)connection);
        await connection.CloseAsync().ConfigureAwait(false);
    }

    /// <summary>数据库右引号的缓存双写文本。</summary>
    private readonly string _escapedRightQuote = "\"\"";

    /// <inheritdoc/>
    public string EscapedQuoteRight => _escapedRightQuote;

    private SqlBuilderBase? _sqlBuilder;
    private DbBindBase? _dbBind;

    /// <inheritdoc/>
    public DatabaseType DatabaseType => DatabaseType.PostgreSql;

    /// <inheritdoc/>
    public SqlBuilderBase SqlBuilder => _sqlBuilder ??= new PostgreSqlSqlBuilder(this);

    /// <inheritdoc/>
    public DbBindBase DbBind => _dbBind ??= new PostgreSqlDbBind();

    /// <inheritdoc/>
    public string ParameterPrefix => "@";

    /// <inheritdoc/>
    public string QuoteLeft => "\"";

    /// <inheritdoc/>
    public string QuoteRight => "\"";

    /// <inheritdoc/>
    public string CaseInsensitiveLikeOperator => "ILIKE";

    /// <inheritdoc/>
    public string CaseInsensitiveEqualityOperator => "ILIKE";

    /// <inheritdoc/>
    public string CaseInsensitiveInequalityOperator => "NOT ILIKE";

    /// <inheritdoc/>
    public int MaxIdentifierLength => 63;

    /// <inheritdoc/>
    public DbConnection CreateConnection(string connectionString)
    {
        return new NpgsqlConnection(connectionString);
    }

    /// <inheritdoc/>
    public DbParameter CreateParameter(string parameterName, object? parameterValue)
    {
        var param = new NpgsqlParameter(parameterName, parameterValue ?? DBNull.Value);
        // 当值为 UTC 时间时，设置参数类型为 timestamptz，避免 Npgsql 默认推断为 timestamp
        // 导致 PostgreSQL 在隐式转换时按服务器时区再次偏移
        if (parameterValue is DateTime { Kind: DateTimeKind.Utc })
        {
            param.NpgsqlDbType = NpgsqlDbType.TimestampTz;
        }
        return param;
    }

    /// <summary>派生输入关系中的空条件键没有类型推断上下文，按映射声明空参数类型，避免整数或日期键被推断成文本。</summary>
    public DbParameter CreateParameter(string parameterName, object? parameterValue, EntityColumnInfo? column)
    {
        var parameter = (NpgsqlParameter)CreateParameter(parameterName, parameterValue);
        if (column?.IsJson == true)
        {
            parameter.NpgsqlDbType = NpgsqlDbType.Jsonb;
        }
        else if (column != null && parameterValue is null or DBNull)
        {
            var type = DbBind.GetDbTypeName(column.PropertyType);
            var modifier = type.IndexOf('(');
            parameter.DataTypeName = modifier < 0 ? type : type[..modifier];
        }
        return parameter;
    }

    /// <inheritdoc/>
    public OrmQueryableProvider<T> CreateQueryable<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(AdoProvider ado) where T : class
        => new OrmQueryableProvider<T>(ado, this);

    /// <inheritdoc/>
    public InsertableProvider<T> CreateInsertable<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(AdoProvider ado, IEnumerable<T> entities) where T : class
        => new InsertableProvider<T>(ado, this, entities);

    /// <inheritdoc/>
    public SavableProvider<T> CreateSavable<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(AdoProvider ado, IEnumerable<T> entities) where T : class
        => new PostgreSqlSavableProvider<T>(ado, this, entities);

    /// <inheritdoc/>
    public DeletableProvider<T> CreateDeletable<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(AdoProvider ado, IEnumerable<T>? entities = null) where T : class
        => new DeletableProvider<T>(ado, this, entities);

    /// <inheritdoc/>
    public UpdatableProvider<T> CreateUpdatable<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(AdoProvider ado, IEnumerable<T>? entities = null) where T : class
        => new UpdatableProvider<T>(ado, this, entities);

    /// <inheritdoc/>
    public DbMaintenanceBase CreateDbMaintenance(AdoProvider ado)
        => new PostgreSqlDbMaintenance(ado, this);

    /// <inheritdoc/>
    public CodeFirstBase CreateCodeFirst(AdoProvider ado, DbMaintenanceBase dbMaintenance)
        => new PostgreSqlCodeFirst(ado, this, dbMaintenance);

    /// <inheritdoc/>
    public void AdoClean(AdoProvider ado) { }
    /// <inheritdoc/>
    public BulkCopyProvider<T> CreateBulkCopy<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(AdoProvider ado) where T : class
        => new PostgreSqlBulkCopyProvider<T>(ado, this);

    /// <summary>
    /// 异步释放资源
    /// </summary>
    /// <returns>ValueTask</returns>
    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    /// <summary>
    /// 释放资源
    /// </summary>
    public void Dispose()
    {
    }
}
