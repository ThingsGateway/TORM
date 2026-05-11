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
            if (_source._selectColumns?.Count == 1 && (_source._projectionMappings == null || _source._aggregateFunction != null))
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
            if (_source._selectColumns?.Count == 1 && (_source._projectionMappings == null || _source._aggregateFunction != null))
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
}
