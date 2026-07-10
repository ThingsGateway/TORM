//------------------------------------------------------------------------------
//  此代码版权声明为全文件覆盖，如有原作者特别声明，会在下方手动补充
//  此代码版权（除特别声明外的代码）归作者本人Diego所有
//  源代码使用协议遵循本仓库的开源协议及附加协议
//  Gitee源代码仓库：https://gitee.com/diego2098/ThingsGateway
//  Github源代码仓库：https://github.com/kimdiego2098/ThingsGateway
//  使用文档：https://thingsgateway.cn/
//  QQ群：605534569
//------------------------------------------------------------------------------

using Microsoft.Data.Sqlite;
using System.Data.Common;

namespace TORM;

/// <summary>
/// Sqlite数据库提供程序
/// </summary>
public sealed class SqliteProvider : IDbProvider
{
    private ISqlBuilder? _sqlBuilder;
    private IDbBind? _dbBind;

    /// <inheritdoc/>
    public DatabaseType DatabaseType => DatabaseType.Sqlite;

    /// <inheritdoc/>
    public ISqlBuilder SqlBuilder => _sqlBuilder ??= new SqliteSqlBuilder(this);

    /// <inheritdoc/>
    public IDbBind DbBind => _dbBind ??= new SqliteDbBind();

    /// <inheritdoc/>
    public string ParameterPrefix => "@";

    /// <inheritdoc/>
    public string QuoteLeft => "\"";

    /// <inheritdoc/>
    public string QuoteRight => "\"";

    /// <inheritdoc/>
    public DbConnection CreateConnection(string connectionString)
    {
        return new SqliteConnection(SqliteDbMaintenance.CleanConnectionString(connectionString));
    }

    /// <inheritdoc/>
    public DbParameter CreateParameter(string parameterName, object? parameterValue)
    {
        return new SqliteParameter(parameterName, parameterValue ?? DBNull.Value);
    }

    /// <inheritdoc/>
    public IOrmQueryable<T> CreateQueryable<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(IAdo ado) where T : class
        => new SqliteQueryableProvider<T>(ado, this);

    /// <inheritdoc/>
    public IInsertable<T> CreateInsertable<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(IAdo ado, IEnumerable<T> entities) where T : class
        => new SqliteInsertableProvider<T>(ado, this, entities);

    /// <inheritdoc/>
    public ISavable<T> CreateSavable<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(IAdo ado, IEnumerable<T> entities) where T : class
        => new SqliteSavableProvider<T>(ado, this, entities);

    /// <inheritdoc/>
    public IDeletable<T> CreateDeletable<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(IAdo ado, IEnumerable<T>? entities = null) where T : class
        => new SqliteDeletableProvider<T>(ado, this, entities);

    /// <inheritdoc/>
    public IUpdatable<T> CreateUpdatable<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(IAdo ado, IEnumerable<T>? entities = null) where T : class
        => new SqliteUpdatableProvider<T>(ado, this, entities);

    /// <inheritdoc/>
    public IDbMaintenance CreateDbMaintenance(IAdo ado)
        => new SqliteDbMaintenance(ado, this);

    /// <inheritdoc/>
    public ICodeFirst CreateCodeFirst(IAdo ado, IDbMaintenance dbMaintenance)
        => new SqliteCodeFirst(ado, this, dbMaintenance);

    /// <inheritdoc/>
    public void AdoClean(IAdo ado)
    {
        try
        {
            if (ado.DbConnection is SqliteConnection sqliteConnection)
                Microsoft.Data.Sqlite.SqliteConnection.ClearPool(sqliteConnection);
        }
        catch
        {

        }
    }

    /// <inheritdoc/>
    public IBulkCopy<T> CreateBulkCopy<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(IAdo ado) where T : class
        => new SqliteBulkCopyProvider<T>(ado, this);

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
