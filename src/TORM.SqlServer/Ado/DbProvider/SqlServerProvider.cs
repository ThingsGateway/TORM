using System.Globalization;


using Microsoft.Data.SqlClient;

using System.Data.Common;

namespace TORM;

/// <summary>
/// SqlServer数据库提供程序
/// </summary>
public sealed class SqlServerProvider : IDbProvider
{
    /// <inheritdoc/>
    public string WithDatabase(string connectionString, string databaseName) => new SqlConnectionStringBuilder(connectionString) { InitialCatalog = databaseName }.ConnectionString;

    /// <summary>校验 SQL Server 数据源中的主机、实例和显式端口。</summary>
    public void ValidateConnectionString(string connectionString)
    {
        var builder = new SqlConnectionStringBuilder(connectionString);
        var dataSource = builder.DataSource?.Trim();
        if (string.IsNullOrWhiteSpace(dataSource))
            throw new FormatException("SQL Server data source is required.");
        if (dataSource.StartsWith("tcp:", StringComparison.OrdinalIgnoreCase))
            dataSource = dataSource[4..];
        if (dataSource.StartsWith("np:", StringComparison.OrdinalIgnoreCase) || dataSource.StartsWith("lpc:", StringComparison.OrdinalIgnoreCase))
            throw new FormatException("SQL Server named pipes are not supported.");
        var comma = dataSource.LastIndexOf(',');
        if (comma > 0)
        {
            if (!int.TryParse(dataSource[(comma + 1)..], NumberStyles.Integer, CultureInfo.InvariantCulture, out var port))
                throw new FormatException("SQL Server port is invalid.");
            ConnectionStringValidation.ValidateHost(dataSource[..comma], "localhost");
            ConnectionStringValidation.ValidatePort(port, 1433);
            return;
        }
        var instance = dataSource.IndexOf('\\');
        ConnectionStringValidation.ValidateHost(instance > 0 ? dataSource[..instance] : dataSource, "localhost");
    }

    /// <summary>数据库右引号的缓存双写文本。</summary>
    private readonly string _escapedRightQuote = "]]";

    /// <inheritdoc/>
    public string EscapedQuoteRight => _escapedRightQuote;

    private SqlBuilderBase? _sqlBuilder;
    private DbBindBase? _dbBind;

    /// <inheritdoc/>
    public DatabaseType DatabaseType => DatabaseType.SqlServer;

    /// <inheritdoc/>
    public SqlBuilderBase SqlBuilder => _sqlBuilder ??= new SqlServerSqlBuilder(this);

    /// <inheritdoc/>
    public DbBindBase DbBind => _dbBind ??= new SqlServerDbBind();

    /// <inheritdoc/>
    public string ParameterPrefix => "@";

    /// <inheritdoc/>
    public string QuoteLeft => "[";

    /// <inheritdoc/>
    public string QuoteRight => "]";

    /// <inheritdoc/>
    public int MaxIdentifierLength => 128;

    /// <inheritdoc/>
    public int MaxParametersPerCommand => 2000;

    /// <summary>重入键与应用锁使用相同的保守大小写归一规则。</summary>
    public string GetSplitTableWriteLockKey(string baseTableName) => baseTableName.ToUpperInvariant();

    /// <summary>应用锁归当前数据库会话所有，名称按不区分大小写的逻辑身份归一并包含默认 schema。</summary>
    public Task<IAsyncDisposable> AcquireSplitTableWriteLockAsync(AdoProvider ado, string baseTableName, CancellationToken cancellationToken)
    {
        var resource = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(baseTableName.ToUpperInvariant())));
        const string name = "DECLARE @torm_name nvarchar(255)=CONCAT('TORM:',SCHEMA_NAME(),':',@torm_lock); DECLARE @torm_result int; ";
        return SessionSplitTableWriteLock.AcquireAsync(ado,
            name + "EXEC @torm_result=sys.sp_getapplock @Resource=@torm_name,@LockMode='Exclusive',@LockOwner='Session',@LockTimeout=@torm_timeout; SELECT @torm_result;",
            name + "EXEC @torm_result=sys.sp_releaseapplock @Resource=@torm_name,@LockOwner='Session'; SELECT @torm_result;",
            [CreateParameter("@torm_lock", resource), CreateParameter("@torm_timeout", ado.ConnectionConfig.CommandTimeout == 0 ? -1 : checked(ado.ConnectionConfig.CommandTimeout * 1000))],
            [CreateParameter("@torm_lock", resource)], static value => value != null && value != DBNull.Value && Convert.ToInt32(value) >= 0,
            DiscardSplitTableWriteSessionAsync, cancellationToken);
    }

    /// <summary>异常应用锁会话必须物理退出，不能依赖下一次取池时才进行的会话重置。</summary>
    public async ValueTask DiscardSplitTableWriteSessionAsync(DbConnection connection)
    {
        SqlConnection.ClearPool((SqlConnection)connection);
        await connection.CloseAsync().ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public DbConnection CreateConnection(string connectionString)
    {
        return new SqlConnection(connectionString);
    }

    /// <inheritdoc/>
    public DbParameter CreateParameter(string parameterName, object? parameterValue)
    {
        return new SqlParameter(parameterName, parameterValue ?? DBNull.Value);
    }

    /// <summary>二进制列显式使用可变二进制参数，空值和空数组也保留与目标列相同的数据库类型。</summary>
    public DbParameter CreateParameter(string parameterName, object? parameterValue, EntityColumnInfo? column)
    {
        var parameter = new SqlParameter(parameterName, parameterValue ?? DBNull.Value);
        if (column is { IsJson: false } && column.PropertyType == typeof(byte[]))
        {
            parameter.SqlDbType = System.Data.SqlDbType.VarBinary;
            parameter.Size = column.Length > 0 ? column.Length : -1;
        }
        return parameter;
    }

    /// <inheritdoc/>
    public OrmQueryableProvider<T> CreateQueryable<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(AdoProvider ado) where T : class
        => new SqlServerQueryableProvider<T>(ado, this);

    /// <inheritdoc/>
    public InsertableProvider<T> CreateInsertable<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(AdoProvider ado, IEnumerable<T> entities) where T : class
        => new SqlServerInsertableProvider<T>(ado, this, entities);

    /// <inheritdoc/>
    public SavableProvider<T> CreateSavable<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(AdoProvider ado, IEnumerable<T> entities) where T : class
        => new SqlServerSavableProvider<T>(ado, this, entities);

    /// <inheritdoc/>
    public DeletableProvider<T> CreateDeletable<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(AdoProvider ado, IEnumerable<T>? entities = null) where T : class
        => new SqlServerDeletableProvider<T>(ado, this, entities);

    /// <inheritdoc/>
    public UpdatableProvider<T> CreateUpdatable<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(AdoProvider ado, IEnumerable<T>? entities = null) where T : class
        => new SqlServerUpdatableProvider<T>(ado, this, entities);

    /// <inheritdoc/>
    public DbMaintenanceBase CreateDbMaintenance(AdoProvider ado)
        => new SqlServerDbMaintenance(ado, this);

    /// <inheritdoc/>
    public CodeFirstBase CreateCodeFirst(AdoProvider ado, DbMaintenanceBase dbMaintenance)
        => new SqlServerCodeFirst(ado, this, dbMaintenance);

    /// <inheritdoc/>
    public void AdoClean(AdoProvider ado) { }
    /// <inheritdoc/>
    public BulkCopyProvider<T> CreateBulkCopy<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(AdoProvider ado) where T : class
        => new SqlServerBulkCopyProvider<T>(ado, this);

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
