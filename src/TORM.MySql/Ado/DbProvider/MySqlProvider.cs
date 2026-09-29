

using MySqlConnector;

using System.Data.Common;

namespace TORM;

/// <summary>
/// MySql数据库提供程序
/// </summary>
public sealed class MySqlProvider : IDbProvider
{
    /// <summary>数据库右引号的缓存双写文本。</summary>
    private readonly string _escapedRightQuote = "``";

    /// <inheritdoc/>
    public string EscapedQuoteRight => _escapedRightQuote;

    private ISqlBuilder? _sqlBuilder;
    private IDbBind? _dbBind;

    /// <inheritdoc/>
    public DatabaseType DatabaseType => DatabaseType.MySql;

    /// <inheritdoc/>
    public ISqlBuilder SqlBuilder => _sqlBuilder ??= new MySqlSqlBuilder(this);

    /// <inheritdoc/>
    public IDbBind DbBind => _dbBind ??= new MySqlDbBind();

    /// <inheritdoc/>
    public string ParameterPrefix => "@";

    /// <inheritdoc/>
    public string QuoteLeft => "`";

    /// <inheritdoc/>
    public string QuoteRight => "`";

    /// <inheritdoc/>
    public int MaxIdentifierLength => 64;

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
    public IOrmQueryable<T> CreateQueryable<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(IAdo ado) where T : class
        => new MySqlQueryableProvider<T>(ado, this);

    /// <inheritdoc/>
    public IInsertable<T> CreateInsertable<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(IAdo ado, IEnumerable<T> entities) where T : class
        => new MySqlInsertableProvider<T>(ado, this, entities);

    /// <inheritdoc/>
    public ISavable<T> CreateSavable<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(IAdo ado, IEnumerable<T> entities) where T : class
        => new MySqlSavableProvider<T>(ado, this, entities);

    /// <inheritdoc/>
    public IDeletable<T> CreateDeletable<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(IAdo ado, IEnumerable<T>? entities = null) where T : class
        => new MySqlDeletableProvider<T>(ado, this, entities);

    /// <inheritdoc/>
    public IUpdatable<T> CreateUpdatable<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(IAdo ado, IEnumerable<T>? entities = null) where T : class
        => new MySqlUpdatableProvider<T>(ado, this, entities);

    /// <inheritdoc/>
    public IDbMaintenance CreateDbMaintenance(IAdo ado)
        => new MySqlDbMaintenance(ado, this);

    /// <inheritdoc/>
    public void AdoClean(IAdo ado) { }

    /// <inheritdoc/>
    public ICodeFirst CreateCodeFirst(IAdo ado, IDbMaintenance dbMaintenance)
        => new MySqlCodeFirst(ado, this, dbMaintenance);

    /// <inheritdoc/>
    public IBulkCopy<T> CreateBulkCopy<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(IAdo ado) where T : class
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
