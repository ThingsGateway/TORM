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
public class OrmQueryableProvider<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T> : IOrmQueryable<T> where T : class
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
        _splitTableContext = SplitTableContext.CrossTable(startTime, endTime);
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

    private int whereIndex = 0;
    /// <inheritdoc/>
    public IOrmQueryable<T> Where(Expression<Func<T, bool>> expression)
    {
        if (expression == null) return this;
        var visitor = new ExpressionToSqlVisitor(_entityInfo, _dbProvider);
        var (sql, parameters) = visitor.Resolve(expression, ref whereIndex);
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

    private class ProjectedQueryable<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TTarget> : IProjectedQueryable<TTarget>
    {
        private readonly OrmQueryableProvider<T> _source;
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)]
        private readonly Type _targetType;

        public ProjectedQueryable(OrmQueryableProvider<T> source)
        {
            _source = source;
            _targetType = typeof(TTarget);
        }

        public IProjectedQueryable<TTarget> As(string tableName)
        {
            _source.As(tableName);
            return this;
        }

        public IProjectedQueryable<TTarget> Where(string whereClause, params (string ParameterName, object? ParameterValue)[] parameters)
        {
            _source.Where(whereClause, parameters);
            return this;
        }


        public IProjectedQueryable<TTarget> OrderBy(string orderByClause)
        {
            _source.OrderBy(orderByClause);
            return this;
        }

        public IProjectedQueryable<TTarget> OrderBy(IEnumerable<string> sortFields)
        {
            _source.OrderBy(sortFields);
            return this;
        }
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)]
        private Type castType;
        public IProjectedQueryable<TTarget> Cast([DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] Type type)
        {
            castType = type;
            return this;
        }

        public IProjectedQueryable<TTarget> OrderByDescending(string orderByClause)
        {
            _source.OrderByDescending(orderByClause);
            return this;
        }



        public IProjectedQueryable<TTarget> Take(int count)
        {
            _source.Take(count);
            return this;
        }

        public IProjectedQueryable<TTarget> Skip(int count)
        {
            _source.Skip(count);
            return this;
        }

        public IProjectedQueryable<TTarget> Distinct()
        {
            _source.Distinct();
            return this;
        }

        #region 聚合方法

        public IProjectedQueryable<TResult> Sum<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TResult>()
        {
            _source._aggregateFunction = "SUM";
            return new ProjectedQueryable<TResult>(_source);
        }

        public IProjectedQueryable<TResult> Avg<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TResult>()
        {
            _source._aggregateFunction = "AVG";
            return new ProjectedQueryable<TResult>(_source);
        }

        public IProjectedQueryable<TResult> Max<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TResult>()
        {
            _source._aggregateFunction = "MAX";
            return new ProjectedQueryable<TResult>(_source);
        }

        public IProjectedQueryable<TResult> Min<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TResult>()
        {
            _source._aggregateFunction = "MIN";
            return new ProjectedQueryable<TResult>(_source);
        }

        public IProjectedQueryable<int> Count()
        {
            _source._aggregateFunction = "COUNT";
            return new ProjectedQueryable<int>(_source);
        }

        #endregion

        /// <inheritdoc/>
        public (string Sql, Dictionary<string, object?> Parameters) ToSql()
        {
            return _source.BuildSelectSql();
        }


        public async Task<List<TTarget>> ToListAsync(CancellationToken cancellationToken = default)
        {

            var result = new List<TTarget>();

            using DbDataReader reader = await ToDatas(result, cancellationToken).ConfigureAwait(false);

            return result;
        }

        public async Task<HashSet<TTarget>> ToHashSetAsync(CancellationToken cancellationToken = default)
        {
            var result = new HashSet<TTarget>();

            using DbDataReader reader = await ToDatas(result, cancellationToken).ConfigureAwait(false);

            return result;
        }
        /// <summary>
        /// 分页查询，返回带总数的分页结果
        /// </summary>
        public async Task<PagedList<TTarget>> ToPageListAsync(int pageNumber, int pageSize, CancellationToken cancellationToken = default)
        {
            if (pageNumber < 1) pageNumber = 1;
            if (pageSize < 1) pageSize = 10;

            var total = await _source.CountAsync(cancellationToken).ConfigureAwait(false);

            var oldSkip = _source._skip;
            var oldTake = _source._take;
            try
            {
                _source._skip = (pageNumber - 1) * pageSize;
                _source._take = pageSize;

                var records = await ToListAsync(cancellationToken).ConfigureAwait(false);

                var pages = (int)System.Math.Ceiling(total / (double)pageSize);

                return new PagedList<TTarget>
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
                _source._skip = oldSkip;
                _source._take = oldTake;
            }
        }
        private async Task<DbDataReader> ToDatas(ICollection<TTarget> result, CancellationToken cancellationToken)
        {
            var (sql, parameters) = _source.BuildSelectSql();
            var (sql1, parameters1) = _source.ToSqlString(sql, parameters);
            var reader = await _source._ado.ExecuteReaderAsync(sql1, parameters1, cancellationToken).ConfigureAwait(false);
            if (_source._selectColumns?.Count == 1 && _source._projectionMappings == null)
            {
                // 直接返回单列值
                while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
                {
                    var entity = reader.GetValue(0)!;
                    var targetType = castType ?? _targetType;
                    if (targetType != null && entity.GetType() != targetType)
                        entity = entity.ChangeTypeEx(targetType);
                    result.Add((TTarget)entity!);
                }
                return reader;
            }
            else
            {
                // 为 TTarget 生成 columnMap
                var targetEntityInfo = EntityInfo.GetEntityInfo<TTarget>();
                Dictionary<string, EntityColumnInfo> columnMap;

                if (_source._projectionMappings != null)
                {
                    // 使用投影映射中的目标属性名来构建 columnMap
                    // SQL 中已经使用了别名，所以数据库返回的列名是目标属性名
                    columnMap = targetEntityInfo.Columns
                        .Where(c => _source._projectionMappings.Any(m => m.TargetProperty.Equals(c.PropertyName, StringComparison.OrdinalIgnoreCase)))
                        .ToDictionary(c => c.PropertyName, c => c, StringComparer.OrdinalIgnoreCase);
                }
                else if (_source._selectColumns != null)
                {
                    columnMap = targetEntityInfo.Columns
                    .Where(c => _source._selectColumns.Contains(c.PropertyName))
                    .ToDictionary(c => c.ColumnName, c => c, StringComparer.OrdinalIgnoreCase);
                }
                else
                {
                    columnMap = targetEntityInfo.ColumnNameKeys;
                }

                while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
                {
                    var entity = Activator.CreateInstance<TTarget>();
                    _source.ReadEntity(reader, entity, columnMap);  // 仍然调用 ReadEntity
                    result.Add(entity);
                }
            }

            return reader;
        }

        public async Task<TTarget?> FirstAsync(CancellationToken cancellationToken = default)
        {
            _source._take = 1;
            return (await ToListAsync(cancellationToken).ConfigureAwait(false)).FirstOrDefault();
        }

        public virtual async IAsyncEnumerable<TTarget> ToAsyncEnumerable([EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            var (sql, parameters) = _source.BuildSelectSql();
            var (sql1, parameters1) = _source.ToSqlString(sql, parameters);
            using var reader = await _source._ado.ExecuteReaderAsync(sql1, parameters1, cancellationToken).ConfigureAwait(false);
            if (_source._selectColumns?.Count == 1 && _source._projectionMappings == null)
            {
                // 直接返回单列值
                while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
                {
                    var entity = reader.GetValue(0)!;
                    var targetType = castType ?? _targetType;
                    if (targetType != null && entity.GetType() != targetType)
                        entity = entity.ChangeTypeEx(targetType);
                    yield return (TTarget)entity;
                }
            }
            else
            {
                // 为 TTarget 生成 columnMap
                var targetEntityInfo = EntityInfo.GetEntityInfo<TTarget>();
                Dictionary<string, EntityColumnInfo> columnMap;

                if (_source._projectionMappings != null)
                {
                    // 使用投影映射中的目标属性名来构建 columnMap
                    // SQL 中已经使用了别名，所以数据库返回的列名是目标属性名
                    columnMap = targetEntityInfo.Columns
                        .Where(c => _source._projectionMappings.Any(m => m.TargetProperty.Equals(c.PropertyName, StringComparison.OrdinalIgnoreCase)))
                        .ToDictionary(c => c.PropertyName, c => c, StringComparer.OrdinalIgnoreCase);
                }
                else if (_source._selectColumns != null)
                {
                    columnMap = targetEntityInfo.Columns
                    .Where(c => _source._selectColumns.Contains(c.PropertyName))
                    .ToDictionary(c => c.ColumnName, c => c, StringComparer.OrdinalIgnoreCase);
                }
                else
                {
                    columnMap = targetEntityInfo.ColumnNameKeys;
                }

                while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
                {
                    var entity = Activator.CreateInstance<TTarget>();
                    _source.ReadEntity(reader, entity, columnMap);  // 仍然调用 ReadEntity
                    yield return entity;
                }
            }


        }

    }

    /// <inheritdoc/>
    public IOrmQueryable<T> Take(int count)
    {
        _take = count;
        return this;
    }

    /// <inheritdoc/>
    public IOrmQueryable<T> Skip(int count)
    {
        _skip = count;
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
                    throw new InvalidOperationException($"列 {columnName} 未映射到任何属性");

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
                throw new InvalidOperationException("聚合查询只能对单列进行操作，请使用 Select 选择单个列");
            }

            sb.Append(") FROM ");
            sb.Append(_dbProvider.QuoteName(effectiveEntityInfo.TableName));
        }
        else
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

        if (_whereClauses.Count > 0)
        {
            sb.Append(" WHERE ");
            sb.AppendJoin(" AND ", _whereClauses.Select(w => $"({w})"));
        }

        if (!countOnly && _aggregateFunction == null)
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

        return (sb.ToString(), _whereParameters);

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
        var result = new List<T>();

        var needPaging = _take.HasValue || _skip.HasValue;
        var hasOrderBy = _orderByClauses.Count > 0;

        foreach (var tableName in tableNames)
        {
            try
            {
                var queryable = new OrmQueryableProvider<T>(_ado, _dbProvider);
                queryable._whereClauses.AddRange(_whereClauses);
                foreach (var param in _whereParameters)
                {
                    queryable._whereParameters.Add(param.Key, param.Value);
                }
                queryable._orderByClauses.AddRange(_orderByClauses);
                queryable._selectColumns = _selectColumns;
                queryable._projectionMappings = _projectionMappings;
                queryable._tableNameOverride = tableName;
                queryable._useDistinct = _useDistinct;
                queryable._aggregateFunction = _aggregateFunction;

                if (needPaging && hasOrderBy)
                {
                    var skip = _skip ?? 0;
                    var take = _take ?? int.MaxValue;
                    queryable._skip = 0;
                    queryable._take = skip + take;
                }
                else if (needPaging)
                {
                    queryable._skip = _skip;
                    queryable._take = _take;
                }

                var items = await queryable.ToListAsync(cancellationToken).ConfigureAwait(false);
                result.AddRange(items);
            }
            catch
            {
            }
        }

        if (needPaging && hasOrderBy && result.Count > 0)
        {
            result = ApplyInMemorySortingAndPaging(result);
        }

        return result;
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
    private async Task<IReadOnlyList<string>> GetSplitTableNamesAsync(CancellationToken cancellationToken)
    {
        var result = new List<string>();
        var baseTableName = GetTableName();

        if (_rowCountSplitTableService != null && _splitTableService != null)
        {
            var timeTables = await GetTimeTablesAsync(baseTableName, cancellationToken).ConfigureAwait(false);

            foreach (var timeTable in timeTables)
            {
                var rowTables = await _rowCountSplitTableService.GetTableNamesAsync(timeTable, _ado, cancellationToken).ConfigureAwait(false);
                result.AddRange(rowTables);
            }
        }
        else if (_rowCountSplitTableService != null)
        {
            var tables = await _rowCountSplitTableService.GetTableNamesAsync(baseTableName, _ado, cancellationToken).ConfigureAwait(false);
            result.AddRange(tables);
        }
        else if (_splitTableService != null && _splitTableContext.StartTime.HasValue && _splitTableContext.EndTime.HasValue)
        {
            var tables = await GetTimeTablesAsync(baseTableName, cancellationToken).ConfigureAwait(false);
            result.AddRange(tables);
        }
        else
        {
            result.Add(baseTableName);
        }

        return result;
    }

    private async Task<IReadOnlyList<string>> GetTimeTablesAsync(string baseTableName, CancellationToken cancellationToken)
    {
        if (!_splitTableContext.StartTime.HasValue || !_splitTableContext.EndTime.HasValue)
            return [baseTableName];

        var startTime = _splitTableContext.StartTime.Value;
        var endTime = _splitTableContext.EndTime.Value;

        if (startTime == DateTime.MinValue)
        {
            return await GetExistingTablesByEndTimeAsync(baseTableName, endTime, cancellationToken).ConfigureAwait(false);
        }

        return _splitTableService!.GetTableNames(baseTableName, startTime, endTime);
    }

    private async Task<IReadOnlyList<string>> GetExistingTablesByEndTimeAsync(string baseTableName, DateTime endTime, CancellationToken cancellationToken)
    {
        using var dbProvider = DbProviderFactory.Create(_ado.ConnectionConfig.DatabaseType);
        var dbMaintenance = dbProvider.CreateDbMaintenance(_ado);

        if (dbMaintenance == null)
        {
            return [baseTableName];
        }

        var pattern = $"{baseTableName}_%";
        var allTables = await dbMaintenance.GetTableNamesByPatternAsync(pattern, cancellationToken).ConfigureAwait(false);

        if (allTables.Count == 0)
        {
            return [baseTableName];
        }

        var result = new List<string>();
        foreach (var tableName in allTables)
        {
            if (_splitTableService!.TryParseTableTime(tableName, baseTableName, out var tableTime) && tableTime.HasValue)
            {
                if (tableTime.Value <= endTime)
                {
                    result.Add(tableName);
                }
            }
            else
            {
                result.Add(tableName);
            }
        }

        return result.Count > 0 ? result : [baseTableName];
    }

    /// <summary>
    /// 执行查询，返回HashSet
    /// </summary>
    public virtual async Task<HashSet<T>> ToHashSetAsync(CancellationToken cancellationToken = default)
    {
        var result = new HashSet<T>();
        using var reader = await ToDatas(result, cancellationToken).ConfigureAwait(false);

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
        return Convert.ToInt32(result);
    }

    /// <summary>
    /// 跨分表统计数量（优化版：支持传入缓存的分表名称，避免重复查询）
    /// </summary>
    private async Task<int> CountWithSplitTableAsync(IReadOnlyList<string>? cachedTableNames, CancellationToken cancellationToken)
    {
        var tableNames = cachedTableNames ?? await GetSplitTableNamesAsync(cancellationToken).ConfigureAwait(false);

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
    /// <param name="Sql">SQL语句</param>
    /// <param name="Parameters">参数字典</param>
    /// <returns>SQL字符串和参数数组</returns>
    public (string Sql, DbParameter[] Parameters) ToSqlString(string Sql, Dictionary<string, object?> Parameters)
    {

        if (UseParameterized)
        {
            var dbParameters = Parameters.Select(p => _dbProvider.CreateParameter(p.Key, p.Value ?? DBNull.Value)).ToArray();
            return (Sql, dbParameters);
        }
        else
        {

            var sql = SqlStringHelper.GetSqlString(_dbProvider.ParameterPrefix, Sql, Parameters);
            return (sql, Array.Empty<DbParameter>());
        }
    }
}
