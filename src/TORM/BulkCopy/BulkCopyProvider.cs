

using System.Linq.Expressions;
using System.Data;

namespace TORM;

/// <summary>
/// 大数据批量操作基类，数据库特定实现需继承此类
/// </summary>
public abstract class BulkCopyProvider<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T> where T : class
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
    protected CodeFirstBase? _codeFirst;

    /// <summary>
    /// 构造函数
    /// </summary>
    /// <param name="ado">ADO操作对象</param>
    /// <param name="dbProvider">数据库提供程序</param>
    protected BulkCopyProvider(AdoProvider ado, IDbProvider dbProvider)
    {
        _ado = ado;
        _dbProvider = dbProvider;
        _entityInfo = EntityInfo.GetEntityInfo<T>();
    }

    /// <summary>
    /// 批量大小，默认100000
    /// </summary>
    public virtual int BatchSize { get; set; } = 100000;

    /// <summary>为支持行读取器的原生驱动提供单行缓冲；转换保留在当前数据库绑定器中。</summary>
    protected IDataReader CreateDataReader(IEnumerable<T> entities, IReadOnlyList<EntityColumnInfo> columns, CancellationToken cancellationToken)
        => new EntityBulkDataReader<T>(entities, columns, _dbProvider.DbBind, cancellationToken);

    /// <summary>临时列沿用 CodeFirst 的显式类型、JSON 和长度规则，避免批量更新或合并丢失字段精度。</summary>
    protected string GetTemporaryColumnDbType(EntityColumnInfo column)
    {
        var bind = _dbProvider.DbBind;
        var type = column.ColumnDataType != null ? bind.ResolveColumnDataType(column.ColumnDataType)
            : column.IsJson ? bind.GetJsonDbTypeName() : bind.GetDbTypeName(column.PropertyType);
        return column.PropertyType == typeof(string) && column.Length > 0 ? bind.ApplyStringLength(type, column.Length) : type;
    }

    /// <summary>
    /// 设置分表服务（内部使用）
    /// </summary>
    internal BulkCopyProvider<T> WithSplitTableServices(
        ISplitTableService? splitTableService,
        IRowCountSplitTableService? rowCountSplitTableService,
        CodeFirstBase? codeFirst)
    {
        _splitTableService = splitTableService;
        _rowCountSplitTableService = rowCountSplitTableService;
        _codeFirst = codeFirst;
        return this;
    }

    /// <summary>指定批量操作的物理表名，用于分表场景。</summary>
    public BulkCopyProvider<T> As(string tableName)
    {
        _tableNameOverride = tableName;
        return this;
    }

    /// <summary>根据实体时间字段和配置的行数上限路由到实际分表，支持两种策略组合。</summary>
    public BulkCopyProvider<T> SplitTable()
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

    /// <summary>指定批量更新或合并的更新列，合并新增记录仍写入全部可插入列。</summary>
    public BulkCopyProvider<T> UpdateColumns(params string[] columns)
    {
        _updateColumnNames = new HashSet<string>(columns, StringComparer.OrdinalIgnoreCase);
        return this;
    }

    /// <summary>通过表达式指定更新列，批量合并新增记录仍写入全部可插入列。</summary>
    public BulkCopyProvider<T> UpdateColumns(Expression<Func<T, object>> expression)
    {
        _updateColumnNames = ExpressionHelper.ExtractPropertyNames(expression);
        return this;
    }

    /// <summary>指定判断记录是否存在的条件列，替代默认主键匹配。</summary>
    public BulkCopyProvider<T> WhereColumns(params string[] columns)
    {
        _whereColumnNames = new HashSet<string>(columns, StringComparer.OrdinalIgnoreCase);
        return this;
    }

    /// <summary>通过表达式指定存在性条件列，替代默认主键匹配。</summary>
    public BulkCopyProvider<T> WhereColumns(Expression<Func<T, object>> expression)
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

    /// <summary>批量更新只传输匹配列和选定更新列，自增匹配键也必须进入临时表，未更新的大字段不读取或序列化。</summary>
    protected EntityColumnInfo[] GetUpdateSourceColumns(IReadOnlyList<EntityColumnInfo> keyColumns, IReadOnlyList<EntityColumnInfo> updateColumns)
    {
        var required = new HashSet<EntityColumnInfo>(keyColumns);
        required.UnionWith(updateColumns);
        return _entityInfo.Columns.Where(required.Contains).ToArray();
    }

    /// <summary>
    /// 获取批量插入使用的列，复用普通插入的忽略列语义。
    /// </summary>
    protected EntityColumnInfo[] GetInsertColumns() => InsertColumnResolver.Resolve(_entityInfo);

    /// <summary>
    /// 是否指定了自定义条件列
    /// </summary>
    protected bool HasCustomWhereColumns => _whereColumnNames != null;

    /// <summary>批量插入与普通插入共用容量和事务边界，保留提供程序的原生批量执行。</summary>
    protected async Task<int> BulkInsertWithSplitTableAsync(IEnumerable<T> entities, CancellationToken cancellationToken)
    {
        var data = entities as IReadOnlyList<T> ?? entities.ToArray();
        var result = await SplitTableWriteExecutor.ExecuteAsync(_entityInfo, _ado, GetTableName(), data,
            _splitTableService, _rowCountSplitTableService, _codeFirst, async (chunk, table, token) =>
            {
                var affected = await CreateInstanceForTable(table).BulkInsertAsync(chunk, token).ConfigureAwait(false);
                return new SplitTableWriteResult(affected, 0);
            }, cancellationToken).ConfigureAwait(false);
        return result.Affected;
    }

    /// <summary>批量更新和合并只修改首张匹配物理表；无匹配更新不启动空事务，只有合并需要分类未匹配的插入输入。</summary>
    protected async Task<int> BulkModifyWithSplitTableAsync(IEnumerable<T> entities, bool merge, CancellationToken cancellationToken)
    {
        var data = entities as IReadOnlyList<T> ?? entities.ToArray();
        if (data.Count == 0)
            return 0;
        var routed = await SplitTableEntityRouter.RouteSplitAsync(_entityInfo, _dbProvider, _ado, data,
            GetTableName(), SplitTableContext.CrossTable(null, null), _splitTableService, _rowCountSplitTableService,
            cancellationToken, GetWhereColumns(), requireExistingKey: merge).ConfigureAwait(false);
        var inserts = Array.Empty<T>();
        if (merge)
        {
            var matched = new HashSet<T>(ReferenceEqualityComparer.Instance);
            foreach (var group in routed.Values)
                matched.UnionWith(group);
            inserts = data.Where(item => !matched.Contains(item)).ToArray();
        }
        if (routed.Count == 0 && inserts.Length == 0)
            return 0;
        if (inserts.Length > 0)
        {
            var result = await SplitTableWriteExecutor.ExecuteAsync(_entityInfo, _ado, GetTableName(), inserts,
                _splitTableService, _rowCountSplitTableService, _codeFirst, async (chunk, table, token) =>
                {
                    var affected = await CreateInstanceForTable(table).BulkInsertAsync(chunk, token).ConfigureAwait(false);
                    return new SplitTableWriteResult(affected, 0);
                }, cancellationToken, async token =>
                {
                    var affected = 0;
                    foreach (var group in routed)
                        affected += await CreateInstanceForTable(group.Key).BulkUpdateAsync(group.Value, token).ConfigureAwait(false);
                    return affected;
                }).ConfigureAwait(false);
            return result.Affected;
        }
        var ownTransaction = _ado.Transaction == null;
        if (ownTransaction)
            await _ado.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var affected = 0;
            foreach (var group in routed)
                affected += await CreateInstanceForTable(group.Key).BulkUpdateAsync(group.Value, cancellationToken).ConfigureAwait(false);
            if (ownTransaction)
                await _ado.CommitTransactionAsync(cancellationToken).ConfigureAwait(false);
            return affected;
        }
        catch
        {
            if (ownTransaction && _ado.Transaction != null)
                await _ado.RollbackTransactionAsync(CancellationToken.None).ConfigureAwait(false);
            throw;
        }
    }

    /// <summary>
    /// 创建指定表名的实例（子类实现）
    /// </summary>
    protected abstract BulkCopyProvider<T> CreateInstanceForTable(string tableName);

    /// <summary>执行大数据批量插入，返回影响行数。</summary>
    public abstract Task<int> BulkInsertAsync(IEnumerable<T> entities, CancellationToken cancellationToken = default);

    /// <summary>执行大数据批量更新，返回影响行数。</summary>
    public abstract Task<int> BulkUpdateAsync(IEnumerable<T> entities, CancellationToken cancellationToken = default);

    /// <summary>执行大数据批量插入或更新，返回影响行数。</summary>
    /// <remarks>回退合并的存在性查询与批量写入共享同一个事务。</remarks>
    public virtual async Task<int> BulkMergeAsync(IEnumerable<T> entities, CancellationToken cancellationToken = default)
    {
        if (_splitTableContext.EnableSplitTable)
            return await BulkModifyWithSplitTableAsync(entities, true, cancellationToken).ConfigureAwait(false);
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
    /// <returns>保存分页配置的当前批量操作实例。</returns>
    public BulkCopyProvider<T> Page(int size)
    {
        BatchSize = size;
        return this;
    }
}
