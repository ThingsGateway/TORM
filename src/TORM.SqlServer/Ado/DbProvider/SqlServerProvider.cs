//------------------------------------------------------------------------------
//  此代码版权声明为全文件覆盖，如有原作者特别声明，会在下方手动补充
//  此代码版权（除特别声明外的代码）归作者本人Diego所有
//  源代码使用协议遵循本仓库的开源协议及附加协议
//  Gitee源代码仓库：https://gitee.com/diego2098/ThingsGateway
//  Github源代码仓库：https://github.com/kimdiego2098/ThingsGateway
//  使用文档：https://runtime.thingsgateway.cn/
//  QQ群：605534569
//------------------------------------------------------------------------------

using Microsoft.Data.SqlClient;

using System.Data.Common;

namespace TORM;

/// <summary>
/// SqlServer数据库提供程序
/// </summary>
public sealed class SqlServerProvider : IDbProvider
{
    /// <summary>数据库右引号的缓存双写文本。</summary>
    private readonly string _escapedRightQuote = "]]";

    /// <inheritdoc/>
    public string EscapedQuoteRight => _escapedRightQuote;

    private ISqlBuilder? _sqlBuilder;
    private IDbBind? _dbBind;

    /// <inheritdoc/>
    public DatabaseType DatabaseType => DatabaseType.SqlServer;

    /// <inheritdoc/>
    public ISqlBuilder SqlBuilder => _sqlBuilder ??= new SqlServerSqlBuilder(this);

    /// <inheritdoc/>
    public IDbBind DbBind => _dbBind ??= new SqlServerDbBind();

    /// <inheritdoc/>
    public string ParameterPrefix => "@";

    /// <inheritdoc/>
    public string QuoteLeft => "[";

    /// <inheritdoc/>
    public string QuoteRight => "]";

    /// <inheritdoc/>
    public int MaxIdentifierLength => 128;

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

    /// <inheritdoc/>
    public IOrmQueryable<T> CreateQueryable<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(IAdo ado) where T : class
        => new SqlServerQueryableProvider<T>(ado, this);

    /// <inheritdoc/>
    public IInsertable<T> CreateInsertable<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(IAdo ado, IEnumerable<T> entities) where T : class
        => new SqlServerInsertableProvider<T>(ado, this, entities);

    /// <inheritdoc/>
    public ISavable<T> CreateSavable<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(IAdo ado, IEnumerable<T> entities) where T : class
        => new SqlServerSavableProvider<T>(ado, this, entities);

    /// <inheritdoc/>
    public IDeletable<T> CreateDeletable<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(IAdo ado, IEnumerable<T>? entities = null) where T : class
        => new SqlServerDeletableProvider<T>(ado, this, entities);

    /// <inheritdoc/>
    public IUpdatable<T> CreateUpdatable<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(IAdo ado, IEnumerable<T>? entities = null) where T : class
        => new SqlServerUpdatableProvider<T>(ado, this, entities);

    /// <inheritdoc/>
    public IDbMaintenance CreateDbMaintenance(IAdo ado)
        => new SqlServerDbMaintenance(ado, this);

    /// <inheritdoc/>
    public ICodeFirst CreateCodeFirst(IAdo ado, IDbMaintenance dbMaintenance)
        => new SqlServerCodeFirst(ado, this, dbMaintenance);

    /// <inheritdoc/>
    public void AdoClean(IAdo ado) { }
    /// <inheritdoc/>
    public IBulkCopy<T> CreateBulkCopy<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(IAdo ado) where T : class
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
