//------------------------------------------------------------------------------
//  此代码版权声明为全文件覆盖，如有原作者特别声明，会在下方手动补充
//  此代码版权（除特别声明外的代码）归作者本人Diego所有
//  源代码使用协议遵循本仓库的开源协议及附加协议
//  Gitee源代码仓库：https://gitee.com/diego2098/ThingsGateway
//  Github源代码仓库：https://github.com/kimdiego2098/ThingsGateway
//  使用文档：https://thingsgateway.cn/
//  QQ群：605534569
//------------------------------------------------------------------------------

using System.Linq.Expressions;
using TouchSocket.Core;

namespace TORM;

/// <summary>
/// 插入或更新操作实现，先查询数据库判断记录是否存在，再分别执行INSERT和UPDATE
/// </summary>
public class SavableProvider<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T> : ISavable<T> where T : class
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
    public SavableProvider(IAdo ado, IDbProvider dbProvider, IEnumerable<T> entities)
    {
        _ado = ado;
        _dbProvider = dbProvider;
        _entityInfo = EntityInfo.GetEntityInfo<T>();
        _entities = entities;
    }

    /// <inheritdoc/>
    public ISavable<T> UpdateColumns(params string[] columns)
    {
        _updateColumns = new HashSet<string>(columns, StringComparer.OrdinalIgnoreCase);
        return this;
    }

    /// <inheritdoc/>
    public ISavable<T> UpdateColumns(Expression<Func<T, object>> expression)
    {
        _updateColumns = ExpressionHelper.ExtractPropertyNames(expression);
        return this;
    }

    /// <inheritdoc/>
    public ISavable<T> IgnoreColumns(params string[] columns)
    {
        _ignoreColumns = new HashSet<string>(columns, StringComparer.OrdinalIgnoreCase);
        return this;
    }

    /// <inheritdoc/>
    public ISavable<T> IgnoreColumns(Expression<Func<T, object>> expression)
    {
        _ignoreColumns = ExpressionHelper.ExtractPropertyNames(expression);
        return this;
    }

    /// <inheritdoc/>
    public ISavable<T> WhereColumns(params string[] columns)
    {
        _whereColumnNames = new HashSet<string>(columns, StringComparer.OrdinalIgnoreCase);
        return this;
    }
    /// <inheritdoc/>
    public ISavable<T> WhereColumns(HashSet<string> columns)
    {
        _whereColumnNames = columns;
        return this;
    }
    /// <inheritdoc/>
    public ISavable<T> WhereColumns(Expression<Func<T, object>> expression)
    {
        _whereColumnNames = ExpressionHelper.ExtractPropertyNames(expression);
        return this;
    }

    /// <inheritdoc/>
    public ISavable<T> As(string tableName)
    {
        _tableNameOverride = tableName;
        return this;
    }

    /// <inheritdoc/>
    public ISavable<T> BatchSize(int batchSize)
    {
        _batchSize = batchSize > 0 ? batchSize : null;
        return this;
    }

    /// <inheritdoc/>
    public ISavable<T> UseLegacyMode()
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
    protected virtual bool CanUseNativeUpsert()
    {
        if (_useLegacyMode)
            return false;

        var whereColumns = GetWhereColumns();
        var whereColumnNames = new HashSet<string>(whereColumns.Select(c => c.ColumnName), StringComparer.OrdinalIgnoreCase);

        foreach (var col in whereColumns)
        {
            if (col.IsPrimaryKey)
                continue;

            var hasUniqueIndex = _entityInfo.Indexes?.Any(idx =>
                idx.IsUnique &&
                whereColumnNames.IsSubsetOf(idx.Columns)) == true;

            if (!hasUniqueIndex)
                return false;
        }
        return true;
    }

    /// <inheritdoc/>
    public virtual async Task<(List<T> ToInsert, List<T> ToUpdate)> SplitAsync(
    CancellationToken cancellationToken = default)
    {
        var entityList = _entities as ICollection<T> ?? _entities.ToArray();
        if (entityList.Count == 0)
            return (new List<T>(), new List<T>());

        var whereColumns = GetWhereColumns();
        var existingKeys = await QueryExistingKeysAsync(whereColumns, cancellationToken)
            .ConfigureAwait(false);
        var toInsert = new List<T>(entityList.Count);
        var toUpdate = new List<T>(entityList.Count);

        foreach (var entity in entityList)
        {
            bool exists = false;

            foreach (var item in whereColumns)
            {
                var value = item.PropertyInfo.GetValueFast(entity);

                if (!existingKeys.TryGetValue(item.ColumnName, out var hashSet))
                    continue;

                if (value == null || value == DBNull.Value)
                {
                    if (hashSet.Contains(null!))
                        exists = true;
                }
                else if (hashSet.Contains(value))
                {
                    exists = true;
                }

                if (exists)
                    break;
            }

            if (exists)
                toUpdate.Add(entity);
            else
                toInsert.Add(entity);
        }

        return (toInsert, toUpdate);
    }

    /// <inheritdoc/>
    public virtual async Task<int> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        var (toInsert, toUpdate) = await SplitAsync(cancellationToken).ConfigureAwait(false);

        bool ownTransaction = _ado.Transaction == null;
        if (ownTransaction)
            await _ado.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        try
        {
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
            if (ownTransaction)
                await _ado.RollbackTransactionAsync(cancellationToken).ConfigureAwait(false);
            throw;
        }
    }

    /// <summary>
    /// 查询数据库中已存在的条件列值集合
    /// </summary>
    private async Task<Dictionary<string, HashSet<object>>> QueryExistingKeysAsync(IReadOnlyList<EntityColumnInfo> keyColumns, CancellationToken cancellationToken)
    {
        var connection = await _ado.GetOpenedConnectionAsync(cancellationToken).ConfigureAwait(false);

        Dictionary<string, HashSet<object>> existingSet = new();

        foreach (var item in keyColumns)
        {
            var ids = _entities.Select(e => item.PropertyInfo.GetValueFast(e)).Distinct().ToList();
            ConditionalModel conditionalModel = new();
            conditionalModel.FieldName = item.ColumnName;
            conditionalModel.FieldValue = ids;
            conditionalModel.ConditionalType = ConditionalType.In;
            var datas = await _dbProvider.CreateQueryable<T>(_ado).Where(conditionalModel.GetFilterLambda<T>()).Select<object>(item.ColumnName).Cast(item.PropertyType).ToHashSetAsync(cancellationToken).ConfigureAwait(false);

            existingSet.TryAdd(item.ColumnName, datas);
        }

        return existingSet;
    }

    /// <summary>
    /// 获取插入列
    /// </summary>
    protected EntityColumnInfo[] GetInsertColumns()
    {
        var columns = _entityInfo.Columns.AsEnumerable();
        columns = columns.Where(c => !c.IsIdentity);
        columns = columns.Where(c => !c.IsOnlyIgnoreInsert);
        if (_ignoreColumns != null)
            columns = columns.Where(c => !_ignoreColumns.Contains(c.PropertyName));
        return columns.ToArray();
    }

    /// <summary>
    /// 获取更新列
    /// </summary>
    protected IReadOnlyList<EntityColumnInfo>? GetUpdateColumns(EntityColumnInfo[] insertColumns)
    {
        if (_updateColumns != null)
        {
            var cols = insertColumns.Where(c => _updateColumns.Contains(c.PropertyName)).ToList();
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
    [UnconditionalSuppressMessage("Trimming", "IL2072", Justification = "<Pending>")]
    protected object? GetAopValue(T entity, EntityColumnInfo column, DataExecutingType dataExecutingType)
    {
        var value = column.PropertyInfo.GetValueFast(entity);
        if (_ado.Aop.OnDataExecuting != null)
        {
            var eventArgs = DataExecutingEventArgsPool.TryGet() ?? new DataExecutingEventArgs();
            eventArgs.Reset(entity, column, GetTableName(), dataExecutingType, value);
            _ado.Aop.OnDataExecuting?.Invoke(eventArgs);
            value = eventArgs.Value;
            eventArgs.Reset(default, default, default, default, default);
            DataExecutingEventArgsPool.TryPut(eventArgs);
        }
        var type = column.PropertyType;
        if (CanAssignValue(type, value))
        {
            column.PropertyInfo.SetValueFast(entity, value);
        }
        else if (value != null && value.GetType() != type)
        {
            column.PropertyInfo.SetValueFast(entity, value.ChangeTypeEx(type));
        }
        return value;
    }

    /// <summary>
    /// 判断值是否可以赋值给目标类型
    /// </summary>
    protected static bool CanAssignValue(Type targetType, object? value)
    {
        if (value == null)
            return !targetType.IsValueType || Nullable.GetUnderlyingType(targetType) != null;
        var actualType = Nullable.GetUnderlyingType(targetType) ?? targetType;
        return actualType.IsInstanceOfType(value);
    }
}
