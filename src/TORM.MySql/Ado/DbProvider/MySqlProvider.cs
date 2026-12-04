

using MySqlConnector;

using System.Data.Common;

namespace TORM;

/// <summary>
/// MySql数据库提供程序
/// </summary>
public sealed class MySqlProvider : IDbProvider
{
    /// <inheritdoc/>
    public string WithDatabase(string connectionString, string databaseName) => new MySqlConnectionStringBuilder(connectionString) { Database = databaseName }.ConnectionString;

    /// <summary>校验 MySQL 或 MariaDB 的主机列表和端口。</summary>
    public void ValidateConnectionString(string connectionString)
    {
        var builder = new MySqlConnectionStringBuilder(connectionString);
        ConnectionStringValidation.ValidateHostList(builder.Server, "localhost");
        ConnectionStringValidation.ValidatePort(checked((int)builder.Port), 3306);
    }

    /// <summary>数据库右引号的缓存双写文本。</summary>
    private readonly string _escapedRightQuote = "``";

    /// <inheritdoc/>
    public string EscapedQuoteRight => _escapedRightQuote;

    private SqlBuilderBase? _sqlBuilder;
    private DbBindBase? _dbBind;

    /// <inheritdoc/>
    public DatabaseType DatabaseType => DatabaseType.MySql;

    /// <inheritdoc/>
    public SqlBuilderBase SqlBuilder => _sqlBuilder ??= new MySqlSqlBuilder(this);

    /// <inheritdoc/>
    public DbBindBase DbBind => _dbBind ??= new MySqlDbBind();

    /// <inheritdoc/>
    public string ParameterPrefix => "@";

    /// <inheritdoc/>
    public string QuoteLeft => "`";

    /// <inheritdoc/>
    public string QuoteRight => "`";

    /// <inheritdoc/>
    public int MaxIdentifierLength => 64;

    /// <summary>不同服务器的大小写配置可不同，锁采用保守归一，至多串行化两个本可独立的表。</summary>
    public string GetSplitTableWriteLockKey(string baseTableName) => baseTableName.ToUpperInvariant();

    /// <summary>MySQL 会话锁覆盖 DDL 和数据事务，资源名包含实际数据库，进程退出后由服务器释放。</summary>
    public Task<IAsyncDisposable> AcquireSplitTableWriteLockAsync(AdoProvider ado, string baseTableName, CancellationToken cancellationToken)
    {
        const string name = "SHA2(CONCAT(DATABASE(), ':', @torm_lock), 256)";
        return SessionSplitTableWriteLock.AcquireAsync(ado, $"SELECT GET_LOCK({name}, @torm_timeout)", $"SELECT RELEASE_LOCK({name})",
            [CreateParameter("@torm_lock", baseTableName.ToUpperInvariant()), CreateParameter("@torm_timeout", ado.ConnectionConfig.CommandTimeout == 0 ? 31536000 : ado.ConnectionConfig.CommandTimeout)],
            [CreateParameter("@torm_lock", baseTableName.ToUpperInvariant())], static value => value != null && value != DBNull.Value && Convert.ToInt32(value) == 1,
            DiscardSplitTableWriteSessionAsync, cancellationToken);
    }

    /// <summary>取得锁被取消或解锁失败时淘汰所属池，覆盖关闭连接时不重置会话的配置。</summary>
    public async ValueTask DiscardSplitTableWriteSessionAsync(DbConnection connection)
    {
        await MySqlConnection.ClearPoolAsync((MySqlConnection)connection).ConfigureAwait(false);
        await connection.CloseAsync().ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public DbConnection CreateConnection(string connectionString)
    {
        return new MySqlConnection(connectionString);
    }

    /// <inheritdoc/>
    public DbParameter CreateParameter(string parameterName, object? parameterValue)
    {
        return new MySqlParameter(parameterName, parameterValue);
    }

    /// <inheritdoc/>
    public OrmQueryableProvider<T> CreateQueryable<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(AdoProvider ado) where T : class
        => new MySqlQueryableProvider<T>(ado, this);

    /// <inheritdoc/>
    public InsertableProvider<T> CreateInsertable<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(AdoProvider ado, IEnumerable<T> entities) where T : class
        => new MySqlInsertableProvider<T>(ado, this, entities);

    /// <inheritdoc/>
    public SavableProvider<T> CreateSavable<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(AdoProvider ado, IEnumerable<T> entities) where T : class
        => new MySqlSavableProvider<T>(ado, this, entities);

    /// <inheritdoc/>
    public DeletableProvider<T> CreateDeletable<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(AdoProvider ado, IEnumerable<T>? entities = null) where T : class
        => new MySqlDeletableProvider<T>(ado, this, entities);

    /// <inheritdoc/>
    public UpdatableProvider<T> CreateUpdatable<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(AdoProvider ado, IEnumerable<T>? entities = null) where T : class
        => new MySqlUpdatableProvider<T>(ado, this, entities);

    /// <inheritdoc/>
    public DbMaintenanceBase CreateDbMaintenance(AdoProvider ado)
        => new MySqlDbMaintenance(ado, this);

    /// <inheritdoc/>
    public void AdoClean(AdoProvider ado) { }

    /// <inheritdoc/>
    public CodeFirstBase CreateCodeFirst(AdoProvider ado, DbMaintenanceBase dbMaintenance)
        => new MySqlCodeFirst(ado, this, dbMaintenance);

    /// <inheritdoc/>
    public BulkCopyProvider<T> CreateBulkCopy<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(AdoProvider ado) where T : class
        => new MySqlBulkCopyProvider<T>(ado, this);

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
