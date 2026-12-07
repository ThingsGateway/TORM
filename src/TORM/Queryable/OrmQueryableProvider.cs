

using System.Data.Common;
using System.Linq.Expressions;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

using TUtility.Json.Extension;

namespace TORM;

/// <summary>
/// 查询操作实现
/// </summary>
public partial class OrmQueryableProvider<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T> : ISqlString where T : class
{
    /// <summary>
    /// ADO操作对象
    /// </summary>
    protected readonly AdoProvider _ado;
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
    /// <summary>直接时间比较的安全交集，只用于裁剪候选桶，原始 WHERE 始终保留。</summary>
    private DateTime? _whereSplitStart;
    /// <summary>上界保守包含所在物理桶，不依赖数据库时间精度。</summary>
    private DateTime? _whereSplitEnd;

    /// <summary>
    /// 构造函数
    /// </summary>
    /// <param name="ado">ADO操作对象</param>
    /// <param name="dbProvider">数据库提供程序</param>
    public OrmQueryableProvider(AdoProvider ado, IDbProvider dbProvider)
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

    /// <summary>覆盖查询操作的物理表名。</summary>
    public OrmQueryableProvider<T> As(string tableName)
    {
        _tableNameOverride = tableName;
        return this;
    }

    /// <summary>查询指定时间范围内的全部实际分表，并按查询条件合并结果。</summary>
    /// <param name="startTime">可选的时间分表开始时间。</param>
    /// <param name="endTime">可选的时间分表结束时间。</param>
    public OrmQueryableProvider<T> Split(DateTime? startTime = null, DateTime? endTime = null)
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

    /// <summary>使用原始 SQL 片段和显式参数添加查询条件。</summary>
    public OrmQueryableProvider<T> Where(string whereClause, params (string ParameterName, object? ParameterValue)[] parameters)
    {
        _whereClauses.Add(whereClause);
        foreach (var item in parameters)
        {
            _whereParameters.Add(item.ParameterName, item.ParameterValue);
        }

        return this;
    }

    private int _whereIndex = 0;
    /// <summary>通过表达式添加查询条件。</summary>
    public OrmQueryableProvider<T> Where(Expression<Func<T, bool>> expression)
    {
        if (expression == null) return this;
        var visitor = new ExpressionToSqlVisitor(_entityInfo, _dbProvider);
        var (sql, parameters) = visitor.Resolve(expression, ref _whereIndex);
        if (visitor.SplitRangeStart is DateTime start && (!_whereSplitStart.HasValue || start > _whereSplitStart.Value))
            _whereSplitStart = start;
        if (visitor.SplitRangeEnd is DateTime end && (!_whereSplitEnd.HasValue || end < _whereSplitEnd.Value))
            _whereSplitEnd = end;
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
    public OrmQueryableProvider<T> WhereIF(bool whereif, Expression<Func<T, bool>> expression)
    {
        if (whereif)
        {
            return Where(expression);
        }
        return this;
    }
    /// <summary>按指定字段升序排列。</summary>
    public OrmQueryableProvider<T> OrderBy(string orderByClause)
    {
        return OrderBy([$"{orderByClause} asc"]);
    }

    /// <summary>添加多字段排序，每项格式为字段名及可选的 asc 或 desc。</summary>
    public OrmQueryableProvider<T> OrderBy(IEnumerable<string> sortFields)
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

            if (_entityInfo.ParameterColumnKeys.TryGetValue(propName, out var col))
            {
                var dir = string.Equals(direction, "DESC", StringComparison.OrdinalIgnoreCase) ? "DESC" : "ASC";
                _orderByClauses.Add($"{_dbProvider.QuoteName(col.ColumnName)} {dir}");
            }
        }
        return this;
    }

    /// <summary>按表达式指定的字段升序排列。</summary>
    public OrmQueryableProvider<T> OrderBy(Expression<Func<T, object>> expression)
    {
        var columns = ExpressionHelper.ExtractPropertyNames(expression);
        foreach (var propName in columns)
        {
            if (_entityInfo.ParameterColumnKeys.TryGetValue(propName, out var col))
            {
                _orderByClauses.Add($"{_dbProvider.QuoteName(col.ColumnName)} ASC");
            }
        }
        return this;
    }

    /// <summary>按指定字段降序排列。</summary>
    public OrmQueryableProvider<T> OrderByDescending(string orderByClause)
    {
        return OrderBy([$"{orderByClause} desc"]);
    }

    /// <summary>按表达式指定的字段降序排列。</summary>
    public OrmQueryableProvider<T> OrderByDescending(Expression<Func<T, object>> expression)
    {
        var columns = ExpressionHelper.ExtractPropertyNames(expression);
        foreach (var propName in columns)
        {
            if (_entityInfo.ParameterColumnKeys.TryGetValue(propName, out var col))
            {
                _orderByClauses.Add($"{_dbProvider.QuoteName(col.ColumnName)} DESC");
            }
        }
        return this;
    }

    /// <summary>指定当前实体查询的返回列。</summary>
    public OrmQueryableProvider<T> Select(params string[] columns)
    {
        _selectColumns = new HashSet<string>(columns, StringComparer.OrdinalIgnoreCase);
        return this;
    }

    /// <summary>指定返回列，并将结果投影为目标类型。</summary>
    public IProjectedQueryable<TTarget> Select<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TTarget>(params string[] columns)
    {
        _selectColumns = new HashSet<string>(columns, StringComparer.OrdinalIgnoreCase);

        return new ProjectedQueryable<TTarget>(this);
    }


    /// <summary>通过表达式指定列映射，并将结果投影为目标类型。</summary>
    public IProjectedQueryable<TTarget> Select<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TTarget>(Expression<Func<T, TTarget>> expression)
    {
        _projectionMappings = ExpressionHelper.ExtractProjectionMappings(expression);
        _selectColumns = new HashSet<string>(_projectionMappings.Select(m => m.SourceProperty), StringComparer.OrdinalIgnoreCase);
        return new ProjectedQueryable<TTarget>(this);
    }


    /// <summary>限制返回记录数，保留显式分页意图。</summary>
    public OrmQueryableProvider<T> Take(int count)
    {
        if (count < 0)
            throw new ArgumentOutOfRangeException(nameof(count), count, "Take count cannot be negative.");
        _take = count;
        _explicitTake = count;
        _explicitPaging = true;
        return this;
    }

    /// <summary>跳过指定记录数，保留显式分页意图。</summary>
    public OrmQueryableProvider<T> Skip(int count)
    {
        if (count < 0)
            throw new ArgumentOutOfRangeException(nameof(count), count, "Skip count cannot be negative.");
        _skip = count;
        _explicitSkip = count;
        _explicitPaging = true;
        return this;
    }

    /// <summary>
    /// 构建SELECT SQL语句
    /// </summary>
    /// <param name="countOnly">是否仅构建COUNT查询</param>
    /// <returns>SQL语句和参数字典</returns>
    /// <remarks>为常见短查询预留缓冲，复杂查询按实际长度扩展，避免每次固定分配一千个字符。</remarks>
    protected virtual (string Sql, Dictionary<string, object?> Parameters) BuildSelectSql(bool countOnly = false)
    {
        var sb = new StringBuilder(256);
        var effectiveEntityInfo = GetEffectiveEntityInfo();

        if (countOnly)
        {
            BuildCountSelectSql(sb, effectiveEntityInfo);
        }
        else if (_aggregateFunction != null)
        {
            BuildAggregateSelectSql(sb, effectiveEntityInfo);
        }
        else
        {
            BuildNormalSelectSql(sb, effectiveEntityInfo);
        }

        var countEmbedsWhere = countOnly && _useDistinct && (_selectColumns == null || _selectColumns.Count != 1);
        if (!countEmbedsWhere)
            AppendWhereClauses(sb);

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
            if (!_entityInfo.ParameterColumnKeys.TryGetValue(columnName, out var col))
                throw new InvalidOperationException($"Column {columnName} is not mapped to any property");

            if (_aggregateFunction == "AVG" && IsInteger(col.PropertyType))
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

    /// <summary>
    /// 构建普通查询的计数SQL，确保Distinct状态参与计数语义。
    /// </summary>
    private void BuildCountSelectSql(StringBuilder sb, EntityInfo effectiveEntityInfo)
    {
        if (!_useDistinct)
        {
            sb.Append("SELECT COUNT(*) FROM ");
            sb.Append(_dbProvider.QuoteName(effectiveEntityInfo.TableName));
            return;
        }

        var columns = ResolveSelectColumns();
        if (columns.Count == 1)
        {
            var columnName = _dbProvider.QuoteName(columns[0].ColumnName);
            sb.Append("SELECT COUNT(DISTINCT ");
            sb.Append(columnName);
            sb.Append(") + CASE WHEN COUNT(*) > COUNT(");
            sb.Append(columnName);
            sb.Append(") THEN 1 ELSE 0 END FROM ");
            sb.Append(_dbProvider.QuoteName(effectiveEntityInfo.TableName));
            return;
        }

        sb.Append("SELECT COUNT(*) FROM (SELECT DISTINCT ");
        AppendColumnList(sb, columns);
        sb.Append(" FROM ");
        sb.Append(_dbProvider.QuoteName(effectiveEntityInfo.TableName));
        AppendWhereClauses(sb);
        sb.Append(") AS _distinct_count");
    }

    /// <summary>投影、去重与普通查询共用外层 SQL 缓冲，标识符直接转义写入，避免逐列和主体字符串复制。</summary>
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
                if (!_entityInfo.ParameterColumnKeys.TryGetValue(mapping.SourceProperty, out var col))
                    throw new InvalidOperationException($"Column {mapping.SourceProperty} is not mapped to any property");
                _dbProvider.AppendQuotedName(sb, col.ColumnName);
                if (!string.Equals(col.ColumnName, mapping.TargetProperty, StringComparison.OrdinalIgnoreCase))
                {
                    sb.Append(" AS ");
                    _dbProvider.AppendQuotedName(sb, mapping.TargetProperty);
                }
            }
            sb.Append(" FROM ");
            _dbProvider.AppendQuotedName(sb, effectiveEntityInfo.TableName);
        }
        else
        {
            if (_useDistinct)
            {
                var selectCols = ResolveSelectColumns();
                sb.Append("SELECT DISTINCT ");
                for (int i = 0; i < selectCols.Count; i++)
                {
                    if (i > 0) sb.Append(", ");
                    _dbProvider.AppendQuotedName(sb, selectCols[i].ColumnName);
                }
                sb.Append(" FROM ");
                _dbProvider.AppendQuotedName(sb, effectiveEntityInfo.TableName);
            }
            else
            {
                var selectCols = _selectColumns == null ? null : ResolveSelectColumns();
                _dbProvider.SqlBuilder.AppendSelectSql(sb, effectiveEntityInfo, selectCols);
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
            if (_entityInfo.ParameterColumnKeys.TryGetValue(columnName, out var col))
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

        AppendWhereClauses(innerSb);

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
            if (_entityInfo.ParameterColumnKeys.TryGetValue(columnName, out var col))
            {
                if (_aggregateFunction == "AVG" && IsInteger(col.PropertyType))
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



    /// <summary>执行查询并返回实体列表。</summary>
    public virtual Task<List<T>> ToListAsync(CancellationToken cancellationToken = default)
    {
        return ToListAsync(null, cancellationToken);
    }

    /// <summary>
    /// 执行查询返回列表（支持传入缓存的分表名称）
    /// </summary>
    internal async Task<List<T>> ToListAsync(IReadOnlyList<string>? cachedTableNames, CancellationToken cancellationToken = default)
    {
        if (_take == 0)
            return [];

        if (_splitTableContext.EnableCrossTable && (_splitTableService != null || _rowCountSplitTableService != null))
        {
            return await ToListWithSplitTableAsync(cachedTableNames, cancellationToken).ConfigureAwait(false);
        }

        var result = new List<T>();
        using var reader = await ToDatas(result, cancellationToken).ConfigureAwait(false);

        return result;
    }

    /// <summary>
    /// 跨分表查询（支持缓存表名，并在无全局合并需求时直接写入结果集合）
    /// </summary>
    private async Task<List<T>> ToListWithSplitTableAsync(IReadOnlyList<string>? cachedTableNames, CancellationToken cancellationToken)
    {
        var tableNames = cachedTableNames ?? await GetSplitTableNamesAsync(cancellationToken).ConfigureAwait(false);

        if (tableNames.Count == 0)
            return [];

        if (tableNames.Count == 1)
        {
            var queryable = CreateExecutionQuery(false);
            queryable._tableNameOverride = tableNames[0];
            return await queryable.ToListAsync(cancellationToken).ConfigureAwait(false);
        }

        return await ToListWithUnionAllAsync(tableNames, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>复制可继承的查询配置，分表路由由派生入口显式决定是否继承。</summary>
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
        target._whereSplitStart = _whereSplitStart;
        target._whereSplitEnd = _whereSplitEnd;
        target._explicitPaging = _explicitPaging;
        target._explicitSkip = _explicitSkip;
        target._explicitTake = _explicitTake;
        target.UseParameterized = UseParameterized;
    }

    /// <summary>通过所属方言工厂创建本次执行状态，物理表派生关闭跨表分派以避免递归。</summary>
    private OrmQueryableProvider<T> CreateExecutionQuery(bool includeSplitContext)
    {
        var target = _dbProvider.CreateQueryable<T>(_ado);
        CopyQueryState(target);
        target._tableNameOverride = _tableNameOverride;
        if (includeSplitContext)
        {
            target._splitTableContext = _splitTableContext;
            target._splitTableService = _splitTableService;
            target._rowCountSplitTableService = _rowCountSplitTableService;
        }
        return target;
    }

    private async Task<List<T>> ToListWithUnionAllAsync(IReadOnlyList<string> tableNames, CancellationToken cancellationToken)
    {
        var needPaging = _take.HasValue || _skip.HasValue;
        var hasOrderBy = _orderByClauses.Count > 0;

        // 优化：分页查询且表数量较多时，逐个表查询（最新表优先），
        // 避免 UNION ALL 所有历史分表导致的全表扫描
        // 注意：仅在没有 OrderBy 时使用此优化，因为 OrderBy 需要全局排序，
        // 逐表查询无法保证跨表的排序正确性
        if (needPaging && tableNames.Count > 1 && !hasOrderBy && !_useDistinct && _aggregateFunction == null)
        {
            return await ToListWithPaginatedTablesAsync(tableNames, cancellationToken).ConfigureAwait(false);
        }

        var unionSql = BuildUnionAllSql(tableNames, out var parameters);

        var result = new List<T>();
        using var reader = await ToDatasWithSql(unionSql, parameters, result, cancellationToken).ConfigureAwait(false);
        return result;
    }

    /// <summary>
    /// 浅页直接有界读取，深页复用各表计数定位起点，仅联合页面实际覆盖的分表。
    /// </summary>
    private async Task<List<T>> ToListWithPaginatedTablesAsync(IReadOnlyList<string> tableNames, CancellationToken cancellationToken, IReadOnlyList<int>? counts = null)
    {
        var skip = _skip ?? 0;
        var take = _take ?? int.MaxValue;
        if (take == 0 || tableNames.Count == 0)
            return [];
        if (counts == null && skip == 0 && take < int.MaxValue)
        {
            var rows = new List<T>();
            var tableQuery = CreateExecutionQuery(false);
            for (var index = 0; index < tableNames.Count && rows.Count < take; index++)
            {
                tableQuery._tableNameOverride = tableNames[index];
                tableQuery._take = take - rows.Count;
                using var tableReader = await tableQuery.ToDatas(rows, cancellationToken).ConfigureAwait(false);
            }
            return rows;
        }
        counts ??= await GetSplitTableCountsAsync(tableNames, cancellationToken).ConfigureAwait(false);
        var selected = new List<string>();
        var needed = take;
        var localSkip = skip;
        for (var index = 0; index < tableNames.Count; index++)
        {
            if (selected.Count == 0 && localSkip >= counts[index])
            {
                localSkip -= counts[index];
                continue;
            }
            selected.Add(tableNames[index]);
            needed -= Math.Max(0, counts[index] - (selected.Count == 1 ? localSkip : 0));
            if (needed <= 0)
                break;
        }
        if (selected.Count == 0)
            return [];
        var query = CreateExecutionQuery(false);
        query._skip = localSkip;
        var sql = query.BuildUnionAllSql(selected, out var parameters);
        var result = new List<T>();
        using var reader = await ToDatasWithSql(sql, parameters, result, cancellationToken).ConfigureAwait(false);
        return result;
    }

    /// <summary>各表计数直接追加到同一有界联合缓冲，分页落点和总数共用结果，避免逐表中间字符串。</summary>
    private async Task<IReadOnlyList<int>> GetSplitTableCountsAsync(IReadOnlyList<string> tables, CancellationToken cancellationToken)
    {
        var counts = new int[tables.Count];
        if (tables.Count == 0)
            return counts;
        var ordinal = 0;
        var sql = new StringBuilder();
        SplitTableSqlBuilder.AppendUnion(sql, _dbProvider, tables, (branch, table) =>
        {
            branch.Append("SELECT ").Append(ordinal++).Append(" AS table_ordinal, COUNT(*) AS cnt FROM ");
            _dbProvider.AppendQuotedName(branch, table);
            AppendWhereClauses(branch);
        });
        var command = ToSqlString(sql.ToString(), _whereParameters);
        using var reader = await _ado.ExecuteReaderAsync(command.Sql, command.Parameters, cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
            counts[Convert.ToInt32(reader.GetValue(0))] = Convert.ToInt32(reader.GetValue(1));
        return counts;
    }

    /// <summary>直接向外层缓冲追加有界联合关系，保留全局投影、排序和分页，避免逐表中间字符串。</summary>
    private string BuildUnionAllSql(IReadOnlyList<string> tableNames, out Dictionary<string, object?> parameters)
    {
        if (_aggregateFunction != null)
            return BuildSplitAggregateSql(tableNames, out parameters);
        parameters = new Dictionary<string, object?>(_whereParameters);
        var needPaging = _take.HasValue || _skip.HasValue;
        var orderBy = _orderByClauses.Count > 0 ? string.Join(", ", _orderByClauses) : null;
        var preserveTableOrder = needPaging && !_useDistinct && orderBy == null;
        var orderColumn = "__torm_split_order";
        while (_entityInfo.ColumnNameKeys.ContainsKey(orderColumn))
            orderColumn += "_";
        if (preserveTableOrder)
            orderBy = _dbProvider.QuoteName(orderColumn);
        else if (needPaging && _useDistinct && orderBy == null)
            orderBy = BuildDistinctPagingOrderByClause();
        var sql = new StringBuilder(_useDistinct ? "SELECT DISTINCT " : "SELECT ");
        AppendSelectColumns(sql);
        sql.Append(" FROM (");
        var ordinal = 0;
        SplitTableSqlBuilder.AppendUnion(sql, _dbProvider, tableNames, (branch, tableName) =>
        {
            branch.Append("SELECT ");
            for (var index = 0; index < _entityInfo.Columns.Count; index++)
            {
                if (index > 0)
                    branch.Append(", ");
                _dbProvider.AppendQuotedName(branch, _entityInfo.Columns[index].ColumnName);
            }
            if (preserveTableOrder)
                branch.Append(", ").Append(ordinal++).Append(" AS ").Append(_dbProvider.QuoteName(orderColumn));
            branch.Append(" FROM ");
            _dbProvider.AppendQuotedName(branch, tableName);
            AppendWhereClauses(branch);
        });
        if (tableNames.Count == 0)
        {
            sql.Append("SELECT ");
            for (var index = 0; index < _entityInfo.Columns.Count; index++)
            {
                if (index > 0)
                    sql.Append(", ");
                sql.Append(_dbProvider.SqlBuilder.GetEmptyColumnExpression(_entityInfo.Columns[index]))
                    .Append(" AS ").Append(_dbProvider.QuoteName(_entityInfo.Columns[index].ColumnName));
            }
            if (preserveTableOrder)
                sql.Append(", 0 AS ").Append(_dbProvider.QuoteName(orderColumn));
            sql.Append(" WHERE 1 = 0");
        }
        sql.Append(") AS _union_result ");
        if (needPaging)
            _dbProvider.SqlBuilder.AppendPageSql(sql, _take, _skip, orderBy);
        else if (orderBy != null)
            sql.Append("ORDER BY ").Append(orderBy);
        return sql.ToString();
    }

    /// <summary>先联合并应用显式分页、去重，再计算全局聚合，平均值由数据库按全部记录计算。</summary>
    private string BuildSplitAggregateSql(IReadOnlyList<string> tables, out Dictionary<string, object?> parameters)
    {
        var source = CreateExecutionQuery(false);
        source._aggregateFunction = null;
        source._projectionMappings = null;
        source._take = _explicitPaging ? _explicitTake : null;
        source._skip = _explicitPaging ? _explicitSkip : null;
        if (!_explicitPaging)
            source._orderByClauses.Clear();
        var input = source.BuildUnionAllSql(tables, out parameters);
        string column;
        if (_aggregateFunction == "COUNT" && (_selectColumns == null || _selectColumns.Count == 0))
            column = "*";
        else
        {
            if (_selectColumns?.Count != 1 || !_entityInfo.ParameterColumnKeys.TryGetValue(_selectColumns.First(), out var info))
                throw new InvalidOperationException("Aggregate query requires a single mapped column.");
            column = _dbProvider.QuoteName(info.ColumnName);
            if (_aggregateFunction == "AVG" && IsInteger(info.PropertyType))
                column = _dbProvider.GetCastToDoubleExpression(column);
        }
        return $"SELECT {_aggregateFunction}({column}) FROM ({input}) AS _torm_aggregate";
    }

    /// <summary>标量和投影共用真实的分表执行 SQL；空目录生成空关系而不访问逻辑主表。</summary>
    private async Task<(string Sql, Dictionary<string, object?> Parameters)> BuildExecutionSqlAsync(CancellationToken cancellationToken, IReadOnlyList<string>? tableNames = null)
    {
        if (_splitTableContext.EnableCrossTable && (_splitTableService != null || _rowCountSplitTableService != null))
        {
            var tables = tableNames ?? await GetSplitTableNamesAsync(cancellationToken).ConfigureAwait(false);
            var sql = BuildUnionAllSql(tables, out var parameters);
            return (sql, parameters);
        }
        return BuildSelectSql();
    }

    private void AppendSelectColumns(StringBuilder sb)
    {
        if (_projectionMappings != null && _projectionMappings.Count > 0)
        {
            for (int i = 0; i < _projectionMappings.Count; i++)
            {
                if (i > 0) sb.Append(", ");
                var mapping = _projectionMappings[i];
                if (!_entityInfo.ParameterColumnKeys.TryGetValue(mapping.SourceProperty, out var col))
                    throw new InvalidOperationException($"Column {mapping.SourceProperty} is not mapped to any property");
                sb.Append(_dbProvider.QuoteName(col.ColumnName));
                if (!string.Equals(col.ColumnName, mapping.TargetProperty, StringComparison.OrdinalIgnoreCase))
                {
                    sb.Append(" AS ");
                    sb.Append(_dbProvider.QuoteName(mapping.TargetProperty));
                }
            }
        }
        else if (_selectColumns != null)
        {
            var cols = ResolveSelectColumns();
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

    /// <summary>
    /// 按调用顺序解析属性名或数据库列名，并对未映射名称立即报错。
    /// </summary>
    private List<EntityColumnInfo> ResolveSelectColumns()
    {
        if (_selectColumns == null)
            return _entityInfo.Columns.ToList();

        var columns = new List<EntityColumnInfo>(_selectColumns.Count);
        foreach (var name in _selectColumns)
        {
            if (!_entityInfo.ParameterColumnKeys.TryGetValue(name, out var column))
                throw new InvalidOperationException($"Column {name} is not mapped to any property");
            columns.Add(column);
        }
        return columns;
    }

    /// <summary>
    /// 将列列表追加到SQL中。
    /// </summary>
    private void AppendColumnList(StringBuilder sb, IReadOnlyList<EntityColumnInfo> columns)
    {
        for (var i = 0; i < columns.Count; i++)
        {
            if (i > 0)
                sb.Append(", ");
            sb.Append(_dbProvider.QuoteName(columns[i].ColumnName));
        }
    }

    /// <summary>
    /// 为无显式排序的Distinct分页生成基于结果列的稳定排序，满足SQL Server约束并统一分页顺序。
    /// </summary>
    private string BuildDistinctPagingOrderByClause()
    {
        if (_projectionMappings is { Count: > 0 })
            return string.Join(", ", _projectionMappings.Select(mapping => _dbProvider.QuoteName(mapping.TargetProperty)));

        var columns = ResolveSelectColumns();
        return string.Join(", ", columns.Select(column => _dbProvider.QuoteName(column.ColumnName)));
    }

    /// <summary>分表取数直接填充最终参数数组，并由原包装器承担读取器及命令的释放。</summary>
    private async Task<DbDataReader> ToDatasWithSql(string sql, Dictionary<string, object?> parameters, List<T> result, CancellationToken cancellationToken)
    {
        var dbParameters = SqlParameterValues.CreateParameters(parameters, _ado,
            static (ado, name, value, _) => ado.CreateParameter(name, value));

        var reader = await _ado.ExecuteReaderAsync(sql, dbParameters, cancellationToken).ConfigureAwait(false);

        try
        {
            var valueReader = GetValueReader(reader);
            var columnMap = BuildReaderColumnMap(valueReader, _entityInfo.ColumnNameKeys);
            while (await valueReader.ReadAsync(cancellationToken).ConfigureAwait(false))
            {
                var entity = Activator.CreateInstance<T>();
                ReadEntity(valueReader, entity, columnMap);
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

            if (!_entityInfo.ParameterColumnKeys.TryGetValue(columnName, out var col)) continue;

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
        var context = _splitTableContext;
        if (_splitTableService != null && (_whereSplitStart.HasValue || _whereSplitEnd.HasValue))
        {
            var start = context.StartTime;
            var end = context.EndTime;
            if (_whereSplitStart.HasValue && (!start.HasValue || _whereSplitStart.Value > start.Value))
                start = _whereSplitStart;
            if (_whereSplitEnd.HasValue && (!end.HasValue || _whereSplitEnd.Value < end.Value))
                end = _whereSplitEnd;
            context = SplitTableContext.CrossTable(start, end);
        }
        return SplitTableResolver.GetSplitTableNamesAsync(
            GetTableName(), context, _splitTableService, _rowCountSplitTableService, _ado, cancellationToken);
    }

    /// <summary>
    /// 执行查询，返回HashSet；跨分表时直接消费逐行结果，避免中间 List。
    /// </summary>
    public virtual async Task<HashSet<T>> ToHashSetAsync(CancellationToken cancellationToken = default)
    {
        if (_take == 0)
            return [];

        if (_splitTableContext.EnableCrossTable && (_splitTableService != null || _rowCountSplitTableService != null))
        {
            var tableNames = await GetSplitTableNamesAsync(cancellationToken).ConfigureAwait(false);
            var splitResult = new HashSet<T>();
            await foreach (var item in ToAsyncEnumerableWithSplitTableAsync(tableNames, cancellationToken).ConfigureAwait(false))
            {
                splitResult.Add(item);
            }

            return splitResult;
        }

        var result = new HashSet<T>();
        using var reader = await ToDatas(result, cancellationToken).ConfigureAwait(false);

        return result;
    }

    /// <summary>
    /// 分页查询，返回带总数的分页结果
    /// </summary>
    /// <remarks>以长整数计算偏移；超过总数时直接返回空页，避免整数溢出及无效数据查询。</remarks>
    public virtual async Task<PagedList<T>> ToPageListAsync(int pageNumber, int pageSize, CancellationToken cancellationToken = default)
    {
        if (pageNumber < 1) pageNumber = 1;
        if (pageSize < 1) pageSize = 10;

        IReadOnlyList<string>? splitTableNames = null;
        if (_splitTableContext.EnableCrossTable && (_splitTableService != null || _rowCountSplitTableService != null))
        {
            splitTableNames = await GetSplitTableNamesAsync(cancellationToken).ConfigureAwait(false);
        }

        IReadOnlyList<int>? tableCounts = null;
        if (splitTableNames != null && _orderByClauses.Count == 0 && !_useDistinct && _aggregateFunction == null)
            tableCounts = await GetSplitTableCountsAsync(splitTableNames, cancellationToken).ConfigureAwait(false);
        var total = tableCounts != null ? tableCounts.Sum() : await CountAsync(splitTableNames, cancellationToken).ConfigureAwait(false);

        var offset = (pageNumber - 1L) * pageSize;
        List<T> records = [];
        if (offset < total)
        {
            var execution = CreateExecutionQuery(true);
            execution._skip = (int)offset;
            execution._take = pageSize;

            records = tableCounts != null
                ? await execution.ToListWithPaginatedTablesAsync(splitTableNames!, cancellationToken, tableCounts).ConfigureAwait(false)
                : await execution.ToListAsync(splitTableNames, cancellationToken).ConfigureAwait(false);
        }

        var pages = (int)System.Math.Ceiling(total / (double)pageSize);

        return new PagedList<T>
        {
            Current = pageNumber,
            Records = records,
            Size = pageSize,
            Total = total,
            Pages = pages,
            HasPrevPages = pageNumber > 1,
            HasNextPages = pageNumber < pages
        };
    }

    /// <summary>实体物化中断时释放读取器，成功时把释放责任交给上层调用作用域。</summary>
    private async Task<DbDataReader> ToDatas(ICollection<T> result, CancellationToken cancellationToken)
    {
        var (sql, parameters) = BuildSelectSql();
        var (sql1, parameters1) = ToSqlString(sql, parameters);

        var reader = await _ado.ExecuteReaderAsync(sql1, parameters1, cancellationToken).ConfigureAwait(false);
        try
        {
            var valueReader = GetValueReader(reader);
            var columnMap = BuildReaderColumnMap(valueReader, _entityInfo.ColumnNameKeys);
            while (await valueReader.ReadAsync(cancellationToken).ConfigureAwait(false))
            {
                var entity = Activator.CreateInstance<T>();
                ReadEntity(valueReader, entity, columnMap);
                result.Add(entity);
            }
            return reader;
        }
        catch
        {
            await reader.DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }
    /// <summary>执行查询并返回第一条记录，未命中时返回默认值。</summary>
    public virtual async Task<T?> FirstAsync(CancellationToken cancellationToken = default)
    {
        var execution = CreateExecutionQuery(true);
        execution._take = 1;
        return (await execution.ToListAsync(cancellationToken).ConfigureAwait(false)).FirstOrDefault();
    }

    /// <summary>执行查询并返回符合条件的记录数量。</summary>
    public virtual Task<int> CountAsync(CancellationToken cancellationToken = default)
    {
        return CountAsync(null, cancellationToken);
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
            var queryable = CreateExecutionQuery(false);
            queryable._tableNameOverride = tableNames[0];
            queryable.UseParameterized = UseParameterized;
            return await queryable.CountAsync(cancellationToken).ConfigureAwait(false);
        }

        var sb = new StringBuilder(Math.Max(128, Math.Min(tableNames.Count, 1000) * 80));
        if (_useDistinct)
        {
            sb.Append("SELECT COUNT(*) FROM (SELECT DISTINCT * FROM (");
            SplitTableSqlBuilder.AppendUnion(sb, _dbProvider, tableNames, (branch, tableName) =>
            {
                branch.Append("SELECT ");
                AppendSelectColumns(branch);
                branch.Append(" FROM ");
                _dbProvider.AppendQuotedName(branch, tableName);
                AppendWhereClauses(branch);
            });
            sb.Append(") AS _distinct_union) AS _distinct_count");
        }
        else
        {
            sb.Append("SELECT SUM(cnt) FROM (");
            SplitTableSqlBuilder.AppendUnion(sb, _dbProvider, tableNames, (branch, tableName) =>
            {
                branch.Append("SELECT COUNT(*) AS cnt FROM ");
                _dbProvider.AppendQuotedName(branch, tableName);
                AppendWhereClauses(branch);
            });
            sb.Append(") AS t");
        }

        var (sql, parameters) = ToSqlString(sb.ToString(), _whereParameters);
        var result = await _ado.ExecuteScalarAsync(sql, parameters, cancellationToken).ConfigureAwait(false);
        return Convert.ToInt32(result);
    }

    /// <summary>
    /// 直接追加 WHERE 及每个条件的独立括号，保留 AND/OR 优先级，避免枚举器和包装条件字符串分配。
    /// </summary>
    private void AppendWhereClauses(StringBuilder sb)
    {
        if (_whereClauses.Count == 0)
            return;

        sb.Append(" WHERE ");
        for (var index = 0; index < _whereClauses.Count; index++)
        {
            if (index > 0) sb.Append(" AND ");
            sb.Append('(');
            sb.Append(_whereClauses[index]);
            sb.Append(')');
        }
    }

    /// <summary>执行查询并判断是否存在符合条件的记录。</summary>
    public virtual async Task<bool> AnyAsync(CancellationToken cancellationToken = default)
    {
        if (_splitTableContext.EnableCrossTable && (_splitTableService != null || _rowCountSplitTableService != null))
        {
            return await AnyWithSplitTableAsync(null, cancellationToken).ConfigureAwait(false);
        }

        var (sql, parameters) = BuildAnySql();
        var (sql1, parameters1) = ToSqlString(sql, parameters);
        var result = await _ado.ExecuteScalarAsync(sql1, parameters1, cancellationToken).ConfigureAwait(false);
        return result != null && result != DBNull.Value;
    }

    /// <summary>查询指定列的最大值，空结果集返回空值。</summary>
    /// <typeparam name="TColumn">聚合列的 CLR 类型。</typeparam>
    /// <param name="columnSelector">聚合目标列。</param>
    /// <param name="cancellationToken">数据库读取取消令牌。</param>
    public async Task<TColumn?> MaxAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TColumn>(
        Expression<Func<T, TColumn>> columnSelector, CancellationToken cancellationToken = default) where TColumn : struct
    {
        var execution = CreateExecutionQuery(true);
        execution.Select(columnSelector).Max<TColumn>();
        var (projectionSql, projectionParameters) = await execution.BuildExecutionSqlAsync(cancellationToken).ConfigureAwait(false);
        var (sql, parameters) = ToSqlString(projectionSql, projectionParameters);
        var result = await _ado.ExecuteScalarAsync(sql, parameters, cancellationToken).ConfigureAwait(false);
        if (typeof(TColumn) == typeof(DateTime))
            return _dbProvider.DbBind.ConvertToClrValue(result, typeof(TColumn)) is TColumn time ? time : null;
        return result is null or DBNull ? null : result.ChangeTypeEx(typeof(TColumn)) is TColumn typed ? typed : null;
    }

    /// <summary>查询指定列的最小值，空结果集返回空值。</summary>
    /// <typeparam name="TColumn">聚合列的 CLR 类型。</typeparam>
    /// <param name="columnSelector">聚合目标列。</param>
    /// <param name="cancellationToken">数据库读取取消令牌。</param>
    public async Task<TColumn?> MinAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TColumn>(
        Expression<Func<T, TColumn>> columnSelector, CancellationToken cancellationToken = default) where TColumn : struct
    {
        var execution = CreateExecutionQuery(true);
        execution.Select(columnSelector).Min<TColumn>();
        var (projectionSql, projectionParameters) = await execution.BuildExecutionSqlAsync(cancellationToken).ConfigureAwait(false);
        var (sql, parameters) = ToSqlString(projectionSql, projectionParameters);
        var result = await _ado.ExecuteScalarAsync(sql, parameters, cancellationToken).ConfigureAwait(false);
        if (typeof(TColumn) == typeof(DateTime))
            return _dbProvider.DbBind.ConvertToClrValue(result, typeof(TColumn)) is TColumn time ? time : null;
        return result is null or DBNull ? null : result.ChangeTypeEx(typeof(TColumn)) is TColumn typed ? typed : null;
    }

    /// <summary>查询指定列的合计值，空结果集返回空值。</summary>
    /// <typeparam name="TColumn">聚合列的 CLR 类型。</typeparam>
    /// <param name="columnSelector">聚合目标列。</param>
    /// <param name="cancellationToken">数据库读取取消令牌。</param>
    public async Task<TColumn?> SumAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TColumn>(
        Expression<Func<T, TColumn>> columnSelector, CancellationToken cancellationToken = default) where TColumn : struct
    {
        var execution = CreateExecutionQuery(true);
        execution.Select(columnSelector).Sum<TColumn>();
        var (projectionSql, projectionParameters) = await execution.BuildExecutionSqlAsync(cancellationToken).ConfigureAwait(false);
        var (sql, parameters) = ToSqlString(projectionSql, projectionParameters);
        var result = await _ado.ExecuteScalarAsync(sql, parameters, cancellationToken).ConfigureAwait(false);
        return result is null or DBNull ? null : result.ChangeTypeEx(typeof(TColumn)) is TColumn typed ? typed : null;
    }

    /// <summary>存在性查询只请求一行，具体分页语法由实现库的 SQL 构建器提供。</summary>
    private (string Sql, Dictionary<string, object?> Parameters) BuildAnySql()
    {
        var effectiveEntityInfo = GetEffectiveEntityInfo();
        var sb = new StringBuilder(256);

        sb.Append("SELECT 1 FROM ");
        sb.Append(_dbProvider.QuoteName(effectiveEntityInfo.TableName));

        AppendWhereClauses(sb);

        _dbProvider.SqlBuilder.AppendPageSql(sb, 1, null, null);

        return (sb.ToString(), _whereParameters);
    }

    private async Task<bool> AnyWithSplitTableAsync(IReadOnlyList<string>? cachedTableNames, CancellationToken cancellationToken)
    {
        var tableNames = cachedTableNames ?? await GetSplitTableNamesAsync(cancellationToken).ConfigureAwait(false);

        if (tableNames.Count == 0)
            return false;
        var union = SplitTableSqlBuilder.BuildUnion(_dbProvider, tableNames, table =>
        {
            var branch = new StringBuilder("SELECT 1 AS exists_value FROM ").Append(_dbProvider.QuoteName(table));
            AppendWhereClauses(branch);
            return branch.ToString();
        });
        var sql = new StringBuilder("SELECT exists_value FROM (").Append(union).Append(") _torm_exists ");
        _dbProvider.SqlBuilder.AppendPageSql(sql, 1, null, null);
        var command = ToSqlString(sql.ToString(), _whereParameters);
        return await _ado.ExecuteScalarAsync(command.Sql, command.Parameters, cancellationToken).ConfigureAwait(false) is not null and not DBNull;
    }

    /// <summary>对查询结果去重。</summary>
    public OrmQueryableProvider<T> Distinct()
    {
        _useDistinct = true;
        return this;
    }





    /// <inheritdoc/>
    public (string Sql, Dictionary<string, object?> Parameters) ToSql()
    {
        if (_splitTableContext.EnableCrossTable)
            throw new InvalidOperationException("Split queries require ToSqlAsync to resolve physical tables.");
        return BuildSelectSql();
    }

    /// <summary>异步解析真实物理分表后预览实体、投影和聚合 SQL，不执行取数或修改查询；分页执行可采用等价的计数定位优化。</summary>
    public Task<(string Sql, Dictionary<string, object?> Parameters)> ToSqlAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return BuildExecutionSqlAsync(cancellationToken);
    }

    /// <summary>以物理表及完整主键续读，仅多取一行判断是否存在下一页；并发写入下不隐含跨页快照。</summary>
    /// <remarks>游标及主键统一使用 JSON 服务的类型元数据和转换规则。</remarks>
    public async Task<CursorPage<T>> ToCursorPageAsync(int pageSize, string? cursor = null, CancellationToken cancellationToken = default)
    {
        if (pageSize <= 0 || pageSize == int.MaxValue)
            throw new ArgumentOutOfRangeException(nameof(pageSize));
        if (_selectColumns != null || _projectionMappings != null || _useDistinct || _aggregateFunction != null ||
            _skip.HasValue || _take.HasValue || _orderByClauses.Count != 0 || _entityInfo.PrimaryKeys.Count == 0 || !UseParameterized)
            throw new InvalidOperationException("Cursor paging requires full entities, primary keys and its own table/key ordering.");
        cancellationToken.ThrowIfCancellationRequested();
        var signatureInput = _entityInfo.EntityType.FullName + "|" + _ado.ConnectionConfig.DatabaseType + "|" +
            _ado.ConnectionConfig.ConnectionString + "|" + GetTableName() + "|" + _splitTableContext.EnableCrossTable + "|" +
            _splitTableContext.StartTime?.Ticks + "|" + _splitTableContext.EndTime?.Ticks +
            "|" + string.Join("&", _whereClauses) + "|" + _whereParameters.ToSystemTextJsonString(false);
        var signature = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(signatureInput)));
        var position = DecodeCursor(cursor, signature);
        var tables = _splitTableContext.EnableCrossTable
            ? await GetSplitTableNamesAsync(cancellationToken).ConfigureAwait(false)
            : new[] { GetTableName() };
        var candidates = tables.Where(table => position == null || string.CompareOrdinal(table, position.Table) <= 0)
            .OrderByDescending(table => table, StringComparer.Ordinal).ToArray();
        if (candidates.Length == 0)
            return new CursorPage<T>([], null, false);
        var hidden = "__torm_cursor_table";
        while (_entityInfo.ColumnNameKeys.ContainsKey(hidden))
            hidden += "_";
        var extraParameters = new List<DbParameter>();
        var continuation = position == null ? null : BuildCursorPredicate(position, extraParameters);
        if (_whereParameters.Count + extraParameters.Count > _dbProvider.MaxParametersPerCommand)
            throw new InvalidOperationException("Cursor query exceeds the provider parameter budget.");
        var ordinal = 0;
        var union = SplitTableSqlBuilder.BuildUnion(_dbProvider, candidates, table =>
        {
            var branch = new StringBuilder("SELECT ");
            AppendSelectColumns(branch);
            branch.Append(", ").Append(ordinal++).Append(" AS ").Append(_dbProvider.QuoteName(hidden))
                .Append(" FROM ").Append(_dbProvider.QuoteName(table));
            AppendWhereClauses(branch);
            if (position != null && table == position.Table)
                branch.Append(_whereClauses.Count == 0 ? " WHERE " : " AND ").Append('(').Append(continuation).Append(')');
            return branch.ToString();
        });
        var sql = new StringBuilder("SELECT * FROM (").Append(union).Append(") _torm_cursor ");
        var ordering = _dbProvider.QuoteName(hidden) + ", " + string.Join(", ", _entityInfo.PrimaryKeys.Select(key => _dbProvider.QuoteName(key.ColumnName)));
        _dbProvider.SqlBuilder.AppendPageSql(sql, pageSize + 1, null, ordering);
        var command = ToSqlString(sql.ToString(), _whereParameters);
        var rows = new List<T>(Math.Min(pageSize, 1024));
        string? lastTable = null;
        var hasMore = false;
        using var reader = await _ado.ExecuteReaderAsync(command.Sql, [.. command.Parameters, .. extraParameters], cancellationToken).ConfigureAwait(false);
        var valueReader = GetValueReader(reader);
        var columnMap = BuildReaderColumnMap(valueReader, _entityInfo.ColumnNameKeys);
        while (await valueReader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            if (rows.Count == pageSize)
            {
                hasMore = true;
                break;
            }
            var entity = Activator.CreateInstance<T>();
            ReadEntity(valueReader, entity, columnMap);
            rows.Add(entity);
            lastTable = candidates[Convert.ToInt32(reader[hidden])];
        }
        string? next = null;
        if (hasMore)
        {
            var keys = _entityInfo.PrimaryKeys.Select(key =>
                key.PropertyInfo.GetValueFast(rows[^1])?.ToSystemTextJsonString(false) ?? "null").ToArray();
            var json = OrmCursorBufferPool.Shared.Get();
            try
            {
                new OrmCursorPosition(lastTable!, signature, keys).WriteSystemTextJson(json, false);
                next = Convert.ToBase64String(json.WrittenSpan);
            }
            finally
            {
                OrmCursorBufferPool.Shared.Return(json);
            }
        }
        return new CursorPage<T>(rows, next, hasMore);
    }

    /// <summary>令牌仅保存数据，不作为 SQL 文本；拒绝超长、损坏和属于其它查询的令牌。</summary>
    private OrmCursorPosition? DecodeCursor(string? cursor, string signature)
    {
        if (cursor == null)
            return null;
        try
        {
            if (cursor.Length > 32768)
                throw new FormatException();
            ReadOnlySpan<byte> json = Convert.FromBase64String(cursor);
            var position = json.FromSystemTextJsonString<OrmCursorPosition>();
            if (position == null || position.Signature != signature || string.IsNullOrWhiteSpace(position.Table) ||
                position.Keys == null || position.Keys.Length != _entityInfo.PrimaryKeys.Count)
                throw new FormatException();
            return position;
        }
        catch (Exception error) when (error is FormatException or JsonException)
        {
            throw new ArgumentException("Invalid cursor for the current query.", nameof(cursor), error);
        }
    }

    /// <summary>复合主键按字典顺序比较，全部值按映射类型还原并绑定参数，包含空二进制类型信息。</summary>
    private string BuildCursorPredicate(OrmCursorPosition position, List<DbParameter> parameters)
    {
        var terms = new List<string>();
        var equalities = new List<string>();
        for (var index = 0; index < _entityInfo.PrimaryKeys.Count; index++)
        {
            var key = _entityInfo.PrimaryKeys[index];
            object? value;
            try { value = position.Keys[index].FromSystemTextJsonString(key.PropertyType); }
            catch (JsonException error) { throw new ArgumentException("Invalid cursor key.", nameof(position), error); }
            if (value == null)
                throw new ArgumentException("Cursor primary keys cannot be null.", nameof(position));
            var name = _dbProvider.ParameterPrefix + "torm_cursor_" + index;
            while (ContainsParameterName(_whereParameters, name))
                name += "_";
            parameters.Add(_dbProvider.CreateParameter(name, _dbProvider.DbBind.ConvertParameterValue(value, key.PropertyType), key));
            var column = _dbProvider.QuoteName(key.ColumnName);
            terms.Add("(" + string.Join(" AND ", equalities.Append(column + " > " + name)) + ")");
            equalities.Add(column + " = " + name);
        }
        return string.Join(" OR ", terms);
    }

    /// <summary>驱动允许省略参数前缀，内部名称保守忽略大小写并同时避让两种写法，扫描不创建规范化字符串或集合。</summary>
    private bool ContainsParameterName(Dictionary<string, object?> parameters, string name)
    {
        if (parameters.Count == 0)
            return false;
        if (parameters.ContainsKey(name))
            return true;
        var prefix = _dbProvider.ParameterPrefix.AsSpan();
        var suffix = name.AsSpan(prefix.Length);
        foreach (var parameter in parameters)
        {
            var candidate = parameter.Key.AsSpan();
            if (candidate.StartsWith(prefix, StringComparison.Ordinal))
                candidate = candidate[prefix.Length..];
            if (candidate.Equals(suffix, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    /// <summary>
    /// 为当前结果集一次性解析列序号，映射仅在读取器作用域内使用，保留重复列及未映射列的处理顺序。
    /// </summary>
    protected (EntityColumnInfo? Column, Action<DbDataReader, object, int>? Read)[] BuildReaderColumnMap(DbDataReader reader, Dictionary<string, EntityColumnInfo> columnMap)
    {
        var columns = new (EntityColumnInfo? Column, Action<DbDataReader, object, int>? Read)[reader.FieldCount];
        for (var i = 0; i < columns.Length; i++)
        {
            if (columnMap.TryGetValue(reader.GetName(i), out var column))
                columns[i] = (column, _dbProvider.DbBind.CreateColumnReader(column, reader, i));
        }
        return columns;
    }

    /// <summary>在读取循环外取得实际驱动读取器，减少逐行转发；命令和读取器仍由原包装器统一释放。</summary>
    private static DbDataReader GetValueReader(DbDataReader reader) => reader is CommandBoundDbDataReader commandReader ? commandReader.ValueReader : reader;

    /// <summary>
    /// 根据当前结果集的固定列序号读取实体，所有值仍经过提供程序转换。
    /// </summary>
    /// <typeparam name="T1">实体类型</typeparam>
    /// <param name="reader">数据读取器</param>
    /// <param name="entity">实体对象</param>
    /// <param name="columnMap">列序号到实体列信息的映射</param>
    protected void ReadEntity<T1>(DbDataReader reader, T1 entity, (EntityColumnInfo? Column, Action<DbDataReader, object, int>? Read)[] columnMap)
    {
        reader = GetValueReader(reader);
        var dbBind = _dbProvider.DbBind;
        for (int i = 0; i < columnMap.Length; i++)
        {
            var col = columnMap[i].Column;
            if (col == null) continue;

            if (columnMap[i].Read is { } read)
            {
                read(reader, entity!, i);
                continue;
            }

            var rawValue = reader.GetValue(i);
            if (rawValue is DBNull) rawValue = null;
            var value = col.IsJson
                ? dbBind.DeserializeJsonValue(rawValue, col.PropertyType)
                : dbBind.ConvertToClrValue(rawValue, col.PropertyType);
            col.PropertyInfo.SetValueFast(entity, value);
        }
    }

    /// <summary>执行流式查询，按读取顺序逐行异步返回实体。</summary>
    public virtual async IAsyncEnumerable<T> ToAsyncEnumerable([EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        if (_take == 0)
            yield break;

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
        var valueReader = GetValueReader(reader);
        var columnMap = BuildReaderColumnMap(valueReader, _entityInfo.ColumnNameKeys);

        while (await valueReader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            var entity = Activator.CreateInstance<T>();
            ReadEntity(valueReader, entity, columnMap);
            yield return entity;
        }
    }

    /// <summary>
    /// 跨分表逐行读取结果；需要全局排序、分页或去重时通过 UNION 查询保持统一语义。
    /// </summary>
    private async IAsyncEnumerable<T> ToAsyncEnumerableWithSplitTableAsync(
        IReadOnlyList<string>? cachedTableNames,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var tableNames = cachedTableNames ?? await GetSplitTableNamesAsync(cancellationToken).ConfigureAwait(false);

        if (tableNames.Count == 0)
            yield break;

        var sql = BuildUnionAllSql(tableNames, out var parameters);
        await foreach (var item in ToAsyncEnumerableWithSql(sql, parameters, cancellationToken).ConfigureAwait(false))
            yield return item;
    }

    /// <summary>
    /// 使用给定SQL打开数据读取器并逐行转换为实体。
    /// </summary>
    private async IAsyncEnumerable<T> ToAsyncEnumerableWithSql(
        string sql,
        Dictionary<string, object?> parameters,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var (sql1, parameters1) = ToSqlString(sql, parameters);
        using var reader = await _ado.ExecuteReaderAsync(sql1, parameters1, cancellationToken).ConfigureAwait(false);
        var valueReader = GetValueReader(reader);
        var columnMap = BuildReaderColumnMap(valueReader, _entityInfo.ColumnNameKeys);

        while (await valueReader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            var entity = Activator.CreateInstance<T>();
            ReadEntity(valueReader, entity, columnMap);
            yield return entity;
        }
    }

    /// <summary>识别 AVG 需要转浮点计算的八种整数类型，不包括枚举和可空包装。</summary>
    private static bool IsInteger(Type type) => type == typeof(sbyte) || type == typeof(byte)
        || type == typeof(short) || type == typeof(ushort) || type == typeof(int) || type == typeof(uint)
        || type == typeof(long) || type == typeof(ulong);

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
            var dbParameters = SqlParameterValues.CreateParameters(parameters, _dbProvider,
                static (provider, name, value, _) => provider.CreateParameter(name, value));
            return (sql, dbParameters);
        }
        else
        {

            var formattedSql = SqlStringHelper.GetSqlString(_dbProvider.ParameterPrefix, sql, parameters, _dbProvider.DbBind);
            return (formattedSql, Array.Empty<DbParameter>());
        }
    }
}
