//------------------------------------------------------------------------------
//  此代码版权声明为全文件覆盖，如有原作者特别声明，会在下方手动补充
//  此代码版权（除特别声明外的代码）归作者本人Diego所有
//  源代码使用协议遵循本仓库的开源协议及附加协议
//  Gitee源代码仓库：https://gitee.com/diego2098/ThingsGateway
//  Github源代码仓库：https://github.com/kimdiego2098/ThingsGateway
//  使用文档：https://thingsgateway.cn/
//  QQ群：605534569
//------------------------------------------------------------------------------

using System.Data.Common;
using System.Linq.Expressions;
using System.Runtime.CompilerServices;
using System.Text;
using TouchSocket.Core;

namespace TORM;

/// <summary>
/// 查询操作实现
/// </summary>
public partial class OrmQueryableProvider<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T> : IOrmQueryable<T> where T : class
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
    protected EntityInfo _entityInfo;
    private readonly List<string> _whereClauses = [];
    private readonly Dictionary<string, object?> _whereParameters = new();
    private readonly List<string> _orderByClauses = [];
    private HashSet<string>? _selectColumns;
    private List<ProjectionMapping>? _projectionMappings;
    private int? _take;
    private int? _skip;
    private string? _tableNameOverride;
    private bool _useDistinct;
    private string? _aggregateFunction;
    private bool _explicitPaging;
    private int? _explicitTake;
    private int? _explicitSkip;
    private SplitTableContext _splitTableContext = SplitTableContext.Disabled;
    private ISplitTableService? _splitTableService;
    private IRowCountSplitTableService? _rowCountSplitTableService;

    /// <summary>
    /// 构造函数
    /// </summary>
    /// <param name="ado">ADO操作对象</param>
    /// <param name="dbProvider">数据库提供程序</param>
    public OrmQueryableProvider(IAdo ado, IDbProvider dbProvider)
    {
        _ado = ado;
        _dbProvider = dbProvider;
        _entityInfo = EntityInfo.GetEntityInfo<T>();
    }

    /// <summary>
    /// 设置分表服务（内部使用）
    /// </summary>
    internal OrmQueryableProvider<T> WithSplitTableServices(
        ISplitTableService? splitTableService,
        IRowCountSplitTableService? rowCountSplitTableService)
    {
        _splitTableService = splitTableService;
        _rowCountSplitTableService = rowCountSplitTableService;
        return this;
    }

    /// <inheritdoc/>
    public IOrmQueryable<T> As(string tableName)
    {
        _tableNameOverride = tableName;
        return this;
    }

    /// <inheritdoc/>
    public IOrmQueryable<T> Split(DateTime? startTime = null, DateTime? endTime = null)
    {
        if (_splitTableService?.Enable == true || _rowCountSplitTableService?.MaxRowCount > 0)
        {
            _splitTableContext = SplitTableContext.CrossTable(startTime, endTime);
        }
        return this;
    }

    /// <summary>
    /// 获取带有实际表名的EntityInfo（支持分表覆盖）
    /// </summary>
    protected EntityInfo GetEffectiveEntityInfo() => _tableNameOverride != null ? _entityInfo.WithTableName(_tableNameOverride) : _entityInfo;

    /// <inheritdoc/>
    public IOrmQueryable<T> Where(string whereClause, params (string ParameterName, object? ParameterValue)[] parameters)
    {
        _whereClauses.Add(whereClause);
        foreach (var item in parameters)
        {
            _whereParameters.Add(item.ParameterName, item.ParameterValue);
        }

        return this;
    }

    private int _whereIndex = 0;
    /// <inheritdoc/>
    public IOrmQueryable<T> Where(Expression<Func<T, bool>> expression)
    {
        if (expression == null) return this;
        var visitor = new ExpressionToSqlVisitor(_entityInfo, _dbProvider);
        var (sql, parameters) = visitor.Resolve(expression, ref _whereIndex);
        _whereClauses.Add(sql);
        foreach (var (ParameterName, ParameterValue) in parameters)
        {
            _whereParameters.Add(ParameterName, ParameterValue ?? DBNull.Value);
        }
        return this;
    }
    /// <summary>
    /// 添加WHERE条件（Lambda表达式）
    /// </summary>
    public IOrmQueryable<T> WhereIF(bool whereif, Expression<Func<T, bool>> expression)
    {
        if (whereif)
        {
            return Where(expression);
        }
        return this;
    }
    /// <inheritdoc/>
    public IOrmQueryable<T> OrderBy(string orderByClause)
    {
        return OrderBy([$"{orderByClause} asc"]);
    }

    /// <inheritdoc/>
    public IOrmQueryable<T> OrderBy(IEnumerable<string> sortFields)
    {

        foreach (var field in sortFields)
        {
            if (string.IsNullOrWhiteSpace(field)) continue;

            var trimmed = field.Trim();
            var spaceIndex = trimmed.IndexOf(' ');
            string propName;
            string direction;

            if (spaceIndex > 0)
            {
                propName = trimmed[..spaceIndex].Trim();
                direction = trimmed[(spaceIndex + 1)..].Trim();
            }
            else
            {
                propName = trimmed;
                direction = "ASC";
            }

            var col = _entityInfo.Columns.FirstOrDefault(c =>
                string.Equals(c.PropertyName, propName, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(c.ColumnName, propName, StringComparison.OrdinalIgnoreCase));

            if (col != null)
            {
                var dir = string.Equals(direction, "DESC", StringComparison.OrdinalIgnoreCase) ? "DESC" : "ASC";
                _orderByClauses.Add($"{_dbProvider.QuoteName(col.ColumnName)} {dir}");
            }
        }
        return this;
    }

    /// <inheritdoc/>
    public IOrmQueryable<T> OrderBy(Expression<Func<T, object>> expression)
    {
        var columns = ExpressionHelper.ExtractPropertyNames(expression);
        foreach (var propName in columns)
        {
            var col = _entityInfo.Columns.FirstOrDefault(c => c.PropertyName == propName);
            if (col != null)
            {
                _orderByClauses.Add($"{_dbProvider.QuoteName(col.ColumnName)} ASC");
            }
        }
        return this;
    }

    /// <inheritdoc/>
    public IOrmQueryable<T> OrderByDescending(string orderByClause)
    {
        return OrderBy([$"{orderByClause} desc"]);
    }

    /// <inheritdoc/>
    public IOrmQueryable<T> OrderByDescending(Expression<Func<T, object>> expression)
    {
        var columns = ExpressionHelper.ExtractPropertyNames(expression);
        foreach (var propName in columns)
        {
            var col = _entityInfo.Columns.FirstOrDefault(c => c.PropertyName == propName);
            if (col != null)
            {
                _orderByClauses.Add($"{_dbProvider.QuoteName(col.ColumnName)} DESC");
            }
        }
        return this;
    }

    /// <inheritdoc/>
    public IOrmQueryable<T> Select(params string[] columns)
    {
        _selectColumns = new HashSet<string>(columns, StringComparer.OrdinalIgnoreCase);
        return this;
    }

    /// <inheritdoc/>
    public IProjectedQueryable<TTarget> Select<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TTarget>(params string[] columns)
    {
        _selectColumns = new HashSet<string>(columns, StringComparer.OrdinalIgnoreCase);

        return new ProjectedQueryable<TTarget>(this);
    }


    /// <inheritdoc/>
    public IProjectedQueryable<TTarget> Select<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TTarget>(Expression<Func<T, TTarget>> expression)
    {
        _projectionMappings = ExpressionHelper.ExtractProjectionMappings(expression);
        _selectColumns = new HashSet<string>(_projectionMappings.Select(m => m.SourceProperty), StringComparer.OrdinalIgnoreCase);
        return new ProjectedQueryable<TTarget>(this);
    }


    /// <inheritdoc/>
    public IOrmQueryable<T> Take(int count)
    {
        _take = count;
        _explicitTake = count;
        _explicitPaging = true;
        return this;
    }

    /// <inheritdoc/>
    public IOrmQueryable<T> Skip(int count)
    {
        _skip = count < 0 ? 0 : count;
        _explicitSkip = count;
        _explicitPaging = true;
        return this;
    }

    /// <summary>
    /// 构建SELECT SQL语句
    /// </summary>
    /// <param name="countOnly">是否仅构建COUNT查询</param>
    /// <returns>SQL语句和参数字典</returns>
    protected virtual (string Sql, Dictionary<string, object?> Parameters) BuildSelectSql(bool countOnly = false)
    {
        var sb = new StringBuilder(1024);
        var effectiveEntityInfo = GetEffectiveEntityInfo();

        if (countOnly)
        {
            sb.Append("SELECT COUNT(*) FROM ");
            sb.Append(_dbProvider.QuoteName(effectiveEntityInfo.TableName));
        }
        else if (_aggregateFunction != null)
        {
            BuildAggregateSelectSql(sb, effectiveEntityInfo);
        }
        else
        {
            BuildNormalSelectSql(sb, effectiveEntityInfo);
        }

        if (_whereClauses.Count > 0)
        {
            sb.Append(" WHERE ");
            sb.AppendJoin(" AND ", _whereClauses.Select(w => $"({w})"));
        }

        if (!countOnly && _aggregateFunction == null)
        {
            AppendOrderByAndPaging(sb);
        }
        else if (_aggregateFunction != null && _explicitPaging)
        {
            BuildPagedAggregateSql(sb, effectiveEntityInfo);
        }

        return (sb.ToString(), _whereParameters);
    }

    private void BuildAggregateSelectSql(StringBuilder sb, EntityInfo effectiveEntityInfo)
    {
        sb.Append("SELECT ");
        sb.Append(_aggregateFunction);
        sb.Append('(');

        if (_useDistinct)
        {
            sb.Append("DISTINCT ");
        }

        if (_aggregateFunction == "COUNT" && (_selectColumns == null || _selectColumns.Count == 0))
        {
            sb.Append('*');
        }
        else if (_selectColumns?.Count == 1)
        {
            var columnName = _selectColumns.First();
            var col = _entityInfo.Columns.FirstOrDefault(c => c.PropertyName.Equals(columnName, StringComparison.OrdinalIgnoreCase) || c.ColumnName.Equals(columnName, StringComparison.OrdinalIgnoreCase));
            if (col == null)
                throw new InvalidOperationException($"Column {columnName} is not mapped to any property");

            if (_aggregateFunction == "AVG" && col.PropertyType.IsInteger())
            {
                sb.Append(_dbProvider.GetCastToDoubleExpression(_dbProvider.QuoteName(col.ColumnName)));
            }
            else
            {
                sb.Append(_dbProvider.QuoteName(col.ColumnName));
            }
        }
        else
        {
            throw new InvalidOperationException("Aggregate query can only operate on a single column, please use Select to choose a single column");
        }

        sb.Append(") FROM ");
        sb.Append(_dbProvider.QuoteName(effectiveEntityInfo.TableName));
    }

    private void BuildNormalSelectSql(StringBuilder sb, EntityInfo effectiveEntityInfo)
    {
        if (_projectionMappings != null && _projectionMappings.Count > 0)
        {
            sb.Append("SELECT ");
            if (_useDistinct)
                sb.Append("DISTINCT ");
            for (int i = 0; i < _projectionMappings.Count; i++)
            {
                if (i > 0) sb.Append(", ");
                var mapping = _projectionMappings[i];
                var col = _entityInfo.Columns.FirstOrDefault(c => c.PropertyName.Equals(mapping.SourceProperty, StringComparison.OrdinalIgnoreCase));
                if (col != null)
                {
                    sb.Append(_dbProvider.QuoteName(col.ColumnName));
                    if (!string.Equals(col.ColumnName, mapping.TargetProperty, StringComparison.OrdinalIgnoreCase))
                    {
                        sb.Append(" AS ");
                        sb.Append(_dbProvider.QuoteName(mapping.TargetProperty));
                    }
                }
            }
            sb.Append(" FROM ");
            sb.Append(_dbProvider.QuoteName(effectiveEntityInfo.TableName));
        }
        else
        {
            if (_useDistinct)
            {
                IReadOnlyList<EntityColumnInfo>? selectCols = null;
                if (_selectColumns != null)
                {
                    selectCols = _entityInfo.Columns.Where(c => _selectColumns.Contains(c.PropertyName)).ToList();
                }
                sb.Append("SELECT DISTINCT ");
                for (int i = 0; i < (selectCols ?? _entityInfo.Columns).Count; i++)
                {
                    if (i > 0) sb.Append(", ");
                    sb.Append(_dbProvider.QuoteName((selectCols ?? _entityInfo.Columns)[i].ColumnName));
                }
                sb.Append(" FROM ");
                sb.Append(_dbProvider.QuoteName(effectiveEntityInfo.TableName));
            }
            else
            {
                IReadOnlyList<EntityColumnInfo>? selectCols = null;
                if (_selectColumns != null)
                {
                    selectCols = _entityInfo.Columns.Where(c => _selectColumns.Contains(c.PropertyName)).ToList();
                }
                sb.Append(_dbProvider.SqlBuilder.BuildSelect(effectiveEntityInfo, selectCols));
            }
        }
    }

    private void AppendOrderByAndPaging(StringBuilder sb)
    {
        string? orderByResult = null;
        if (_orderByClauses.Count > 0)
        {
            orderByResult = string.Join(", ", _orderByClauses);
        }

        if (_take.HasValue || _skip.HasValue)
        {
            _dbProvider.SqlBuilder.AppendPageSql(sb, _take, _skip, orderByResult);
        }
        else if (!string.IsNullOrEmpty(orderByResult))
        {
            sb.Append(" ORDER BY ");
            sb.Append(orderByResult);
        }
    }

    private void BuildPagedAggregateSql(StringBuilder sb, EntityInfo effectiveEntityInfo)
    {
        var innerSb = new StringBuilder(256);
        innerSb.Append("SELECT ");
        if (_useDistinct)
            innerSb.Append("DISTINCT ");

        if (_selectColumns?.Count == 1)
        {
            var columnName = _selectColumns.First();
            var col = _entityInfo.Columns.FirstOrDefault(c => c.PropertyName.Equals(columnName, StringComparison.OrdinalIgnoreCase) || c.ColumnName.Equals(columnName, StringComparison.OrdinalIgnoreCase));
            if (col != null)
            {
                innerSb.Append(_dbProvider.QuoteName(col.ColumnName));
            }
        }
        else
        {
            innerSb.Append('*');
        }

        innerSb.Append(" FROM ");
        innerSb.Append(_dbProvider.QuoteName(effectiveEntityInfo.TableName));

        if (_whereClauses.Count > 0)
        {
            innerSb.Append(" WHERE ");
            innerSb.AppendJoin(" AND ", _whereClauses.Select(w => $"({w})"));
        }

        string? orderByResult = null;
        if (_orderByClauses.Count > 0)
        {
            orderByResult = string.Join(", ", _orderByClauses);
        }

        if (_explicitTake.HasValue || _explicitSkip.HasValue)
        {
            _dbProvider.SqlBuilder.AppendPageSql(innerSb, _explicitTake, _explicitSkip, orderByResult);
        }
        else if (!string.IsNullOrEmpty(orderByResult))
        {
            innerSb.Append(" ORDER BY ");
            innerSb.Append(orderByResult);
        }

        sb.Clear();
        sb.Append("SELECT ");
        sb.Append(_aggregateFunction);
        sb.Append('(');
        if (_aggregateFunction == "COUNT")
        {
            sb.Append('*');
        }
        else if (_selectColumns?.Count == 1)
        {
            var columnName = _selectColumns.First();
            var col = _entityInfo.Columns.FirstOrDefault(c => c.PropertyName.Equals(columnName, StringComparison.OrdinalIgnoreCase) || c.ColumnName.Equals(columnName, StringComparison.OrdinalIgnoreCase));
            if (col != null)
            {
                if (_aggregateFunction == "AVG" && col.PropertyType.IsInteger())
                {
                    sb.Append(_dbProvider.GetCastToDoubleExpression(_dbProvider.QuoteName(col.ColumnName)));
                }
                else
                {
                    sb.Append(_dbProvider.QuoteName(col.ColumnName));
                }
            }
        }
        else
        {
            sb.Append('*');
        }
        sb.Append(") FROM (");
        sb.Append(innerSb);
        sb.Append(") t");
    }



    /// <inheritdoc/>
    public virtual async Task<List<T>> ToListAsync(CancellationToken cancellationToken = default)
    {
        return await ToListAsync(null, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// 执行查询返回列表（支持传入缓存的分表名称）
    /// </summary>
    internal async Task<List<T>> ToListAsync(IReadOnlyList<string>? cachedTableNames, CancellationToken cancellationToken = default)
    {
        if (_splitTableContext.EnableCrossTable && (_splitTableService != null || _rowCountSplitTableService != null))
        {
            return await ToListWithSplitTableAsync(cachedTableNames, cancellationToken).ConfigureAwait(false);
        }

        var result = new List<T>();
        using var reader = await ToDatas(result, cancellationToken).ConfigureAwait(false);

        return result;
    }

    /// <summary>
    /// 跨分表查询（优化版：支持传入缓存的分表名称，避免重复查询）
    /// </summary>
    private async Task<List<T>> ToListWithSplitTableAsync(IReadOnlyList<string>? cachedTableNames, CancellationToken cancellationToken)
    {
        var tableNames = cachedTableNames ?? await GetSplitTableNamesAsync(cancellationToken).ConfigureAwait(false);

        if (tableNames.Count == 0)
            return [];

        if (tableNames.Count == 1)
        {
            try
            {
                var queryable = new OrmQueryableProvider<T>(_ado, _dbProvider);
                CopyQueryState(queryable);
                queryable._tableNameOverride = tableNames[0];
                return await queryable.ToListAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[TORM] Split table query failed for table '{tableNames[0]}': {ex.Message}");
                return [];
            }
        }

        var needPaging = _take.HasValue || _skip.HasValue;
        var hasOrderBy = _orderByClauses.Count > 0;

        if (needPaging || hasOrderBy)
        {
            return await ToListWithUnionAllAsync(tableNames, cancellationToken).ConfigureAwait(false);
        }

        var result = new List<T>();
        foreach (var tableName in tableNames)
        {
            try
            {
                var queryable = new OrmQueryableProvider<T>(_ado, _dbProvider);
                CopyQueryState(queryable);
                queryable._tableNameOverride = tableName;

                var items = await queryable.ToListAsync(cancellationToken).ConfigureAwait(false);
                result.AddRange(items);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[TORM] Split table query failed for table '{tableName}': {ex.Message}");
            }
        }

        return result;
    }

    private void CopyQueryState(OrmQueryableProvider<T> target)
    {
        target._whereClauses.AddRange(_whereClauses);
        foreach (var param in _whereParameters)
        {
            target._whereParameters.Add(param.Key, param.Value);
        }
        target._orderByClauses.AddRange(_orderByClauses);
        target._selectColumns = _selectColumns != null ? new HashSet<string>(_selectColumns, StringComparer.OrdinalIgnoreCase) : null;
        target._projectionMappings = _projectionMappings != null ? new List<ProjectionMapping>(_projectionMappings) : null;
        target._useDistinct = _useDistinct;
        target._aggregateFunction = _aggregateFunction;
        target._take = _take;
        target._skip = _skip;
        target._whereIndex = _whereIndex;
    }

    private async Task<List<T>> ToListWithUnionAllAsync(IReadOnlyList<string> tableNames, CancellationToken cancellationToken)
    {
        var needPaging = _take.HasValue || _skip.HasValue;
        var hasOrderBy = _orderByClauses.Count > 0;

        // 优化：分页查询且表数量较多时，逐个表查询（最新表优先），
        // 避免 UNION ALL 所有历史分表导致的全表扫描
        // 注意：仅在没有 OrderBy 时使用此优化，因为 OrderBy 需要全局排序，
        // 逐表查询无法保证跨表的排序正确性
        if (needPaging && tableNames.Count > 1 && !hasOrderBy)
        {
            return await ToListWithPaginatedTablesAsync(tableNames, cancellationToken).ConfigureAwait(false);
        }

        var unionSql = BuildUnionAllSql(tableNames, out var parameters);

        var result = new List<T>();
        try
        {
            using var reader = await ToDatasWithSql(unionSql, parameters, result, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[TORM] Split table UNION ALL query failed: {ex.Message}");
        }
        return result;
    }

    /// <summary>
    /// 分页查询优化：逐个分表查询（最新表优先），收集到足够记录即停止，
    /// 避免 UNION ALL 所有历史分表
    /// </summary>
    private async Task<List<T>> ToListWithPaginatedTablesAsync(IReadOnlyList<string> tableNames, CancellationToken cancellationToken)
    {
        var skip = _skip ?? 0;
        var take = _take ?? int.MaxValue;

        var result = new List<T>();
        var remainingSkip = skip;

        foreach (var tableName in tableNames)
        {
            if (result.Count >= take) break;

            try
            {
                var queryable = new OrmQueryableProvider<T>(_ado, _dbProvider);
                CopyQueryState(queryable);
                queryable._tableNameOverride = tableName;
                queryable._skip = remainingSkip;
                queryable._take = take - result.Count;

                var items = await queryable.ToListAsync(cancellationToken).ConfigureAwait(false);

                if (items.Count > 0)
                {
                    result.AddRange(items);
                    remainingSkip = 0; // 已拿到数据，后续表无需 skip
                }
                else if (remainingSkip > 0)
                {
                    // 该表可能因所有匹配记录被 skip 而返回空，需用 COUNT 确认
                    var countQuery = new OrmQueryableProvider<T>(_ado, _dbProvider);
                    CopyQueryState(countQuery);
                    countQuery._tableNameOverride = tableName;
                    var tableCount = await countQuery.CountAsync(cancellationToken).ConfigureAwait(false);
                    if (tableCount > 0)
                    {
                        remainingSkip = Math.Max(0, remainingSkip - tableCount);
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[TORM] Split table query failed for table '{tableName}': {ex.Message}");
            }
        }

        return result;
    }

    private string BuildUnionAllSql(IReadOnlyList<string> tableNames, out Dictionary<string, object?> parameters)
    {
        var sb = new StringBuilder(4096);
        parameters = new Dictionary<string, object?>();

        int? take = _take;
        int? skip = _skip;
        var orderByClause = _orderByClauses.Count > 0 ? string.Join(", ", _orderByClauses) : null;

        var needPaging = _take.HasValue || _skip.HasValue;

        if (needPaging)
        {
            sb.Append("SELECT * FROM (");
        }

        for (int i = 0; i < tableNames.Count; i++)
        {
            if (i > 0)
                sb.Append(" UNION ALL ");

            sb.Append("SELECT ");

            if (_useDistinct)
                sb.Append("DISTINCT ");

            AppendSelectColumns(sb);

            sb.Append(" FROM ");
            sb.Append(_dbProvider.QuoteName(tableNames[i]));

            if (_whereClauses.Count > 0)
            {
                sb.Append(" WHERE ");
                for (int j = 0; j < _whereClauses.Count; j++)
                {
                    if (j > 0) sb.Append(" AND ");
                    sb.Append('(');
                    sb.Append(_whereClauses[j]);
                    sb.Append(')');
                }
            }
        }

        if (needPaging)
        {
            sb.Append(") AS _union_result ");
            _dbProvider.SqlBuilder.AppendPageSql(sb, take, skip, orderByClause);
        }
        else if (orderByClause != null)
        {
            sb.Append(" ORDER BY ");
            sb.Append(orderByClause);
        }

        foreach (var param in _whereParameters)
        {
            parameters[param.Key] = param.Value;
        }

        return sb.ToString();
    }

    private void AppendSelectColumns(StringBuilder sb)
    {
        if (_projectionMappings != null && _projectionMappings.Count > 0)
        {
            for (int i = 0; i < _projectionMappings.Count; i++)
            {
                if (i > 0) sb.Append(", ");
                var mapping = _projectionMappings[i];
                var col = _entityInfo.Columns.FirstOrDefault(c => c.PropertyName.Equals(mapping.SourceProperty, StringComparison.OrdinalIgnoreCase));
                if (col != null)
                {
                    sb.Append(_dbProvider.QuoteName(col.ColumnName));
                    if (!string.Equals(col.ColumnName, mapping.TargetProperty, StringComparison.OrdinalIgnoreCase))
                    {
                        sb.Append(" AS ");
                        sb.Append(_dbProvider.QuoteName(mapping.TargetProperty));
                    }
                }
            }
        }
        else if (_selectColumns != null)
        {
            var cols = _entityInfo.Columns.Where(c => _selectColumns.Contains(c.PropertyName)).ToList();
            for (int i = 0; i < cols.Count; i++)
            {
                if (i > 0) sb.Append(", ");
                sb.Append(_dbProvider.QuoteName(cols[i].ColumnName));
            }
        }
        else
        {
            for (int i = 0; i < _entityInfo.Columns.Count; i++)
            {
                if (i > 0) sb.Append(", ");
                sb.Append(_dbProvider.QuoteName(_entityInfo.Columns[i].ColumnName));
            }
        }
    }

    private async Task<DbDataReader> ToDatasWithSql(string sql, Dictionary<string, object?> parameters, List<T> result, CancellationToken cancellationToken)
    {
        var dbParameters = new List<DbParameter>();
        foreach (var kvp in parameters)
        {
            dbParameters.Add(_ado.CreateParameter(kvp.Key, kvp.Value ?? DBNull.Value));
        }

        var reader = await _ado.ExecuteReaderAsync(sql, dbParameters.ToArray(), cancellationToken).ConfigureAwait(false);

        try
        {
            var columnMap = _entityInfo.ColumnNameKeys;
            while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
            {
                var entity = Activator.CreateInstance<T>();
                ReadEntity(reader, entity, columnMap);
                result.Add(entity);
            }
        }
        catch
        {
            await reader.DisposeAsync().ConfigureAwait(false);
            throw;
        }

        return reader;
    }

    /// <summary>
    /// 在内存中应用排序和分页
    /// </summary>
    private List<T> ApplyInMemorySortingAndPaging(List<T> items)
    {
        if (_orderByClauses.Count == 0 || items.Count == 0)
            return items;

        IOrderedEnumerable<T>? orderedQuery = null;

        for (int i = 0; i < _orderByClauses.Count; i++)
        {
            var orderByClause = _orderByClauses[i];
            var parts = orderByClause.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var columnName = parts[0].Trim('"', '[', ']');
            var isDescending = parts.Length > 1 && parts[1].Equals("DESC", StringComparison.OrdinalIgnoreCase);

            var col = _entityInfo.Columns.FirstOrDefault(c =>
                string.Equals(c.ColumnName, columnName, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(c.PropertyName, columnName, StringComparison.OrdinalIgnoreCase));

            if (col == null) continue;

            var parameter = Expression.Parameter(typeof(T), "x");
            var property = Expression.Property(parameter, col.PropertyInfo);
            var lambda = Expression.Lambda<Func<T, object>>(Expression.Convert(property, typeof(object)), parameter);

            if (i == 0)
            {
                orderedQuery = isDescending
                    ? items.OrderByDescending(lambda.Compile())
                    : items.OrderBy(lambda.Compile());
            }
            else if (orderedQuery != null)
            {
                orderedQuery = isDescending
                    ? orderedQuery.ThenByDescending(lambda.Compile())
                    : orderedQuery.ThenBy(lambda.Compile());
            }
        }

        if (orderedQuery != null)
        {
            items = orderedQuery.ToList();
        }

        var skip = _skip ?? 0;
        var take = _take ?? int.MaxValue;

        if (skip > 0)
            items = items.Skip(skip).ToList();

        if (take < int.MaxValue)
            items = items.Take(take).ToList();

        return items;
    }
    /// <summary>
    /// 获取实际操作的表名（支持分表覆盖）
    /// </summary>
    protected string GetTableName() => _tableNameOverride ?? _entityInfo.TableName;
    /// <summary>
    /// 获取分表名称列表
    /// </summary>
    private Task<IReadOnlyList<string>> GetSplitTableNamesAsync(CancellationToken cancellationToken)
    {
        return SplitTableResolver.GetSplitTableNamesAsync(
            GetTableName(), _splitTableContext, _splitTableService, _rowCountSplitTableService, _ado, cancellationToken);
    }

    /// <summary>
    /// 执行查询，返回HashSet
    /// </summary>
    public virtual async Task<HashSet<T>> ToHashSetAsync(CancellationToken cancellationToken = default)
    {
        if (_splitTableContext.EnableCrossTable && (_splitTableService != null || _rowCountSplitTableService != null))
        {
            return await ToHashSetWithSplitTableAsync(null, cancellationToken).ConfigureAwait(false);
        }

        var result = new HashSet<T>();
        using var reader = await ToDatas(result, cancellationToken).ConfigureAwait(false);

        return result;
    }

    private async Task<HashSet<T>> ToHashSetWithSplitTableAsync(IReadOnlyList<string>? cachedTableNames, CancellationToken cancellationToken)
    {
        var tableNames = cachedTableNames ?? await GetSplitTableNamesAsync(cancellationToken).ConfigureAwait(false);

        if (tableNames.Count == 0)
            return [];

        if (tableNames.Count == 1)
        {
            var queryable = new OrmQueryableProvider<T>(_ado, _dbProvider);
            CopyQueryState(queryable);
            queryable._tableNameOverride = tableNames[0];
            return await queryable.ToHashSetAsync(cancellationToken).ConfigureAwait(false);
        }

        var result = new HashSet<T>();
        foreach (var tableName in tableNames)
        {
            try
            {
                var queryable = new OrmQueryableProvider<T>(_ado, _dbProvider);
                CopyQueryState(queryable);
                queryable._tableNameOverride = tableName;

                var items = await queryable.ToHashSetAsync(cancellationToken).ConfigureAwait(false);
                foreach (var item in items)
                {
                    result.Add(item);
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[TORM] Split table query failed for table '{tableName}': {ex.Message}");
            }
        }

        return result;
    }

    /// <summary>
    /// 分页查询，返回带总数的分页结果
    /// </summary>
    public virtual async Task<PagedList<T>> ToPageListAsync(int pageNumber, int pageSize, CancellationToken cancellationToken = default)
    {
        if (pageNumber < 1) pageNumber = 1;
        if (pageSize < 1) pageSize = 10;

        IReadOnlyList<string>? splitTableNames = null;
        if (_splitTableContext.EnableCrossTable && (_splitTableService != null || _rowCountSplitTableService != null))
        {
            splitTableNames = await GetSplitTableNamesAsync(cancellationToken).ConfigureAwait(false);
        }

        var total = await CountAsync(splitTableNames, cancellationToken).ConfigureAwait(false);

        var oldSkip = _skip;
        var oldTake = _take;
        try
        {
            _skip = (pageNumber - 1) * pageSize;
            _take = pageSize;

            var records = await ToListAsync(splitTableNames, cancellationToken).ConfigureAwait(false);

            var pages = (int)System.Math.Ceiling(total / (double)pageSize);

            return new PagedList<T>
            {
                Current = pageNumber,
                Records = records,
                Size = pageSize,
                Total = total,
                Pages = pages,
                HasPrevPages = pageNumber > 1,
                HasNextPages = pageNumber * pageSize < total
            };
        }
        finally
        {
            _skip = oldSkip;
            _take = oldTake;
        }
    }

    private async Task<DbDataReader> ToDatas(ICollection<T> result, CancellationToken cancellationToken)
    {
        var (sql, parameters) = BuildSelectSql();
        var (sql1, parameters1) = ToSqlString(sql, parameters);

        var reader = await _ado.ExecuteReaderAsync(sql1, parameters1, cancellationToken).ConfigureAwait(false);
        var columnMap = _entityInfo.ColumnNameKeys;

        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            var entity = Activator.CreateInstance<T>();
            ReadEntity(reader, entity, columnMap);
            result.Add(entity);
        }
        return reader;
    }
    /// <inheritdoc/>
    public virtual async Task<T?> FirstAsync(CancellationToken cancellationToken = default)
    {
        _take = 1;
        return (await ToListAsync(cancellationToken).ConfigureAwait(false)).FirstOrDefault();
    }

    /// <inheritdoc/>
    public virtual async Task<int> CountAsync(CancellationToken cancellationToken = default)
    {
        return await CountAsync(null, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// 统计数量（支持传入缓存的分表名称）
    /// </summary>
    internal async Task<int> CountAsync(IReadOnlyList<string>? cachedTableNames, CancellationToken cancellationToken = default)
    {
        if (_splitTableContext.EnableCrossTable && (_splitTableService != null || _rowCountSplitTableService != null))
        {
            return await CountWithSplitTableAsync(cachedTableNames, cancellationToken).ConfigureAwait(false);
        }

        var (sql, parameters) = BuildSelectSql(countOnly: true);
        var (sql1, parameters1) = ToSqlString(sql, parameters);
        var result = await _ado.ExecuteScalarAsync(sql1, parameters1, cancellationToken).ConfigureAwait(false);
        return result == null || result == DBNull.Value ? 0 : Convert.ToInt32(result);
    }

    /// <summary>
    /// 跨分表统计数量（优化版：支持传入缓存的分表名称，避免重复查询）
    /// </summary>
    private async Task<int> CountWithSplitTableAsync(IReadOnlyList<string>? cachedTableNames, CancellationToken cancellationToken)
    {
        var tableNames = cachedTableNames ?? await GetSplitTableNamesAsync(cancellationToken).ConfigureAwait(false);

        if (tableNames.Count == 0)
            return 0;

        if (tableNames.Count == 1)
        {
            var queryable = new OrmQueryableProvider<T>(_ado, _dbProvider);
            queryable._whereClauses.AddRange(_whereClauses);
            foreach (var param in _whereParameters)
            {
                queryable._whereParameters.Add(param.Key, param.Value);
            }
            queryable._tableNameOverride = tableNames[0];
            return await queryable.CountAsync(cancellationToken).ConfigureAwait(false);
        }

        var sb = new StringBuilder();
        sb.Append("SELECT SUM(cnt) FROM (");
        for (int i = 0; i < tableNames.Count; i++)
        {
            if (i > 0) sb.Append(" UNION ALL ");
            sb.Append("SELECT COUNT(*) AS cnt FROM ");
            sb.Append(_dbProvider.QuoteName(tableNames[i]));

            if (_whereClauses.Count > 0)
            {
                sb.Append(" WHERE ");
                sb.AppendJoin(" AND ", _whereClauses.Select(w => $"({w})"));
            }
        }
        sb.Append(") AS t");

        var (sql, parameters) = ToSqlString(sb.ToString(), _whereParameters);
        var result = await _ado.ExecuteScalarAsync(sql, parameters, cancellationToken).ConfigureAwait(false);
        return Convert.ToInt32(result);
    }

    /// <inheritdoc/>
    public virtual async Task<bool> AnyAsync(CancellationToken cancellationToken = default)
    {
        if (_splitTableContext.EnableCrossTable && (_splitTableService != null || _rowCountSplitTableService != null))
        {
            return await AnyWithSplitTableAsync(null, cancellationToken).ConfigureAwait(false);
        }

        var oldTake = _take;
        try
        {
            _take = 1;
            var (sql, parameters) = BuildSelectSql(countOnly: true);
            var (sql1, parameters1) = ToSqlString(sql, parameters);
            var result = await _ado.ExecuteScalarAsync(sql1, parameters1, cancellationToken).ConfigureAwait(false);
            return Convert.ToInt32(result) > 0;
        }
        finally
        {
            _take = oldTake;
        }
    }

    private async Task<bool> AnyWithSplitTableAsync(IReadOnlyList<string>? cachedTableNames, CancellationToken cancellationToken)
    {
        var tableNames = cachedTableNames ?? await GetSplitTableNamesAsync(cancellationToken).ConfigureAwait(false);

        foreach (var tableName in tableNames)
        {
            try
            {
                var queryable = new OrmQueryableProvider<T>(_ado, _dbProvider);
                CopyQueryState(queryable);
                queryable._tableNameOverride = tableName;

                var hasAny = await queryable.AnyAsync(cancellationToken).ConfigureAwait(false);
                if (hasAny)
                    return true;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[TORM] Split table AnyAsync failed for table '{tableName}': {ex.Message}");
            }
        }

        return false;
    }

    /// <inheritdoc/>
    public IOrmQueryable<T> Distinct()
    {
        _useDistinct = true;
        return this;
    }





    /// <inheritdoc/>
    public (string Sql, Dictionary<string, object?> Parameters) ToSql()
    {
        return BuildSelectSql();
    }

    /// <summary>
    /// 从DbDataReader读取实体数据
    /// </summary>
    /// <typeparam name="T1">实体类型</typeparam>
    /// <param name="reader">数据读取器</param>
    /// <param name="entity">实体对象</param>
    /// <param name="columnMap">列名到实体列信息的映射</param>
    protected void ReadEntity<T1>(DbDataReader reader, T1 entity, Dictionary<string, EntityColumnInfo> columnMap)
    {
        var dbBind = _dbProvider.DbBind;
        for (int i = 0; i < reader.FieldCount; i++)
        {
            var columnName = reader.GetName(i);
            if (!columnMap.TryGetValue(columnName, out var col)) continue;

            var rawValue = reader.IsDBNull(i) ? null : reader.GetValue(i);
            var value = col.IsJson
                ? dbBind.DeserializeJsonValue(rawValue, col.PropertyType)
                : dbBind.ConvertToClrValue(rawValue, col.PropertyType);
            col.PropertyInfo.SetValueFast(entity, value);
        }
    }

    /// <inheritdoc/>
    public virtual async IAsyncEnumerable<T> ToAsyncEnumerable([EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        if (_splitTableContext.EnableCrossTable && (_splitTableService != null || _rowCountSplitTableService != null))
        {
            await foreach (var item in ToAsyncEnumerableWithSplitTableAsync(null, cancellationToken).ConfigureAwait(false))
            {
                yield return item;
            }
            yield break;
        }

        var (sql, parameters) = BuildSelectSql();
        var (sql1, parameters1) = ToSqlString(sql, parameters);

        using var reader = await _ado.ExecuteReaderAsync(sql1, parameters1, cancellationToken).ConfigureAwait(false);
        var columnMap = _entityInfo.ColumnNameKeys;

        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            var entity = Activator.CreateInstance<T>();
            ReadEntity(reader, entity, columnMap);
            yield return entity;
        }
    }

    private async IAsyncEnumerable<T> ToAsyncEnumerableWithSplitTableAsync(IReadOnlyList<string>? cachedTableNames, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var tableNames = cachedTableNames ?? await GetSplitTableNamesAsync(cancellationToken).ConfigureAwait(false);

        if (tableNames.Count == 0)
            yield break;

        if (tableNames.Count == 1)
        {
            var queryable = new OrmQueryableProvider<T>(_ado, _dbProvider);
            CopyQueryState(queryable);
            queryable._tableNameOverride = tableNames[0];
            await foreach (var item in queryable.ToAsyncEnumerable(cancellationToken).ConfigureAwait(false))
            {
                yield return item;
            }
            yield break;
        }

        foreach (var tableName in tableNames)
        {
            var queryable = new OrmQueryableProvider<T>(_ado, _dbProvider);
            CopyQueryState(queryable);
            queryable._tableNameOverride = tableName;

            await foreach (var item in queryable.ToAsyncEnumerable(cancellationToken).ConfigureAwait(false))
            {
                yield return item;
            }
        }
    }

    /// <summary>
    /// 是否使用参数化查询
    /// </summary>
    public bool UseParameterized { get; set; }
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
            var dbParameters = parameters.Select(p => _dbProvider.CreateParameter(p.Key, p.Value ?? DBNull.Value)).ToArray();
            return (sql, dbParameters);
        }
        else
        {

            var formattedSql = SqlStringHelper.GetSqlString(_dbProvider.ParameterPrefix, sql, parameters, _dbProvider.DbBind);
            return (formattedSql, Array.Empty<DbParameter>());
        }
    }
}
