//------------------------------------------------------------------------------
//  此代码版权声明为全文件覆盖，如有原作者特别声明，会在下方手动补充
//  此代码版权（除特别声明外的代码）归作者本人Diego所有
//  源代码使用协议遵循本仓库的开源协议及附加协议
//  Gitee源代码仓库：https://gitee.com/diego2098/ThingsGateway
//  Github源代码仓库：https://github.com/kimdiego2098/ThingsGateway
//  使用文档：https://runtime.thingsgateway.cn/
//  QQ群：605534569
//------------------------------------------------------------------------------

using System.Linq.Expressions;

namespace TORM;

/// <summary>
/// 大数据批量操作基类，数据库特定实现需继承此类
/// </summary>
public abstract class BulkCopyProvider<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T> : IBulkCopy<T> where T : class
{
    /// <summary>
    /// ADO操作对象
    /// </summary>
    protected readonly IAdo _ado;
    /// <summary>
    /// 数据库提供程序
    /// </summary>
    protected readonly IDbProvider _dbProvider;
    /// <summary>
    /// 实体信息
    /// </summary>
    protected readonly EntityInfo _entityInfo;
    /// <summary>
    /// 条件列名称集合
    /// </summary>
    protected HashSet<string>? _whereColumnNames;
    /// <summary>
    /// 批量更新或合并时写入的列名称集合
    /// </summary>
    protected HashSet<string>? _updateColumnNames;
    /// <summary>
    /// 表名覆盖
    /// </summary>
    protected string? _tableNameOverride;
    /// <summary>
    /// 分表上下文
    /// </summary>
    protected SplitTableContext _splitTableContext = SplitTableContext.Disabled;
    /// <summary>
    /// 分表服务
    /// </summary>
    protected ISplitTableService? _splitTableService;
    /// <summary>
    /// 记录数分表服务
    /// </summary>
    protected IRowCountSplitTableService? _rowCountSplitTableService;
    /// <summary>
    /// CodeFirst服务
    /// </summary>
    protected ICodeFirst? _codeFirst;

    /// <summary>
    /// 构造函数
    /// </summary>
    /// <param name="ado">ADO操作对象</param>
    /// <param name="dbProvider">数据库提供程序</param>
    protected BulkCopyProvider(IAdo ado, IDbProvider dbProvider)
    {
        _ado = ado;
        _dbProvider = dbProvider;
        _entityInfo = EntityInfo.GetEntityInfo<T>();
    }

    /// <summary>
    /// 批量大小，默认100000
    /// </summary>
    public virtual int BatchSize { get; set; } = 100000;

    /// <summary>
    /// 设置分表服务（内部使用）
    /// </summary>
    internal BulkCopyProvider<T> WithSplitTableServices(
        ISplitTableService? splitTableService,
        IRowCountSplitTableService? rowCountSplitTableService,
        ICodeFirst? codeFirst)
    {
        _splitTableService = splitTableService;
        _rowCountSplitTableService = rowCountSplitTableService;
        _codeFirst = codeFirst;
        return this;
    }

    /// <inheritdoc/>
    public IBulkCopy<T> As(string tableName)
    {
        _tableNameOverride = tableName;
        return this;
    }

    /// <inheritdoc/>
    public IBulkCopy<T> SplitTable()
    {
        if (_splitTableService?.Enable == true || _rowCountSplitTableService?.MaxRowCount > 0)
            _splitTableContext = SplitTableContext.Enabled;
        return this;
    }

    /// <summary>
    /// 获取实际操作的表名（支持分表覆盖）
    /// </summary>
    protected string GetTableName() => _tableNameOverride ?? _entityInfo.TableName;

    /// <summary>
    /// 获取带有实际表名的EntityInfo（支持分表覆盖）
    /// </summary>
    protected EntityInfo GetEffectiveEntityInfo() => _tableNameOverride != null ? _entityInfo.WithTableName(_tableNameOverride) : _entityInfo;

    /// <inheritdoc/>
    public IBulkCopy<T> UpdateColumns(params string[] columns)
    {
        _updateColumnNames = new HashSet<string>(columns, StringComparer.OrdinalIgnoreCase);
        return this;
    }

    /// <inheritdoc/>
    public IBulkCopy<T> UpdateColumns(Expression<Func<T, object>> expression)
    {
        _updateColumnNames = ExpressionHelper.ExtractPropertyNames(expression);
        return this;
    }

    /// <inheritdoc/>
    public IBulkCopy<T> WhereColumns(params string[] columns)
    {
        _whereColumnNames = new HashSet<string>(columns, StringComparer.OrdinalIgnoreCase);
        return this;
    }

    /// <inheritdoc/>
    public IBulkCopy<T> WhereColumns(Expression<Func<T, object>> expression)
    {
        _whereColumnNames = ExpressionHelper.ExtractPropertyNames(expression);
        return this;
    }

    /// <summary>
    /// 获取用于判断记录是否存在的条件列，默认为主键列
    /// </summary>
    protected IReadOnlyList<EntityColumnInfo> GetWhereColumns()
    {
        if (_whereColumnNames != null)
        {
            var cols = _entityInfo.Columns.Where(c => _whereColumnNames.Contains(c.PropertyName)).ToList();
            if (cols.Count == 0)
                throw new InvalidOperationException($"Specified condition column not found in entity {typeof(T).Name}");
            return cols;
        }
        var pks = _entityInfo.PrimaryKeys;
        if (pks.Count == 0)
            throw new InvalidOperationException($"Entity {typeof(T).Name} has no primary key defined, please specify condition columns via WhereColumns");
        return pks;
    }

    /// <summary>
    /// 获取除条件列和自增列以外的可更新列
    /// </summary>
    protected EntityColumnInfo[] GetUpdateColumns(IReadOnlyList<EntityColumnInfo> keyColumns)
    {
        var keyColumnSet = new HashSet<string>(keyColumns.Select(c => c.ColumnName), StringComparer.OrdinalIgnoreCase);
        var columns = _entityInfo.Columns.Where(c => !c.IsIdentity && !keyColumnSet.Contains(c.ColumnName));
        if (_updateColumnNames != null)
            columns = columns.Where(c => _updateColumnNames.Contains(c.PropertyName));
        return columns.ToArray();
    }

    /// <summary>
    /// 获取批量插入使用的列，复用普通插入的忽略列语义。
    /// </summary>
    protected EntityColumnInfo[] GetInsertColumns() => InsertColumnResolver.Resolve(_entityInfo);

    /// <summary>
    /// 是否指定了自定义条件列
    /// </summary>
    protected bool HasCustomWhereColumns => _whereColumnNames != null;

    /// <summary>
    /// 执行分表批量插入（子类调用）
    /// </summary>
    protected async Task<int> BulkInsertWithSplitTableAsync(IEnumerable<T> entities, CancellationToken cancellationToken)
    {
        var entityList = entities as ICollection<T> ?? entities.ToArray();
        if (entityList.Count == 0)
            return 0;

        int totalAffected = 0;
        var baseTableName = GetTableName();

        if (_rowCountSplitTableService != null && _splitTableService != null)
        {
            var timeGroups = SplitTableHelper.GroupByTimeTable(_entityInfo, entityList, _splitTableService, baseTableName);
            foreach (var (_, (timeTableName, groupEntities)) in timeGroups)
            {
                totalAffected += await BulkInsertRowCountSplitAsync(groupEntities, timeTableName, cancellationToken).ConfigureAwait(false);
            }
        }
        else if (_rowCountSplitTableService != null)
        {
            totalAffected += await BulkInsertRowCountSplitAsync(entityList.ToArray(), baseTableName, cancellationToken).ConfigureAwait(false);
        }
        else if (_splitTableService != null)
        {
            var groups = SplitTableHelper.GroupByTable(_entityInfo, entityList, _splitTableService, baseTableName);
            foreach (var (tableName, groupEntities) in groups)
            {
                await EnsureSplitTableExistsAsync(tableName, cancellationToken).ConfigureAwait(false);

                var bulkCopy = CreateInstanceForTable(tableName);
                var affected = await bulkCopy.BulkInsertAsync(groupEntities, cancellationToken).ConfigureAwait(false);
                totalAffected += affected;
            }
        }
        else
        {
            totalAffected = await BulkInsertAsync(entityList, cancellationToken).ConfigureAwait(false);
        }

        return totalAffected;
    }

    private async Task<int> BulkInsertRowCountSplitAsync(IReadOnlyList<T> entities, string baseTableName, CancellationToken cancellationToken)
    {
        if (_rowCountSplitTableService == null || entities.Count == 0)
            return 0;

        if (_rowCountSplitTableService is IRowCountSplitTableReservationService reservationService)
        {
            var reservations = await reservationService.ReserveTablesAsync(baseTableName, entities.Count, _ado, cancellationToken).ConfigureAwait(false);
            var offset = 0;
            var totalAffected = 0;

            foreach (var reservation in reservations)
            {
                var chunk = entities.Skip(offset).Take(reservation.Count).ToArray();
                try
                {
                    var affected = await BulkInsertChunkOnTableAsync(chunk, reservation.TableName, cancellationToken).ConfigureAwait(false);
                    totalAffected += affected;
                    if (affected < reservation.Count)
                    {
                        reservationService.ReleaseReservation(reservation.TableName, reservation.Count - affected);
                    }
                }
                catch
                {
                    reservationService.ReleaseReservation(reservation.TableName, reservation.Count);
                    throw;
                }
                offset += reservation.Count;
            }

            return totalAffected;
        }

        return await BulkInsertRowCountSplitFallbackAsync(entities, baseTableName, cancellationToken).ConfigureAwait(false);
    }

    private async Task<int> BulkInsertRowCountSplitFallbackAsync(IReadOnlyList<T> entities, string baseTableName, CancellationToken cancellationToken)
    {
        var totalAffected = 0;
        var offset = 0;

        while (offset < entities.Count)
        {
            var tableName = await _rowCountSplitTableService!.GetTableNameAsync(baseTableName, _ado, cancellationToken).ConfigureAwait(false);
            var remainingCapacity = await GetRemainingRowCapacityAsync(tableName, cancellationToken).ConfigureAwait(false);
            if (remainingCapacity <= 0)
            {
                _rowCountSplitTableService.NotifyInserted(tableName, _rowCountSplitTableService.MaxRowCount);
                continue;
            }

            var count = Math.Min(remainingCapacity, entities.Count - offset);
            var chunk = entities.Skip(offset).Take(count).ToArray();
            var affected = await BulkInsertChunkOnTableAsync(chunk, tableName, cancellationToken).ConfigureAwait(false);
            totalAffected += affected;
            _rowCountSplitTableService.NotifyInserted(tableName, affected);
            offset += count;
        }

        return totalAffected;
    }

    private async Task<int> BulkInsertChunkOnTableAsync(IReadOnlyList<T> entities, string tableName, CancellationToken cancellationToken)
    {
        await EnsureSplitTableExistsAsync(tableName, cancellationToken).ConfigureAwait(false);

        var bulkCopy = CreateInstanceForTable(tableName);
        return await bulkCopy.BulkInsertAsync(entities, cancellationToken).ConfigureAwait(false);
    }

    private async Task<int> GetRemainingRowCapacityAsync(string tableName, CancellationToken cancellationToken)
    {
        try
        {
            var quotedTableName = _dbProvider.QuoteName(tableName);
            var result = await _ado.ExecuteScalarAsync($"SELECT COUNT(*) FROM {quotedTableName}", null, cancellationToken).ConfigureAwait(false);
            var currentCount = result == null || result == DBNull.Value ? 0 : Convert.ToInt32(result);
            return Math.Max(0, _rowCountSplitTableService!.MaxRowCount - currentCount);
        }
        catch
        {
            return _rowCountSplitTableService!.MaxRowCount;
        }
    }

    /// <summary>
    /// 创建指定表名的实例（子类实现）
    /// </summary>
    protected abstract BulkCopyProvider<T> CreateInstanceForTable(string tableName);

    /// <summary>
    /// 确保分表存在
    /// </summary>
    protected async Task EnsureSplitTableExistsAsync(string tableName, CancellationToken cancellationToken)
    {
        if (_codeFirst != null)
        {
            await _codeFirst.InitTableAsync(tableName, _entityInfo, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <inheritdoc/>
    public abstract Task<int> BulkInsertAsync(IEnumerable<T> entities, CancellationToken cancellationToken = default);

    /// <inheritdoc/>
    public abstract Task<int> BulkUpdateAsync(IEnumerable<T> entities, CancellationToken cancellationToken = default);

    /// <inheritdoc/>
    /// <remarks>回退合并的存在性查询与批量写入共享同一个事务。</remarks>
    public virtual async Task<int> BulkMergeAsync(IEnumerable<T> entities, CancellationToken cancellationToken = default)
    {

        var savable = _dbProvider.CreateSavable(_ado, entities);
        if (_tableNameOverride != null)
            savable.As(_tableNameOverride);
        if (_whereColumnNames != null)
            savable.WhereColumns(_whereColumnNames);
        if (_updateColumnNames != null)
            savable.UpdateColumns(_updateColumnNames.ToArray());

        bool ownTransaction = _ado.Transaction == null;
        if (ownTransaction)
            await _ado.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var (toInsert, toUpdate) = await savable.SplitAsync(cancellationToken).ConfigureAwait(false);
            int totalAffected = 0;
            if (toInsert.Count > 0)
                totalAffected += await BulkInsertAsync(toInsert, cancellationToken).ConfigureAwait(false);
            if (toUpdate.Count > 0)
                totalAffected += await BulkUpdateAsync(toUpdate, cancellationToken).ConfigureAwait(false);

            if (ownTransaction)
                await _ado.CommitTransactionAsync(cancellationToken).ConfigureAwait(false);
            return totalAffected;
        }
        catch
        {
            if (ownTransaction)
            {
                try
                {
                    await _ado.RollbackTransactionAsync(CancellationToken.None).ConfigureAwait(false);
                }
                catch
                {
                }
            }
            throw;
        }
    }

    /// <summary>
    /// 设置分页大小
    /// </summary>
    /// <param name="size">分页大小</param>
    /// <returns>批量操作接口</returns>
    public IBulkCopy<T> Page(int size)
    {
        BatchSize = size;
        return this;
    }
}
