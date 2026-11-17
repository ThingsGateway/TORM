

using System.Data.Common;
using System.Linq.Expressions;
using System.Text;

using TouchSocket.Core;

namespace TORM;

/// <summary>
/// 插入或更新操作实现，先查询数据库判断记录是否存在，再分别执行INSERT和UPDATE
/// </summary>
public class SavableProvider<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T> where T : class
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
    protected readonly EntityInfo _entityInfo;
    /// <summary>
    /// 实体列表
    /// </summary>
    protected readonly IEnumerable<T> _entities;
    /// <summary>
    /// 更新列
    /// </summary>
    protected HashSet<string>? _updateColumns;
    /// <summary>
    /// 忽略列
    /// </summary>
    protected HashSet<string>? _ignoreColumns;
    /// <summary>
    /// 条件列名
    /// </summary>
    protected HashSet<string>? _whereColumnNames;
    /// <summary>
    /// 表名覆盖
    /// </summary>
    protected string? _tableNameOverride;
    /// <summary>
    /// 批量大小
    /// </summary>
    protected int? _batchSize;
    /// <summary>
    /// 是否强制使用传统模式（先查询再操作）
    /// </summary>
    protected bool _useLegacyMode;
    /// <summary>显式启用物理分表保存后，原生单表 UPSERT 交由公共路由入口处理。</summary>
    protected bool _splitTableEnabled;
    /// <summary>时间策略与客户端其它写入入口保持一致。</summary>
    private ISplitTableService? _splitTableService;
    /// <summary>新增记录消费相同数据库协调域的容量租约。</summary>
    private IRowCountSplitTableService? _rowCountSplitTableService;
    /// <summary>所有目标表先准备完毕，再开启自有数据事务。</summary>
    private CodeFirstBase? _codeFirst;

    /// <summary>
    /// DataExecutingEventArgs对象池
    /// </summary>
    protected static ObjectPool<DataExecutingEventArgs> DataExecutingEventArgsPool = new();

    /// <summary>
    /// 构造函数
    /// </summary>
    /// <param name="ado">ADO操作对象</param>
    /// <param name="dbProvider">数据库提供程序</param>
    /// <param name="entities">实体集合</param>
    public SavableProvider(AdoProvider ado, IDbProvider dbProvider, IEnumerable<T> entities)
    {
        _ado = ado;
        _dbProvider = dbProvider;
        _entityInfo = EntityInfo.GetEntityInfo<T>();
        _entities = entities;
    }

    /// <summary>由客户端注入实际数据库的分表策略，物理单表实例不再次路由。</summary>
    internal SavableProvider<T> WithSplitTableServices(ISplitTableService? time, IRowCountSplitTableService? rows, CodeFirstBase? codeFirst)
    {
        _splitTableService = time;
        _rowCountSplitTableService = rows;
        _codeFirst = codeFirst;
        return this;
    }

    /// <summary>按时间及行数策略保存，先定位已有键，缺失输入使用插入容量租约；缺失策略时提前拒绝。</summary>
    public SavableProvider<T> SplitTable()
    {
        if (_splitTableService == null && _rowCountSplitTableService == null)
            throw new InvalidOperationException("No split-table strategy is configured for this entity.");
        _splitTableEnabled = true;
        return this;
    }

    /// <summary>指定更新列。</summary>
    public SavableProvider<T> UpdateColumns(params string[] columns)
    {
        _updateColumns = new HashSet<string>(columns, StringComparer.OrdinalIgnoreCase);
        return this;
    }

    /// <summary>通过表达式指定更新列。</summary>
    public SavableProvider<T> UpdateColumns(Expression<Func<T, object>> expression)
    {
        _updateColumns = ExpressionHelper.ExtractPropertyNames(expression);
        return this;
    }

    /// <summary>指定忽略列。</summary>
    public SavableProvider<T> IgnoreColumns(params string[] columns)
    {
        _ignoreColumns = new HashSet<string>(columns, StringComparer.OrdinalIgnoreCase);
        return this;
    }

    /// <summary>通过表达式指定忽略列。</summary>
    public SavableProvider<T> IgnoreColumns(Expression<Func<T, object>> expression)
    {
        _ignoreColumns = ExpressionHelper.ExtractPropertyNames(expression);
        return this;
    }

    /// <summary>指定存在性匹配列，替代默认主键匹配。</summary>
    public SavableProvider<T> WhereColumns(params string[] columns)
    {
        _whereColumnNames = new HashSet<string>(columns, StringComparer.OrdinalIgnoreCase);
        return this;
    }
    /// <summary>使用调用者提供的列集合判断记录是否存在，替代默认主键匹配。</summary>
    public SavableProvider<T> WhereColumns(HashSet<string> columns)
    {
        _whereColumnNames = columns;
        return this;
    }
    /// <summary>通过表达式指定存在性匹配列，替代默认主键匹配。</summary>
    public SavableProvider<T> WhereColumns(Expression<Func<T, object>> expression)
    {
        _whereColumnNames = ExpressionHelper.ExtractPropertyNames(expression);
        return this;
    }

    /// <summary>覆盖当前操作的物理表名。</summary>
    public SavableProvider<T> As(string tableName)
    {
        _tableNameOverride = tableName;
        return this;
    }

    /// <summary>设置批量保存的分批大小，非正值使用默认批次策略。</summary>
    public SavableProvider<T> BatchSize(int batchSize)
    {
        _batchSize = batchSize > 0 ? batchSize : null;
        return this;
    }

    /// <summary>强制使用先查询再分别插入或更新的模式，禁用原生 UPSERT。</summary>
    public SavableProvider<T> UseLegacyMode()
    {
        _useLegacyMode = true;
        return this;
    }

    /// <summary>
    /// 获取带有实际表名的EntityInfo（支持分表覆盖）
    /// </summary>
    protected EntityInfo GetEffectiveEntityInfo() => _tableNameOverride != null ? _entityInfo.WithTableName(_tableNameOverride) : _entityInfo;

    /// <summary>
    /// 获取实际操作的表名（支持分表覆盖）
    /// </summary>
    protected string GetTableName() => _tableNameOverride ?? _entityInfo.TableName;

    /// <summary>
    /// 获取用于判断记录是否存在的条件列，默认为主键列
    /// </summary>
    protected virtual IReadOnlyList<EntityColumnInfo> GetWhereColumns()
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
    /// 检测是否可以使用原生 UPSERT 语法
    /// </summary>
    /// <returns>true 表示可以使用原生 UPSERT，false 表示需要回退到先查询再操作</returns>
    /// <remarks>显式更新仅忽略插入列时必须回退，避免原生INSERT阶段覆盖数据库默认值。</remarks>
    protected virtual bool CanUseNativeUpsert()
    {
        if (_useLegacyMode)
            return false;

        if (_updateColumns != null && _entityInfo.Columns.Any(column => column.IsOnlyIgnoreInsert && _updateColumns.Contains(column.PropertyName)))
            return false;

        var whereColumns = GetWhereColumns();
        var whereColumnNames = new HashSet<string>(whereColumns.Select(c => c.ColumnName), StringComparer.OrdinalIgnoreCase);

        return HasExactUniqueConstraint(whereColumnNames);
    }

    /// <summary>
    /// 判断条件列是否精确匹配主键或唯一索引。
    /// </summary>
    protected bool HasExactUniqueConstraint(IReadOnlySet<string> whereColumnNames)
    {
        if (whereColumnNames.Count == 0)
            return false;

        var primaryKeyNames = new HashSet<string>(_entityInfo.PrimaryKeys.Select(c => c.ColumnName), StringComparer.OrdinalIgnoreCase);
        if (primaryKeyNames.Count > 0 && whereColumnNames.SetEquals(primaryKeyNames))
            return true;

        return _entityInfo.Indexes?.Any(idx =>
            idx.IsUnique &&
            whereColumnNames.SetEquals(idx.Columns)) == true;
    }

    /// <summary>查询数据库判断记录是否存在，将实体分为待插入和待更新两组。</summary>
    public virtual async Task<(List<T> ToInsert, List<T> ToUpdate)> SplitAsync(
    CancellationToken cancellationToken = default)
    {
        var entityList = _entities as ICollection<T> ?? _entities.ToArray();
        if (entityList.Count == 0)
            return (new List<T>(), new List<T>());

        if (_splitTableEnabled)
        {
            var routed = await RouteSplitEntitiesAsync(entityList as IReadOnlyList<T> ?? entityList.ToArray(), cancellationToken).ConfigureAwait(false);
            var matched = new HashSet<T>(routed.Values.SelectMany(group => group), ReferenceEqualityComparer.Instance);
            return (entityList.Where(item => !matched.Contains(item)).ToList(), entityList.Where(matched.Contains).ToList());
        }

        var whereColumns = GetWhereColumns();
        var existingKeys = await QueryExistingKeysAsync(whereColumns, entityList, cancellationToken)
            .ConfigureAwait(false);
        var toInsert = new List<T>(entityList.Count);
        var toUpdate = new List<T>(entityList.Count);

        foreach (var entity in entityList)
        {
            var key = CreateCompositeKey(entity, whereColumns);
            var exists = existingKeys.Contains(key);

            if (exists)
                toUpdate.Add(entity);
            else
                toInsert.Add(entity);
        }

        return (toInsert, toUpdate);
    }

    /// <summary>执行插入或更新，返回影响行数。</summary>
    /// <remarks>回退模式会把存在性查询和后续写入放在同一个事务快照中；失败后仅回滚仍活动的自有事务，避免覆盖提交失败的原始异常。</remarks>
    public virtual async Task<int> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        if (_splitTableEnabled)
            return await ExecuteSplitAsync(cancellationToken).ConfigureAwait(false);
        bool ownTransaction = _ado.Transaction == null;
        if (ownTransaction)
            await _ado.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var (toInsert, toUpdate) = await SplitAsync(cancellationToken).ConfigureAwait(false);
            int totalAffected = 0;

            if (toInsert.Count > 0)
            {
                var insertable = _dbProvider.CreateInsertable<T>(_ado, toInsert);
                if (_ignoreColumns != null)
                    insertable.IgnoreColumns(_ignoreColumns.ToArray());
                if (_tableNameOverride != null)
                    insertable.As(_tableNameOverride);

                insertable.BatchSize(_batchSize ?? 0);
                totalAffected += await insertable.ExecuteAsync(cancellationToken).ConfigureAwait(false);
            }

            if (toUpdate.Count > 0)
            {
                var updatable = _dbProvider.CreateUpdatable<T>(_ado, toUpdate);
                if (_updateColumns != null)
                    updatable.UpdateColumns(_updateColumns.ToArray());
                if (_ignoreColumns != null)
                    updatable.IgnoreColumns(_ignoreColumns.ToArray());
                if (_whereColumnNames != null)
                    updatable.WhereColumns(_whereColumnNames.ToArray());
                if (_tableNameOverride != null)
                    updatable.As(_tableNameOverride);
                updatable.BatchSize(_batchSize ?? 0);
                totalAffected += await updatable.ExecuteAsync(cancellationToken).ConfigureAwait(false);
            }

            if (ownTransaction)
                await _ado.CommitTransactionAsync(cancellationToken).ConfigureAwait(false);
            return totalAffected;
        }
        catch
        {
            if (ownTransaction && _ado.Transaction != null)
                await _ado.RollbackTransactionAsync(CancellationToken.None).ConfigureAwait(false);
            throw;
        }
    }

    /// <summary>使用数据库比较规则和当前物理目录判断存在性，不将日期或二进制主键转换为字符串。</summary>
    private Task<Dictionary<string, List<T>>> RouteSplitEntitiesAsync(IReadOnlyList<T> data, CancellationToken cancellationToken)
        => SplitTableEntityRouter.RouteSplitAsync(_entityInfo, _dbProvider, _ado, data, GetTableName(),
            SplitTableContext.CrossTable(), _splitTableService, _rowCountSplitTableService, cancellationToken,
            GetWhereColumns(), requireExistingKey: true);

    /// <summary>一次枚举输入，已有记录只更新目标表，新增记录统一准备、预留和提交。</summary>
    private async Task<int> ExecuteSplitAsync(CancellationToken cancellationToken)
    {
        var data = _entities as IReadOnlyList<T> ?? _entities.ToArray();
        if (data.Count == 0)
            return 0;
        var routed = await RouteSplitEntitiesAsync(data, cancellationToken).ConfigureAwait(false);
        var matched = new HashSet<T>(routed.Values.SelectMany(group => group), ReferenceEqualityComparer.Instance);
        var inserts = data.Where(item => !matched.Contains(item)).ToArray();
        var result = await SplitTableWriteExecutor.ExecuteAsync(_entityInfo, _ado, GetTableName(), inserts,
            _splitTableService, _rowCountSplitTableService, _codeFirst, async (chunk, table, token) =>
            {
                var insert = _dbProvider.CreateInsertable(_ado, chunk).As(table).BatchSize(_batchSize ?? 0);
                if (_ignoreColumns != null)
                    insert.IgnoreColumns(_ignoreColumns.ToArray());
                return new SplitTableWriteResult(await insert.ExecuteAsync(token).ConfigureAwait(false), 0);
            }, cancellationToken, async token =>
            {
                var affected = 0;
                foreach (var group in routed)
                {
                    var update = _dbProvider.CreateUpdatable(_ado, group.Value).As(group.Key).BatchSize(_batchSize ?? 0);
                    if (_updateColumns != null)
                        update.UpdateColumns(_updateColumns.ToArray());
                    if (_ignoreColumns != null)
                        update.IgnoreColumns(_ignoreColumns.ToArray());
                    if (_whereColumnNames != null)
                        update.WhereColumns(_whereColumnNames.ToArray());
                    affected += await update.ExecuteAsync(token).ConfigureAwait(false);
                }
                return affected;
            }).ConfigureAwait(false);
        return result.Affected;
    }

    /// <summary>
    /// 查询数据库中已存在的条件列值集合
    /// <para>优化策略：对每个条件列分别查询其 IN 值列表，但使用单次查询获取所有条件列的值。</para>
    /// </summary>
    private async Task<HashSet<object?[]>> QueryExistingKeysAsync(IReadOnlyList<EntityColumnInfo> keyColumns, ICollection<T> entityList, CancellationToken cancellationToken)
    {
        var existingKeys = new HashSet<object?[]>(CompositeKeyComparer.Instance);
        var effectiveEntityInfo = GetEffectiveEntityInfo();
        var sql = new StringBuilder(512);
        var parameters = new List<DbParameter>();

        sql.Append("SELECT ");
        for (int i = 0; i < keyColumns.Count; i++)
        {
            if (i > 0) sql.Append(", ");
            sql.Append(_dbProvider.QuoteName(keyColumns[i].ColumnName));
        }
        sql.Append(" FROM ");
        sql.Append(_dbProvider.QuoteName(effectiveEntityInfo.TableName));

        var whereClauses = new List<string>(keyColumns.Count);
        for (int i = 0; i < keyColumns.Count; i++)
        {
            var column = keyColumns[i];
            var values = entityList
                .Select(entity => column.PropertyInfo.GetValueFast(entity))
                .Distinct()
                .ToList();
            var hasNull = values.Any(value => value == null || value == DBNull.Value);
            var nonNullValues = values.Where(value => value != null && value != DBNull.Value).ToList();
            var columnClauses = new List<string>(2);

            if (nonNullValues.Count > 0)
            {
                var parameterNames = new string[nonNullValues.Count];
                for (int j = 0; j < nonNullValues.Count; j++)
                {
                    var parameterName = $"{_dbProvider.ParameterPrefix}k_{i}_{j}";
                    parameterNames[j] = parameterName;
                    var convertedValue = _dbProvider.DbBind.ConvertParameterValue(nonNullValues[j], column.PropertyType);
                    parameters.Add(_dbProvider.CreateParameter(parameterName, convertedValue ?? DBNull.Value));
                }

                columnClauses.Add($"{_dbProvider.QuoteName(column.ColumnName)} IN ({string.Join(", ", parameterNames)})");
            }

            if (hasNull)
            {
                columnClauses.Add($"{_dbProvider.QuoteName(column.ColumnName)} IS NULL");
            }

            if (columnClauses.Count > 0)
            {
                whereClauses.Add($"({string.Join(" OR ", columnClauses)})");
            }
        }

        if (whereClauses.Count > 0)
        {
            sql.Append(" WHERE ");
            sql.AppendJoin(" AND ", whereClauses);
        }

        using var reader = await _ado.ExecuteReaderAsync(sql.ToString(), parameters.ToArray(), cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            var key = new object?[keyColumns.Count];
            for (int i = 0; i < keyColumns.Count; i++)
            {
                var rawValue = await reader.IsDBNullAsync(i, cancellationToken).ConfigureAwait(false) ? null : reader.GetValue(i);
                key[i] = rawValue == null
                    ? null
                    : _dbProvider.DbBind.ConvertToClrValue(rawValue, keyColumns[i].PropertyType);
            }
            existingKeys.Add(key);
        }

        return existingKeys;
    }

    private static object?[] CreateCompositeKey(T entity, IReadOnlyList<EntityColumnInfo> keyColumns)
    {
        var key = new object?[keyColumns.Count];
        for (int i = 0; i < keyColumns.Count; i++)
        {
            var value = keyColumns[i].PropertyInfo.GetValueFast(entity);
            key[i] = value == DBNull.Value ? null : value;
        }
        return key;
    }

    private sealed class CompositeKeyComparer : IEqualityComparer<object?[]>
    {
        public static readonly CompositeKeyComparer Instance = new();

        public bool Equals(object?[]? x, object?[]? y)
        {
            if (ReferenceEquals(x, y))
                return true;
            if (x == null || y == null || x.Length != y.Length)
                return false;

            for (int i = 0; i < x.Length; i++)
            {
                if (x[i] is byte[] leftBytes && y[i] is byte[] rightBytes)
                {
                    if (!leftBytes.SequenceEqual(rightBytes))
                        return false;
                    continue;
                }

                if (!Equals(x[i], y[i]))
                    return false;
            }

            return true;
        }

        public int GetHashCode(object?[] obj)
        {
            var hashCode = new HashCode();
            foreach (var item in obj)
            {
                if (item is byte[] bytes)
                {
                    foreach (var value in bytes)
                    {
                        hashCode.Add(value);
                    }
                }
                else
                {
                    hashCode.Add(item);
                }
            }
            return hashCode.ToHashCode();
        }
    }

    /// <summary>
    /// 获取插入列
    /// </summary>
    protected EntityColumnInfo[] GetInsertColumns()
    {
        return InsertColumnResolver.Resolve(_entityInfo, _ignoreColumns);
    }

    /// <summary>
    /// 获取更新列
    /// </summary>
    protected IReadOnlyList<EntityColumnInfo>? GetUpdateColumns(EntityColumnInfo[] insertColumns)
    {
        if (_updateColumns != null)
        {
            var cols = _entityInfo.Columns
                .Where(column => !column.IsIdentity && !column.IsPrimaryKey && !column.IsOnlyIgnoreUpdate)
                .Where(column => _updateColumns.Contains(column.PropertyName))
                .Where(column => _ignoreColumns == null || !_ignoreColumns.Contains(column.PropertyName))
                .ToList();
            return cols.Count > 0 ? cols : null;
        }
        return null;
    }

    /// <summary>
    /// 获取转换后的值
    /// </summary>
    protected object GetConvertedValue(T entity, EntityColumnInfo column)
    {
        var value = GetAopValue(entity, column, DataExecutingType.Upsert);
        return column.IsJson
            ? _dbProvider.DbBind.SerializeJsonValue(value)
            : _dbProvider.DbBind.ConvertParameterValue(value, column.PropertyType);
    }

    /// <summary>
    /// 获取AOP处理后的值
    /// 注意：此方法会触发 OnDataExecuting AOP 回调，且回调中修改的值会写回原始实体对象
    /// </summary>
    protected object? GetAopValue(T entity, EntityColumnInfo column, DataExecutingType dataExecutingType)
    {
        return AopHelper.GetAopValue(entity, column, GetTableName(), dataExecutingType, null, _ado.Aop, DataExecutingEventArgsPool);
    }
}
