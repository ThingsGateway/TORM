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
            return _source.BuildSelectSql();
        }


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
            var (sql, parameters) = await BuildExecutionSqlAsync(cancellationToken).ConfigureAwait(false);
            var (sql1, parameters1) = _source.ToSqlString(sql, parameters);
            var reader = await _source._ado.ExecuteReaderAsync(sql1, parameters1, cancellationToken).ConfigureAwait(false);
            // 单列选择：当 selectColumns 只有1列，且没有复杂投影映射或聚合函数时，直接读取第一列
            if (_source._selectColumns?.Count == 1 && (_source._projectionMappings == null || _source._projectionMappings.Count == 1 || _source._aggregateFunction != null) && IsScalarResultType())
            {
                while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
                {
                    var entity = reader.GetValue(0)!;
                    // 空表或空分组的 SUM/MAX/MIN/AVG 返回 NULL，按 SQL 语义保持无行，使 FirstAsync 返回可空默认值而不是 0。
                    if (entity is DBNull && _source._aggregateFunction is not null and not "COUNT")
                        continue;
                    var targetType = castType ?? _targetType;
                    if (targetType != null && entity.GetType() != targetType)
                        entity = entity.ChangeTypeEx(targetType);
                    result.Add((TTarget)entity!);
                }
                return reader;
            }
            else
            {
                var columnMap = BuildColumnMap();

                while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
                {
                    var entity = Activator.CreateInstance<TTarget>();
                    _source.ReadEntity(reader, entity, columnMap);
                    result.Add(entity);
                }
            }

            return reader;
        }

        /// <summary>
        /// 为投影查询生成单表或跨分表的统一SQL，保证排序、去重和分页只应用一次。
        /// </summary>
        private async Task<(string Sql, Dictionary<string, object?> Parameters)> BuildExecutionSqlAsync(CancellationToken cancellationToken)
        {
            if (_source._splitTableContext.EnableCrossTable && (_source._splitTableService != null || _source._rowCountSplitTableService != null))
            {
                var tableNames = await _source.GetSplitTableNamesAsync(cancellationToken).ConfigureAwait(false);
                if (tableNames.Count > 0)
                    return (_source.BuildUnionAllSql(tableNames, out var parameters), parameters);
            }

            return _source.BuildSelectSql();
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

        public virtual async IAsyncEnumerable<TTarget> ToAsyncEnumerable([EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            if (_source._take == 0)
                yield break;

            var (sql, parameters) = await BuildExecutionSqlAsync(cancellationToken).ConfigureAwait(false);
            var (sql1, parameters1) = _source.ToSqlString(sql, parameters);
            using var reader = await _source._ado.ExecuteReaderAsync(sql1, parameters1, cancellationToken).ConfigureAwait(false);
            // 单列选择：当 selectColumns 只有1列，且没有复杂投影映射或聚合函数时，直接读取第一列
            if (_source._selectColumns?.Count == 1 && (_source._projectionMappings == null || _source._projectionMappings.Count == 1 || _source._aggregateFunction != null) && IsScalarResultType())
            {
                while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
                {
                    var entity = reader.GetValue(0)!;
                    // 空表或空分组的 SUM/MAX/MIN/AVG 返回 NULL，按 SQL 语义保持无行，与 ToDatas 的聚合空集处理一致。
                    if (entity is DBNull && _source._aggregateFunction is not null and not "COUNT")
                        continue;
                    var targetType = castType ?? _targetType;
                    if (targetType != null && entity.GetType() != targetType)
                        entity = entity.ChangeTypeEx(targetType);
                    yield return (TTarget)entity;
                }
            }
            else
            {
                var columnMap = BuildColumnMap();

                while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
                {
                    var entity = Activator.CreateInstance<TTarget>();
                    _source.ReadEntity(reader, entity, columnMap);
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
