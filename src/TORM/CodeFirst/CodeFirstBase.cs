

namespace TORM;

/// <summary>
/// CodeFirst基类，从实体自动创建/更新数据库表结构
/// </summary>
public class CodeFirstBase
{
    /// <summary>
    /// ADO操作对象
    /// </summary>
    protected AdoProvider Ado { get; }
    /// <summary>
    /// 数据库提供程序
    /// </summary>
    protected IDbProvider DbProvider { get; }
    /// <summary>
    /// 数据库维护对象
    /// </summary>
    protected DbMaintenanceBase DbMaintenance { get; }

    /// <summary>
    /// 自定义表名覆盖（用于分表场景）
    /// </summary>
    protected string? _tableNameOverride;
    /// <summary>数据库准备结果归属当前连接配置，切换数据库后不得复用此前状态。</summary>
    private string? _preparedConnectionString;

    /// <summary>实现库可据此决定是否还需执行连接级准备。</summary>
    protected bool IsDatabasePrepared => _preparedConnectionString == Ado.ConnectionConfig.ConnectionString;

    /// <summary>
    /// 构造函数
    /// </summary>
    /// <param name="ado">ADO操作对象</param>
    /// <param name="dbProvider">数据库提供程序</param>
    /// <param name="dbMaintenance">数据库维护对象</param>
    protected CodeFirstBase(AdoProvider ado, IDbProvider dbProvider, DbMaintenanceBase dbMaintenance)
    {
        Ado = ado;
        DbProvider = dbProvider;
        DbMaintenance = dbMaintenance;
    }

    /// <summary>指定自定义表名，用于分表或动态表名的结构维护。</summary>
    /// <param name="tableName">自定义表名。</param>
    /// <returns>保存表名覆盖的当前实例。</returns>
    public virtual CodeFirstBase As(string tableName)
    {
        _tableNameOverride = tableName;
        return this;
    }

    /// <summary>初始化数据库，不存在时创建，并记录当前连接配置的准备结果。</summary>
    public virtual async Task InitDatabaseAsync(CancellationToken cancellationToken = default)
    {
        await DbMaintenance.CreateDatabaseAsync(cancellationToken).ConfigureAwait(false);
        _preparedConnectionString = Ado.ConnectionConfig.ConnectionString;
    }

    /// <summary>按实体类型初始化表结构，不存在时创建，存在时检查列和索引。</summary>
    public virtual Task InitTableAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(CancellationToken cancellationToken = default) where T : class
    {
        return InitTableAsync(typeof(T), cancellationToken);
    }

    /// <summary>
    /// 根据类型初始化表结构，不存在时创建，存在时检查列和索引
    /// </summary>
    /// <param name="type">实体类型</param>
    /// <param name="cancellationToken">取消令牌</param>
    public virtual async Task InitTableAsync([DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] Type type, CancellationToken cancellationToken = default)
    {
        var entityInfo = EntityInfo.GetEntityInfo(type);
        var tableName = _tableNameOverride ?? entityInfo.TableName;
        await InitTableAsync(tableName, entityInfo, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>使用指定物理表名初始化实体结构，显式调用始终执行完整结构检查。</summary>
    public virtual async Task InitTableAsync(string tableName, EntityInfo entityInfo, CancellationToken cancellationToken = default)
    {
        SplitTableRuntime.Get(Ado).InvalidateTable(tableName, false);
        entityInfo = entityInfo.WithTableName(tableName);
        await InitDatabaseAsync(cancellationToken).ConfigureAwait(false);
        await SynchronizeTableAsync(tableName, entityInfo, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>自动写入只保证当前模型在物理表上已初始化；热写入不重复建库或读取列与索引，失败和事务回滚不会发布成功状态。</summary>
    public virtual async Task EnsureTableAsync(string tableName, EntityInfo entityInfo, CancellationToken cancellationToken = default)
    {
        var runtime = SplitTableRuntime.Get(Ado);
        var key = (entityInfo.EntityType, tableName);
        await PrepareAutomaticTableAsync(runtime.InitializedTables.ContainsKey(key), cancellationToken).ConfigureAwait(false);
        if (runtime.InitializedTables.ContainsKey(key))
            return;
        await runtime.InitializationLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (runtime.InitializedTables.ContainsKey(key))
                return;
            await SynchronizeTableAsync(tableName, entityInfo.WithTableName(tableName), cancellationToken).ConfigureAwait(false);
            if (Ado.Transaction == null)
                runtime.InitializedTables[key] = 0;
            else
                Ado.EnlistTransactionCompletion(outcome =>
                {
                    if (outcome.Committed)
                        runtime.InitializedTables[key] = 0;
                    runtime.InvalidateCatalog();
                });
            runtime.InvalidateCatalog();
        }
        finally { runtime.InitializationLock.Release(); }
    }

    /// <summary>显式同步和首次自动初始化复用同一套列与索引检查，不隐式执行建库。</summary>
    private async Task SynchronizeTableAsync(string tableName, EntityInfo entityInfo, CancellationToken cancellationToken)
    {
        if (!await DbMaintenance.TableExistsAsync(tableName, cancellationToken).ConfigureAwait(false))
        {
            EnsureSchemaChangeAllowed();
            var dbColumns = BuildDbColumns(entityInfo);
            await DbMaintenance.CreateTableAsync(tableName, dbColumns, cancellationToken).ConfigureAwait(false);
        }
        else
        {
            var existingColumns = await DbMaintenance.GetColumnInfosAsync(tableName, cancellationToken).ConfigureAwait(false);
            var existingColumnNames = new HashSet<string>(existingColumns.Select(c => c.ColumnName), StringComparer.OrdinalIgnoreCase);

            foreach (var col in entityInfo.Columns)
            {
                if (!existingColumnNames.Contains(col.ColumnName))
                {
                    EnsureSchemaChangeAllowed();
                    var dbCol = BuildDbColumn(col);
                    await DbMaintenance.AddColumnAsync(tableName, dbCol, cancellationToken).ConfigureAwait(false);
                }
            }
        }

        await CreateIndexesAsync(tableName, entityInfo, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// 创建实体定义的索引
    /// </summary>
    protected virtual async Task CreateIndexesAsync(string tableName, EntityInfo entityInfo, CancellationToken cancellationToken = default)
    {
        if (entityInfo.Indexes.Count == 0)
            return;
        var existingIndexes = await DbMaintenance.GetIndexInfosAsync(tableName, cancellationToken).ConfigureAwait(false);
        foreach (var index in entityInfo.Indexes)
        {
            var existing = existingIndexes.FirstOrDefault(item => string.Equals(item.IndexName, index.Name, StringComparison.OrdinalIgnoreCase));
            if (existing == null)
            {
                EnsureSchemaChangeAllowed();
                await DbMaintenance.CreateIndexAsync(tableName, index.Name, index.Columns, index.IsUnique, index.OrderByTypes, cancellationToken).ConfigureAwait(false);
            }
            else if (!IsIndexDefinitionEqual(existing, index))
            {
                EnsureSchemaChangeAllowed();
                await DbMaintenance.DropIndexAsync(tableName, index.Name, cancellationToken).ConfigureAwait(false);
                await DbMaintenance.CreateIndexAsync(tableName, index.Name, index.Columns, index.IsUnique, index.OrderByTypes, cancellationToken).ConfigureAwait(false);
            }
        }
    }

    /// <summary>已知物理表或现有事务无需重复管理连接准备，连接专属初始化由实现库重写。</summary>
    protected virtual Task PrepareAutomaticTableAsync(bool tableInitialized, CancellationToken cancellationToken)
        => tableInitialized || IsDatabasePrepared || Ado.Transaction != null ? Task.CompletedTask : InitDatabaseAsync(cancellationToken);

    /// <summary>结构变更前由实现库校验其事务限制，基库只负责在所有 DDL 入口调用。</summary>
    protected virtual void EnsureSchemaChangeAllowed() { }

    /// <summary>
    /// 比较索引的列顺序、唯一性和排序定义。
    /// </summary>
    private static bool IsIndexDefinitionEqual(DbIndexInfo actual, EntityIndexInfo expected)
    {
        if (actual.IsUnique != expected.IsUnique || actual.IsPartial || actual.Columns.Count != expected.Columns.Count)
            return false;

        for (var i = 0; i < expected.Columns.Count; i++)
        {
            if (!string.Equals(actual.Columns[i], expected.Columns[i], StringComparison.OrdinalIgnoreCase))
                return false;

            var actualOrder = actual.OrderByTypes.Count > i ? actual.OrderByTypes[i] : OrderByType.Asc;
            var expectedOrder = expected.OrderByTypes.Count > i ? expected.OrderByTypes[i] : OrderByType.Asc;
            if (actualOrder != expectedOrder)
                return false;
        }

        return true;
    }

    /// <summary>判断实体表是否存在，使用当前自定义表名覆盖。</summary>
    public virtual Task<bool> TableExistsAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(CancellationToken cancellationToken = default) where T : class
    {
        var entityInfo = EntityInfo.GetEntityInfo<T>();
        return DbMaintenance.TableExistsAsync(_tableNameOverride ?? entityInfo.TableName, cancellationToken);
    }

    /// <summary>
    /// 根据实体信息构建数据库列定义列表
    /// </summary>
    protected virtual List<DbColumnInfo> BuildDbColumns(EntityInfo entityInfo)
    {
        var list = new List<DbColumnInfo>(entityInfo.Columns.Count);
        foreach (var col in entityInfo.Columns)
        {
            list.Add(BuildDbColumn(col));
        }
        return list;
    }

    /// <summary>
    /// 根据实体列信息构建单个数据库列定义
    /// </summary>
    protected virtual DbColumnInfo BuildDbColumn(EntityColumnInfo col)
    {
        string dbTypeName;
        if (col.ColumnDataType != null)
            dbTypeName = DbProvider.DbBind.ResolveColumnDataType(col.ColumnDataType);
        else if (col.IsJson)
            dbTypeName = DbProvider.DbBind.GetJsonDbTypeName();
        else
            dbTypeName = DbProvider.DbBind.GetDbTypeName(col.PropertyType);

        // 如果是字符串类型且指定了长度，应用长度信息
        if (col.PropertyType == typeof(string) && col.Length > 0)
        {
            dbTypeName = DbProvider.DbBind.ApplyStringLength(dbTypeName, col.Length);
        }

        return new DbColumnInfo
        {
            ColumnName = col.ColumnName,
            DbTypeName = dbTypeName,
            ClrType = col.PropertyType,
            IsPrimaryKey = col.IsPrimaryKey,
            IsIdentity = col.IsIdentity,
            IsNullable = col.IsNullable,
        };
    }
}
