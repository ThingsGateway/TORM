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

using TouchSocket.Core;

namespace TORM;

/// <summary>
/// 插入操作实现
/// </summary>
public class InsertableProvider<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T> : IInsertable<T> where T : class
{
    /// <summary>
    /// ADO接口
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
    /// 实体集合
    /// </summary>
    protected readonly IEnumerable<T> _entities;
    private HashSet<string>? _insertColumns;
    private HashSet<string>? _ignoreColumns;
    private string? _tableNameOverride;
    private int? _batchSize;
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
    /// DataExecutingEventArgs对象池
    /// </summary>
    protected static ObjectPool<DataExecutingEventArgs> DataExecutingEventArgsPool = new();

    /// <summary>
    /// 构造函数
    /// </summary>
    /// <param name="ado">ADO接口</param>
    /// <param name="dbProvider">数据库提供程序</param>
    /// <param name="entities">实体集合</param>
    public InsertableProvider(IAdo ado, IDbProvider dbProvider, IEnumerable<T> entities)
    {
        _ado = ado;
        _dbProvider = dbProvider;
        _entityInfo = EntityInfo.GetEntityInfo<T>();
        _entities = entities;
    }

    /// <summary>
    /// 设置分表服务（内部使用）
    /// </summary>
    internal InsertableProvider<T> WithSplitTableServices(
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
    public IInsertable<T> InsertColumns(params string[] columns)
    {
        _insertColumns = new HashSet<string>(columns, StringComparer.OrdinalIgnoreCase);
        return this;
    }

    /// <inheritdoc/>
    public IInsertable<T> IgnoreColumns(params string[] columns)
    {
        _ignoreColumns = new HashSet<string>(columns, StringComparer.OrdinalIgnoreCase);
        return this;
    }

    /// <inheritdoc/>
    public IInsertable<T> As(string tableName)
    {
        _tableNameOverride = tableName;
        return this;
    }

    /// <inheritdoc/>
    public IInsertable<T> BatchSize(int batchSize)
    {
        _batchSize = batchSize > 0 ? batchSize : null;
        return this;
    }

    /// <inheritdoc/>
    public IInsertable<T> SplitTable()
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

    /// <summary>
    /// 获取插入列
    /// </summary>
    /// <returns>插入列数组</returns>
    protected virtual EntityColumnInfo[] GetInsertColumns()
    {
        var columns = _entityInfo.Columns.AsEnumerable();

        // 排除自增列
        columns = columns.Where(c => !c.IsIdentity);

        // 排除仅忽略插入的列
        columns = columns.Where(c => !c.IsOnlyIgnoreInsert);

        if (_insertColumns != null)
        {
            columns = columns.Where(c => _insertColumns.Contains(c.PropertyName));
        }
        if (_ignoreColumns != null)
        {
            columns = columns.Where(c => !_ignoreColumns.Contains(c.PropertyName));
        }

        return columns.ToArray();
    }

    /// <inheritdoc/>
    public virtual async Task<int> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        if (_splitTableContext.EnableSplitTable && (_splitTableService != null || _rowCountSplitTableService != null))
        {
            return await ExecuteWithSplitTableAsync(cancellationToken).ConfigureAwait(false);
        }

        List<(string sql, Dictionary<string, object?> parameters)> list = ToSqlList();
        if (list.Count == 0)
            return 0;

        int result = 0;
        bool ownTransaction = _ado.Transaction == null;
        if (ownTransaction)
            await _ado.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var connection = await _ado.GetOpenedConnectionAsync(cancellationToken).ConfigureAwait(false);
            using var command = connection.CreateCommand();
            command.Transaction = _ado.Transaction;

            for (int i = 0; i < list.Count; i++)
            {
                (string sql, Dictionary<string, object?> parameters) = list[i];
                var (sql1, parameters1) = ToSqlString(sql, parameters);
                command.CommandText = sql1;
                command.Parameters.Clear();
                command.Parameters.AddRange(parameters1);
                result += await _ado.ExecuteNonQueryAsync(command, parameters1, cancellationToken).ConfigureAwait(false);
            }

            if (ownTransaction)
                await _ado.CommitTransactionAsync(cancellationToken).ConfigureAwait(false);
            return result;
        }
        catch
        {
            if (ownTransaction && _ado.Transaction != null)
                await _ado.RollbackTransactionAsync(cancellationToken).ConfigureAwait(false);
            throw;
        }
    }

    /// <summary>
    /// 执行分表插入
    /// </summary>
    protected async Task<int> ExecuteWithSplitTableAsync(CancellationToken cancellationToken)
    {
        var entityList = _entities as ICollection<T> ?? _entities.ToArray();
        if (entityList.Count == 0)
            return 0;

        int totalAffected = 0;
        var baseTableName = GetTableName();

        if (_rowCountSplitTableService != null && _splitTableService != null)
        {
            var timeGroups = SplitTableHelper.GroupByTimeTable(_entityInfo, entityList, _splitTableService, baseTableName);
            foreach (var (_, (timeTableName, groupEntities)) in timeGroups)
            {
                totalAffected += await ExecuteRowCountSplitInsertAsync(groupEntities, timeTableName, cancellationToken).ConfigureAwait(false);
            }
        }
        else if (_rowCountSplitTableService != null)
        {
            totalAffected += await ExecuteRowCountSplitInsertAsync(entityList.ToArray(), baseTableName, cancellationToken).ConfigureAwait(false);
        }
        else if (_splitTableService != null)
        {
            var groups = SplitTableHelper.GroupByTable(_entityInfo, entityList, _splitTableService, baseTableName);
            foreach (var (tableName, groupEntities) in groups)
            {
                await EnsureSplitTableExistsAsync(tableName, cancellationToken).ConfigureAwait(false);

                var insertable = new InsertableProvider<T>(_ado, _dbProvider, groupEntities);
                insertable._insertColumns = _insertColumns;
                insertable._ignoreColumns = _ignoreColumns;
                insertable._batchSize = _batchSize;
                insertable._tableNameOverride = tableName;

                totalAffected += await insertable.ExecuteAsync(cancellationToken).ConfigureAwait(false);
            }
        }
        else
        {
            return await ExecuteAsync(cancellationToken).ConfigureAwait(false);
        }

        return totalAffected;
    }

    private async Task<int> ExecuteRowCountSplitInsertAsync(IReadOnlyList<T> entities, string baseTableName, CancellationToken cancellationToken)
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
                    var affected = await ExecuteInsertChunkOnTableAsync(chunk, reservation.TableName, cancellationToken).ConfigureAwait(false);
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

        return await ExecuteRowCountSplitInsertFallbackAsync(entities, baseTableName, cancellationToken).ConfigureAwait(false);
    }

    private async Task<int> ExecuteRowCountSplitInsertFallbackAsync(IReadOnlyList<T> entities, string baseTableName, CancellationToken cancellationToken)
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
            var affected = await ExecuteInsertChunkOnTableAsync(chunk, tableName, cancellationToken).ConfigureAwait(false);
            totalAffected += affected;
            _rowCountSplitTableService.NotifyInserted(tableName, affected);
            offset += count;
        }

        return totalAffected;
    }

    private async Task<int> ExecuteInsertChunkOnTableAsync(IReadOnlyList<T> entities, string tableName, CancellationToken cancellationToken)
    {
        await EnsureSplitTableExistsAsync(tableName, cancellationToken).ConfigureAwait(false);

        var insertable = new InsertableProvider<T>(_ado, _dbProvider, entities);
        insertable._insertColumns = _insertColumns;
        insertable._ignoreColumns = _ignoreColumns;
        insertable._batchSize = _batchSize;
        insertable._tableNameOverride = tableName;
        insertable.UseParameterized = UseParameterized;

        return await insertable.ExecuteAsync(cancellationToken).ConfigureAwait(false);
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
    /// 确保分表存在
    /// </summary>
    private async Task EnsureSplitTableExistsAsync(string tableName, CancellationToken cancellationToken)
    {
        if (_codeFirst != null)
        {
            await _codeFirst.InitTableAsync(tableName, _entityInfo, cancellationToken).ConfigureAwait(false);
        }
    }
    /// <summary>
    /// 执行插入并返回自增标识列的值
    /// </summary>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns>自增标识列的值</returns>
    public virtual async Task<long> ExecuteReturnIdentityAsync(CancellationToken cancellationToken = default)
    {
        var isInline = _dbProvider.SqlBuilder.IsInsertReturnIdInline;
        List<(string sql, Dictionary<string, object?> parameters)> list = ToSqlList();
        for (int i = 0; i < list.Count; i++)
        {
            (string sql, Dictionary<string, object?> parameters) = list[i];
            var (sql1, parameters1) = ToSqlString(sql, parameters);

            if (i == list.Count - 1)
            {
                if (isInline)
                {
                    var result = await _ado.ExecuteScalarAsync(sql1, parameters1, cancellationToken).ConfigureAwait(false);
                    return result == null || result == DBNull.Value ? 0 : Convert.ToInt64(result);
                }
                else
                {
                    await _ado.ExecuteNonQueryAsync(sql1, parameters1, cancellationToken).ConfigureAwait(false);
                    var returnIdSql = _dbProvider.SqlBuilder.GetInsertReturnIdSql(_entityInfo.TableName, _entityInfo.Columns.FirstOrDefault(c => c.IsIdentity)?.ColumnName ?? "id");
                    if (!string.IsNullOrEmpty(returnIdSql))
                    {
                        var result = await _ado.ExecuteScalarAsync(returnIdSql, null, cancellationToken).ConfigureAwait(false);
                        return result == null || result == DBNull.Value ? 0 : Convert.ToInt64(result);
                    }
                    return 0;
                }
            }
            else
            {
                if (isInline)
                {
                    await _ado.ExecuteScalarAsync(sql1, parameters1, cancellationToken).ConfigureAwait(false);
                }
                else
                {
                    await _ado.ExecuteNonQueryAsync(sql1, parameters1, cancellationToken).ConfigureAwait(false);
                }
            }
        }

        return 0;

    }

    /// <inheritdoc/>
    public List<(string Sql, Dictionary<string, object?> Parameters)> ToSqlList()
    {
        var insertColumns = GetInsertColumns();
        var effectiveEntityInfo = GetEffectiveEntityInfo();
        var entityList = _entities is ICollection<T> values ? values : _entities?.ToArray();
        var totalCount = entityList?.Count ?? 0;

        if (totalCount == 0)
            return new();

        bool batchEnable = false;
        if (_batchSize.HasValue && _batchSize < totalCount)
        {
            batchEnable = true;
        }
        var batchCount = Math.Min(_batchSize > 0 ? _batchSize.Value : totalCount, totalCount);

        var sql = batchCount == 1
            ? _dbProvider.SqlBuilder.BuildInsert(effectiveEntityInfo, insertColumns)
            : _dbProvider.SqlBuilder.BuildBulkInsert(effectiveEntityInfo, insertColumns, batchCount);
        if (batchEnable)
        {
            var result = new List<(string Sql, Dictionary<string, object?> Parameters)>(16);
            foreach (var batchData in entityList!.Chunk(batchCount))
            {
                if (batchData.Length != batchCount)
                {
                    sql = batchData.Length == 1
   ? _dbProvider.SqlBuilder.BuildInsert(effectiveEntityInfo, insertColumns)
   : _dbProvider.SqlBuilder.BuildBulkInsert(effectiveEntityInfo, insertColumns, batchData.Length);
                }
                var parameters = new Dictionary<string, object?>(batchCount * insertColumns.Length);
                SetParameters(insertColumns, batchData.Length, parameters, batchData);
                result.Add((sql, parameters));
            }
            return result;
        }
        else
        {
            var parameters = new Dictionary<string, object?>(batchCount * insertColumns.Length);
            SetParameters(insertColumns, batchCount, parameters, entityList!);
            return new() { (sql, parameters) };
        }


        void SetParameters(EntityColumnInfo[] insertColumns, int batchCount, Dictionary<string, object?> parameters, ICollection<T> batchData)
        {
            int row = 0;
            foreach (var entity in batchData)
            {

                for (int col = 0; col < insertColumns.Length; col++)
                {
                    var column = insertColumns[col];
                    var paramName = batchCount == 1
                        ? $"{_dbProvider.ParameterPrefix}{column.ColumnName}"
                        : $"{_dbProvider.ParameterPrefix}{column.ColumnName}_{row}";

                    var value = GetConvertedValue(entity, column);
                    parameters.Add(paramName, value);
                }

                row++;
            }
        }
    }



    /// <summary>
    /// 获取转换后的值
    /// </summary>
    /// <param name="entity">实体对象</param>
    /// <param name="column">列信息</param>
    /// <returns>转换后的值</returns>
    protected virtual object GetConvertedValue(T entity, EntityColumnInfo column)
    {
        var value = GetAopValue(entity, column, DataExecutingType.Insert);
        return column.IsJson
            ? _dbProvider.DbBind.SerializeJsonValue(value)
            : _dbProvider.DbBind.ConvertParameterValue(value, column.PropertyType);
    }

    /// <summary>
    /// 获取AOP处理后的值
    /// 注意：此方法会触发 OnDataExecuting AOP 回调，且回调中修改的值会写回原始实体对象
    /// </summary>
    /// <param name="entity">实体对象</param>
    /// <param name="column">列信息</param>
    /// <param name="dataExecutingType">数据执行类型</param>
    /// <returns>AOP处理后的值</returns>
    protected virtual object? GetAopValue(T entity, EntityColumnInfo column, DataExecutingType dataExecutingType)
    {
        return AopHelper.GetAopValue(entity, column, GetTableName(), dataExecutingType, null, _ado.Aop, DataExecutingEventArgsPool);
    }

    /// <summary>
    /// 预构建参数名数组，避免循环内字符串插值
    /// </summary>
    protected string[] PreBuildParamNames(IReadOnlyList<EntityColumnInfo> columns, string prefix = "")
    {
        var names = new string[columns.Count];
        var paramPrefix = _dbProvider.ParameterPrefix;
        for (int i = 0; i < columns.Count; i++)
            names[i] = string.Concat(paramPrefix, prefix, columns[i].ColumnName);
        return names;
    }

    /// <summary>
    /// 是否使用参数化查询
    /// </summary>
    public bool UseParameterized { get; set; } = true;
    /// <summary>
    /// 设置是否使用参数化查询
    /// </summary>
    /// <param name="useParameterized">是否使用参数化查询</param>
    public void SetUseParameterized(bool useParameterized = true)
    {
        UseParameterized = useParameterized;
    }

    /// <summary>
    /// 将SQL和参数转换为可执行的SQL字符串和参数
    /// </summary>
    /// <param name="sql">SQL语句</param>
    /// <param name="parameters">参数字典</param>
    /// <returns>SQL字符串和参数数组</returns>
    public (string Sql, DbParameter[] Parameters) ToSqlString(string sql, Dictionary<string, object?> parameters)
    {

        if (UseParameterized)
        {
            var dbParameters = parameters.Select(p => CreateParameter(
                p.Key,
                p.Value ?? DBNull.Value,
                ResolveParameterColumn(p.Key))).ToArray();
            return (sql, dbParameters);
        }
        else
        {

            var formattedSql = SqlStringHelper.GetSqlString(_dbProvider.ParameterPrefix, sql, parameters, _dbProvider.DbBind);
            return (formattedSql, Array.Empty<DbParameter>());
        }
    }

    /// <summary>
    /// 根据参数名解析对应的实体列，供数据库 provider 设置列专用参数类型。
    /// </summary>
    /// <param name="parameterName">SQL 参数名。</param>
    /// <returns>匹配的实体列；无法匹配时返回空值。</returns>
    protected virtual EntityColumnInfo? ResolveParameterColumn(string parameterName)
    {
        var normalizedName = parameterName;
        var parameterPrefix = _dbProvider.ParameterPrefix;
        if (normalizedName.StartsWith(parameterPrefix, StringComparison.Ordinal))
            normalizedName = normalizedName[parameterPrefix.Length..];

        if (_entityInfo.ParameterColumnKeys.TryGetValue(normalizedName, out var column))
            return column;

        var separatorIndex = normalizedName.LastIndexOf('_');
        if (separatorIndex <= 0 || !int.TryParse(normalizedName[(separatorIndex + 1)..], out _))
            return null;

        var baseName = normalizedName[..separatorIndex];
        return _entityInfo.ParameterColumnKeys.TryGetValue(baseName, out column) ? column : null;
    }

    /// <summary>
    /// 创建插入参数；具体数据库可依据列元数据补充 provider 专用类型信息。
    /// </summary>
    /// <param name="parameterName">SQL 参数名。</param>
    /// <param name="parameterValue">参数值。</param>
    /// <param name="column">参数对应的实体列。</param>
    /// <returns>创建的数据库参数。</returns>
    protected virtual DbParameter CreateParameter(string parameterName, object? parameterValue, EntityColumnInfo? column)
    {
        return _dbProvider.CreateParameter(parameterName, parameterValue ?? DBNull.Value);
    }
}
