//------------------------------------------------------------------------------
//  此代码版权声明为全文件覆盖，如有原作者特别声明，会在下方手动补充
//  此代码版权（除特别声明外的代码）归作者本人Diego所有
//  源代码使用协议遵循本仓库的开源协议及附加协议
//  Gitee源代码仓库：https://gitee.com/diego2098/ThingsGateway
//  Github源代码仓库：https://github.com/kimdiego2098/ThingsGateway
//  使用文档：https://runtime.thingsgateway.cn/
//  QQ群：605534569
//------------------------------------------------------------------------------

using TUtility.StringExtension;

namespace TORM;

/// <summary>
/// 数据库维护基类
/// </summary>
public abstract class DbMaintenanceBase : IDbMaintenance
{
    /// <summary>
    /// ADO操作对象
    /// </summary>
    protected IAdo Ado { get; }
    /// <summary>
    /// 数据库提供程序
    /// </summary>
    protected IDbProvider DbProvider { get; }

    /// <summary>
    /// 构造函数
    /// </summary>
    /// <param name="ado">ADO操作对象</param>
    /// <param name="dbProvider">数据库提供程序</param>
    protected DbMaintenanceBase(IAdo ado, IDbProvider dbProvider)
    {
        Ado = ado;
        DbProvider = dbProvider;
    }

    /// <inheritdoc/>
    public abstract Task CreateDatabaseAsync(CancellationToken cancellationToken = default);

    /// <inheritdoc/>
    public abstract Task<bool> TableExistsAsync(string tableName, CancellationToken cancellationToken = default);

    /// <inheritdoc/>
    public abstract Task<List<string>> GetTableNamesAsync(CancellationToken cancellationToken = default);

    /// <inheritdoc/>
    public abstract Task<List<string>> GetTableNamesByPatternAsync(string pattern, CancellationToken cancellationToken = default);

    /// <inheritdoc/>
    public abstract Task<List<DbColumnInfo>> GetColumnInfosAsync(string tableName, CancellationToken cancellationToken = default);

    /// <inheritdoc/>
    public abstract Task CreateTableAsync(string tableName, List<DbColumnInfo> columns, CancellationToken cancellationToken = default);

    /// <inheritdoc/>
    public abstract Task AddColumnAsync(string tableName, DbColumnInfo column, CancellationToken cancellationToken = default);

    /// <inheritdoc/>
    public abstract Task<bool> DropTableAsync(string tableName, CancellationToken cancellationToken = default);

    /// <inheritdoc/>
    public virtual Task<bool> DropTableAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(CancellationToken cancellationToken = default) where T : class
    {
        return DropTableAsync(typeof(T), cancellationToken);
    }

    /// <inheritdoc/>
    public virtual Task<bool> DropTableAsync([DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] Type entityType, CancellationToken cancellationToken = default)
    {
        var entityInfo = EntityInfo.GetEntityInfo(entityType);
        return DropTableAsync(entityInfo.TableName, cancellationToken);
    }

    /// <inheritdoc/>
    public abstract Task<bool> TruncateTableAsync(string tableName, CancellationToken cancellationToken = default);

    /// <inheritdoc/>
    public virtual Task<bool> TruncateTableAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(string asName = default, CancellationToken cancellationToken = default) where T : class
    {
        var entityInfo = EntityInfo.GetEntityInfo<T>();
        if (!asName.IsNullOrEmpty())
        {
            entityInfo = entityInfo.WithTableName(asName);
        }
        return TruncateTableAsync(entityInfo.TableName, cancellationToken);
    }

    /// <inheritdoc/>
    public virtual Task<bool> TruncateTableAsync(string tableName, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] Type entityType, CancellationToken cancellationToken = default)
    {
        var entityInfo = EntityInfo.GetEntityInfo(entityType).WithTableName(tableName);
        return TruncateTableAsync(entityInfo.TableName, cancellationToken);
    }

    /// <inheritdoc/>
    public virtual async Task<int> TruncateSplitTablesAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(DateTime startTime, DateTime endTime, string asName, SplitTableType? splitTableType = null, CancellationToken cancellationToken = default) where T : class
    {
        var entityInfo = EntityInfo.GetEntityInfo<T>().WithTableName(asName);
        var splitType = splitTableType ?? entityInfo.SplitType;
        if (splitType == SplitTableType.None)
        {
            await TruncateTableAsync(entityInfo.TableName, cancellationToken).ConfigureAwait(false);
            return 1;
        }

        var splitService = Ado.ConnectionConfig.SplitTableService ?? new DefaultSplitTableService(splitType);
        var tableNames = await GetSplitTableNamesAsync(entityInfo, splitService, startTime, endTime, cancellationToken).ConfigureAwait(false);

        int truncatedCount = 0;
        foreach (var tableName in tableNames)
        {
            try
            {
                await TruncateTableAsync(tableName, cancellationToken).ConfigureAwait(false);
                truncatedCount++;
            }
            catch (OperationCanceledException) { throw; }
            catch { }
        }

        return truncatedCount;
    }

    /// <inheritdoc/>
    public virtual async Task<int> DropSplitTablesAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(DateTime startTime, DateTime endTime, string asName, SplitTableType? splitTableType = null, CancellationToken cancellationToken = default) where T : class
    {
        var entityInfo = EntityInfo.GetEntityInfo<T>().WithTableName(asName);
        var splitType = splitTableType ?? entityInfo.SplitType;
        if (splitType == SplitTableType.None)
        {
            await DropTableAsync(entityInfo.TableName, cancellationToken).ConfigureAwait(false);
            return 1;
        }

        var splitService = Ado.ConnectionConfig.SplitTableService ?? new DefaultSplitTableService(splitType);
        var tableNames = await GetSplitTableNamesAsync(entityInfo, splitService, startTime, endTime, cancellationToken).ConfigureAwait(false);

        int droppedCount = 0;
        foreach (var tableName in tableNames)
        {
            try
            {
                await DropTableAsync(tableName, cancellationToken).ConfigureAwait(false);
                droppedCount++;
            }
            catch (OperationCanceledException) { throw; }
            catch { }
        }

        return droppedCount;
    }

    private Task<IReadOnlyList<string>> GetSplitTableNamesAsync(EntityInfo entityInfo, ISplitTableService splitService, DateTime startTime, DateTime endTime, CancellationToken cancellationToken)
    {
        if (startTime == DateTime.MinValue)
        {
            return SplitTableResolver.GetExistingTablesByEndTimeAsync(entityInfo.TableName, splitService, endTime, Ado, cancellationToken);
        }

        return Task.FromResult(SplitTableHelper.GetTableNames(entityInfo, startTime, endTime, splitService));
    }

    private static IDbMaintenance? CreateDbMaintenance(IAdo ado)
    {
        var dbProvider = DbProviderFactory.Create(ado.ConnectionConfig.DatabaseType);
        return dbProvider.CreateDbMaintenance(ado);
    }

    /// <inheritdoc/>
    public abstract Task CreateIndexAsync(string tableName, string indexName, IReadOnlyList<string> columns, bool isUnique = false, IReadOnlyList<OrderByType>? orderByTypes = null, CancellationToken cancellationToken = default);

    /// <inheritdoc/>
    public abstract Task<bool> IndexExistsAsync(string tableName, string indexName, string? schema = null, CancellationToken cancellationToken = default);

    /// <inheritdoc/>
    public virtual Task<bool> DropIndexAsync(string tableName, string indexName, CancellationToken cancellationToken = default)
    {
        throw new NotSupportedException($"Database maintenance does not support dropping index {indexName}.");
    }

    /// <inheritdoc/>
    public abstract Task<List<DbIndexInfo>> GetIndexInfosAsync(string tableName, CancellationToken cancellationToken = default);
}
