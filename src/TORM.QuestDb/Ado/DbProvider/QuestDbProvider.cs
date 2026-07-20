//------------------------------------------------------------------------------
//  此代码版权声明为全文件覆盖，如有原作者特别声明，会在下方手动补充
//  此代码版权（除特别声明外的代码）归作者本人Diego所有
//  源代码使用协议遵循本仓库的开源协议及附加协议
//  Gitee源代码仓库：https://gitee.com/diego2098/ThingsGateway
//  Github源代码仓库：https://github.com/kimdiego2098/ThingsGateway
//  使用文档：https://runtime.thingsgateway.cn/
//  QQ群：605534569
//------------------------------------------------------------------------------

using System.Data.Common;

namespace TORM;

/// <summary>
/// QuestDB数据库提供程序（仅支持BulkCopy和CodeFirst）
/// </summary>
public sealed class QuestDbProvider : IDbProvider
{
    private IDbBind? _dbBind;

    /// <inheritdoc/>
    public DatabaseType DatabaseType => DatabaseType.QuestDb;

    /// <inheritdoc/>
    public ISqlBuilder SqlBuilder => throw new NotSupportedException("QuestDB only supports BulkCopy and CodeFirst operations");

    /// <inheritdoc/>
    public IDbBind DbBind => _dbBind ??= new QuestDbDbBind();

    /// <inheritdoc/>
    public string ParameterPrefix => "$";

    /// <inheritdoc/>
    public string QuoteLeft => "\"";

    /// <inheritdoc/>
    public string QuoteRight => "\"";

    /// <inheritdoc/>
    public DbConnection CreateConnection(string connectionString)
    {
        throw new NotSupportedException("QuestDB only supports BulkCopy and CodeFirst operations, traditional ADO.NET connection is not supported");
    }

    /// <inheritdoc/>
    public DbParameter CreateParameter(string parameterName, object? parameterValue)
    {
        throw new NotSupportedException("QuestDB only supports BulkCopy and CodeFirst operations, parameterized queries are not supported");
    }

    /// <inheritdoc/>
    public IBulkCopy<T> CreateBulkCopy<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(IAdo ado) where T : class
    {
        return new QuestDbBulkCopyProvider<T>(ado, this);
    }

    /// <inheritdoc/>
    public IDbMaintenance? CreateDbMaintenance(IAdo ado)
    {
        return null;
    }

    /// <inheritdoc/>
    public ICodeFirst? CreateCodeFirst(IAdo ado, IDbMaintenance dbMaintenance)
    {
        return new QuestDbCodeFirst(ado.ConnectionConfig.ConnectionString);
    }

    /// <inheritdoc/>
    public void AdoClean(IAdo ado) { }
    /// <inheritdoc/>
    public IInsertable<T> CreateInsertable<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(IAdo ado, IEnumerable<T>? entities) where T : class
    {
        throw new NotSupportedException("QuestDB only supports BulkCopy and CodeFirst operations, traditional ADO.NET connection is not supported");
    }

    /// <inheritdoc/>
    public IUpdatable<T> CreateUpdatable<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(IAdo ado, IEnumerable<T>? entities = null) where T : class
    {
        throw new NotSupportedException("QuestDB only supports BulkCopy and CodeFirst operations, traditional ADO.NET connection is not supported");
    }

    /// <inheritdoc/>
    public ISavable<T> CreateSavable<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(IAdo ado, IEnumerable<T> entities) where T : class
    {
        throw new NotSupportedException("QuestDB only supports BulkCopy and CodeFirst operations, traditional ADO.NET connection is not supported");
    }

    /// <inheritdoc/>
    public IDeletable<T> CreateDeletable<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(IAdo ado, IEnumerable<T>? entities = null) where T : class
    {
        throw new NotSupportedException("QuestDB only supports BulkCopy and CodeFirst operations, traditional ADO.NET connection is not supported");
    }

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
