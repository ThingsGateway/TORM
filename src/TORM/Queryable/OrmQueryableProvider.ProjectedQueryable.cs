

using System.Data.Common;
using System.Runtime.CompilerServices;

namespace TORM;

public partial class OrmQueryableProvider<T> where T : class
{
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
            return _source.ToSql();
        }

        /// <summary>保留当前投影及聚合配置，只异步解析物理数据源。</summary>
        public Task<(string Sql, Dictionary<string, object?> Parameters)> ToSqlAsync(CancellationToken cancellationToken = default)
            => _source.ToSqlAsync(cancellationToken);


        public async Task<List<TTarget>> ToListAsync(CancellationToken cancellationToken = default)
        {
            if (_source._take == 0)
                return [];

            var result = new List<TTarget>();

            using DbDataReader reader = await ToDatas(result, cancellationToken).ConfigureAwait(false);

            return result;
        }

        public async Task<HashSet<TTarget>> ToHashSetAsync(CancellationToken cancellationToken = default)
        {
            if (_source._take == 0)
                return [];

            var result = new HashSet<TTarget>();

            using DbDataReader reader = await ToDatas(result, cancellationToken).ConfigureAwait(false);

            return result;
        }
        /// <summary>
        /// 分页查询，返回带总数的分页结果
        /// </summary>
        /// <remarks>普通投影只读取总数范围内的页；聚合沿用标量结果，所有路径均保留原分页状态。</remarks>
        public async Task<PagedList<TTarget>> ToPageListAsync(int pageNumber, int pageSize, CancellationToken cancellationToken = default)
        {
            if (pageNumber < 1) pageNumber = 1;
            if (pageSize < 1) pageSize = 10;

            var tables = _source._splitTableContext.EnableCrossTable
                ? await _source.GetSplitTableNamesAsync(cancellationToken).ConfigureAwait(false) : null;
            var total = await _source.CountAsync(tables, cancellationToken).ConfigureAwait(false);

            var oldSkip = _source._skip;
            var oldTake = _source._take;
            try
            {
                var records = new List<TTarget>();
                var offset = (pageNumber - 1L) * pageSize;
                var scalarAggregate = _source._aggregateFunction != null;
                if (scalarAggregate || offset < total)
                {
                    if (!scalarAggregate)
                    {
                        _source._skip = (int)offset;
                        _source._take = pageSize;
                    }
                    using var reader = await ToDatas(records, cancellationToken, tables).ConfigureAwait(false);
                }

                var pages = (int)System.Math.Ceiling(total / (double)pageSize);

                return new PagedList<TTarget>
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
            finally
            {
                _source._skip = oldSkip;
                _source._take = oldTake;
            }
        }
        /// <summary>投影分页复用物理目录并在循环外取得实际读取器；原包装器在转换、取消或消费完成后释放命令。</summary>
        private async Task<DbDataReader> ToDatas(ICollection<TTarget> result, CancellationToken cancellationToken, IReadOnlyList<string>? tables = null)
        {
            var (sql, parameters) = await _source.BuildExecutionSqlAsync(cancellationToken, tables).ConfigureAwait(false);
            var (sql1, parameters1) = _source.ToSqlString(sql, parameters);
            var reader = await _source._ado.ExecuteReaderAsync(sql1, parameters1, cancellationToken).ConfigureAwait(false);
            try
            {
                var valueReader = GetValueReader(reader);
                if (_source._selectColumns?.Count == 1 && (_source._projectionMappings == null || _source._projectionMappings.Count == 1 || _source._aggregateFunction != null) && IsScalarResultType())
                {
                    while (await valueReader.ReadAsync(cancellationToken).ConfigureAwait(false))
                    {
                        var entity = valueReader.GetValue(0)!;
                        if (entity is DBNull && _source._aggregateFunction is not null and not "COUNT")
                            continue;
                        var targetType = castType ?? _targetType;
                        if (targetType != null && (Nullable.GetUnderlyingType(targetType) ?? targetType) == typeof(DateTime))
                            entity = _source._dbProvider.DbBind.ConvertToClrValue(entity, targetType)!;
                        else if (targetType != null && entity.GetType() != targetType)
                            entity = entity.ChangeTypeEx(targetType);
                        result.Add((TTarget)entity!);
                    }
                }
                else
                {
                    var columnMap = _source.BuildReaderColumnMap(valueReader, BuildColumnMap());
                    while (await valueReader.ReadAsync(cancellationToken).ConfigureAwait(false))
                    {
                        var entity = Activator.CreateInstance<TTarget>();
                        _source.ReadEntity(valueReader, entity, columnMap);
                        result.Add(entity);
                    }
                }
                return reader;
            }
            catch
            {
                await reader.DisposeAsync().ConfigureAwait(false);
                throw;
            }
        }

        public async Task<TTarget?> FirstAsync(CancellationToken cancellationToken = default)
        {
            var oldTake = _source._take;
            try
            {
                _source._take = 1;
                return (await ToListAsync(cancellationToken).ConfigureAwait(false)).FirstOrDefault();
            }
            finally
            {
                _source._take = oldTake;
            }
        }

        /// <summary>流式投影在循环外取得实际读取器，使用列表相同的空聚合规则，并在退出枚举时释放原包装器。</summary>
        public virtual async IAsyncEnumerable<TTarget> ToAsyncEnumerable([EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            if (_source._take == 0)
                yield break;

            var (sql, parameters) = await _source.BuildExecutionSqlAsync(cancellationToken).ConfigureAwait(false);
            var (sql1, parameters1) = _source.ToSqlString(sql, parameters);
            using var reader = await _source._ado.ExecuteReaderAsync(sql1, parameters1, cancellationToken).ConfigureAwait(false);
            var valueReader = GetValueReader(reader);
            if (_source._selectColumns?.Count == 1 && (_source._projectionMappings == null || _source._projectionMappings.Count == 1 || _source._aggregateFunction != null) && IsScalarResultType())
            {
                while (await valueReader.ReadAsync(cancellationToken).ConfigureAwait(false))
                {
                    var entity = valueReader.GetValue(0)!;
                    if (entity is DBNull && _source._aggregateFunction is not null and not "COUNT")
                        continue;
                    var targetType = castType ?? _targetType;
                    if (targetType != null && (Nullable.GetUnderlyingType(targetType) ?? targetType) == typeof(DateTime))
                        entity = _source._dbProvider.DbBind.ConvertToClrValue(entity, targetType)!;
                    else if (targetType != null && entity.GetType() != targetType)
                        entity = entity.ChangeTypeEx(targetType);
                    yield return (TTarget)entity;
                }
            }
            else
            {
                var columnMap = _source.BuildReaderColumnMap(valueReader, BuildColumnMap());

                while (await valueReader.ReadAsync(cancellationToken).ConfigureAwait(false))
                {
                    var entity = Activator.CreateInstance<TTarget>();
                    _source.ReadEntity(valueReader, entity, columnMap);
                    yield return entity;
                }
            }
        }

        /// <summary>
        /// 根据投影或选择列构建结果集列名映射，避免每次读取时扫描目标实体全部列。
        /// </summary>
        private Dictionary<string, EntityColumnInfo> BuildColumnMap()
        {
            var targetEntityInfo = EntityInfo.GetEntityInfo<TTarget>();

            if (_source._projectionMappings != null)
            {
                var columnMap = new Dictionary<string, EntityColumnInfo>(_source._projectionMappings.Count, StringComparer.OrdinalIgnoreCase);
                foreach (var mapping in _source._projectionMappings)
                {
                    if (targetEntityInfo.ParameterColumnKeys.TryGetValue(mapping.TargetProperty, out var column))
                        columnMap.TryAdd(mapping.TargetProperty, column);
                }
                return columnMap;
            }
            else if (_source._selectColumns != null)
            {
                var columnMap = new Dictionary<string, EntityColumnInfo>(_source._selectColumns.Count, StringComparer.OrdinalIgnoreCase);
                foreach (var columnName in _source._selectColumns)
                {
                    if (targetEntityInfo.ParameterColumnKeys.TryGetValue(columnName, out var column))
                        columnMap.TryAdd(column.ColumnName, column);
                }
                return columnMap;
            }
            else
            {
                return targetEntityInfo.ColumnNameKeys;
            }
        }

        /// <summary>
        /// 判断当前投影目标是否适合直接读取单列标量。
        /// </summary>
        private bool IsScalarResultType()
        {
            var targetType = castType ?? _targetType;
            targetType = Nullable.GetUnderlyingType(targetType) ?? targetType;
            return targetType.IsPrimitive || targetType.IsEnum || targetType == typeof(string) ||
                targetType == typeof(decimal) || targetType == typeof(Guid) ||
                targetType == typeof(DateTime) || targetType == typeof(DateTimeOffset) ||
                targetType == typeof(TimeSpan) || targetType == typeof(DateOnly) ||
                targetType == typeof(TimeOnly) || targetType == typeof(object);
        }

    }
}
