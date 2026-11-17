

using System.Collections;
using System.Data.Common;
using System.Linq.Expressions;
using System.Text;

using TouchSocket.Core;

namespace TORM;

/// <summary>
/// 删除操作实现
/// </summary>
public class DeletableProvider<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T> : ISqlString where T : class
{
    /// <summary>
    /// ADO接口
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
    /// 实体集合
    /// </summary>
    protected readonly IEnumerable<T>? _entities;
    private string? _whereClause;
    private ICollection<(string, object?)>? _whereParameters;
    private object[]? _inPrimaryKeyValues;
    private string? _tableNameOverride;
    private SplitTableContext _splitTableContext = SplitTableContext.Disabled;
    private ISplitTableService? _splitTableService;
    private IRowCountSplitTableService? _rowCountSplitTableService;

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
    public DeletableProvider(AdoProvider ado, IDbProvider dbProvider, IEnumerable<T>? entities = null)
    {
        _ado = ado;
        _dbProvider = dbProvider;
        _entityInfo = EntityInfo.GetEntityInfo<T>();
        _entities = entities;
    }

    /// <summary>
    /// 设置分表服务（内部使用）
    /// </summary>
    internal DeletableProvider<T> WithSplitTableServices(
        ISplitTableService? splitTableService,
        IRowCountSplitTableService? rowCountSplitTableService)
    {
        _splitTableService = splitTableService;
        _rowCountSplitTableService = rowCountSplitTableService;
        return this;
    }

    /// <summary>覆盖删除操作的物理表名。</summary>
    public DeletableProvider<T> As(string tableName)
    {
        _tableNameOverride = tableName;
        return this;
    }

    /// <summary>根据实体的时间分表字段自动路由到实际物理表。</summary>
    public DeletableProvider<T> SplitTable()
    {
        if (_splitTableService?.Enable == true || _rowCountSplitTableService?.MaxRowCount > 0)
            _splitTableContext = SplitTableContext.Enabled;
        return this;
    }

    /// <summary>跨指定时间范围内的全部实际分表删除，支持条件删除。</summary>
    /// <param name="startTime">可选的时间分表开始时间。</param>
    /// <param name="endTime">可选的时间分表结束时间。</param>
    public DeletableProvider<T> Split(DateTime? startTime = null, DateTime? endTime = null)
    {
        if (_splitTableService?.Enable == true || _rowCountSplitTableService?.MaxRowCount > 0)
            _splitTableContext = SplitTableContext.CrossTable(startTime, endTime);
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


    /// <summary>使用原始 SQL 片段和显式参数添加删除条件。</summary>
    public DeletableProvider<T> Where(string whereClause, params (string ParameterName, object? ParameterValue)[] parameters)
    {
        if (_whereClause != null)
        {
            _whereClause = $"({_whereClause}) AND ({whereClause})";
        }
        else
        {
            _whereClause = whereClause;
        }

        _whereParameters ??= new List<(string, object?)>();
        foreach (var param in parameters)
        {
            _whereParameters.Add(param);
        }
        return this;
    }
    private int _whereIndex = 0;
    /// <summary>通过表达式添加删除条件。</summary>
    public DeletableProvider<T> Where(Expression<Func<T, bool>> expression)
    {
        var visitor = new ExpressionToSqlVisitor(_entityInfo, _dbProvider);
        var (sql, parameters) = visitor.Resolve(expression, ref _whereIndex);

        if (_whereClause != null)
        {
            _whereClause = $"({_whereClause}) AND ({sql})";
        }
        else
        {
            _whereClause = sql;
        }

        _whereParameters ??= new List<(string, object?)>();
        foreach (var param in parameters)
        {
            _whereParameters.Add((param.Name, param.Value));
        }
        return this;
    }

    /// <summary>根据主键值指定待删除记录。</summary>
    public DeletableProvider<T> In(params object[] primaryKeyValues)
    {
        if (primaryKeyValues != null && primaryKeyValues.Length == 1 && primaryKeyValues[0] is IEnumerable enumerable and not string)
        {
            _inPrimaryKeyValues = enumerable.Cast<object>().ToArray();
        }
        else
        {
            _inPrimaryKeyValues = primaryKeyValues;
        }
        return this;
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

    /// <summary>执行删除，返回影响行数。</summary>
    public virtual async Task<int> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        if (_splitTableContext.EnableSplitTable && (_splitTableService != null || _rowCountSplitTableService != null))
        {
            return await ExecuteWithSplitTableAsync(cancellationToken).ConfigureAwait(false);
        }

        var (sql, parameters) = ToSql();
        var (sql1, parameters1) = ToSqlString(sql, parameters);

        return await _ado.ExecuteNonQueryAsync(sql1, parameters1, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>目录、实体定位和事务边界与更新保持一致，避免逐时间桶重复读取目录。</summary>
    private async Task<int> ExecuteWithSplitTableAsync(CancellationToken cancellationToken)
    {
        var groups = new Dictionary<string, List<T>>(StringComparer.FromComparison(_dbProvider.SplitTableNameComparison));
        if (_entities != null)
        {
            var data = _entities as IReadOnlyList<T> ?? _entities.ToArray();
            if (data.Count == 0)
                return 0;
            groups = await SplitTableEntityRouter.RouteSplitAsync(_entityInfo, _dbProvider, _ado, data,
                GetTableName(), _splitTableContext, _splitTableService, _rowCountSplitTableService, cancellationToken).ConfigureAwait(false);
        }
        else if (_splitTableContext.EnableCrossTable)
        {
            var tables = await GetSplitTableNamesAsync(cancellationToken).ConfigureAwait(false);
            foreach (var table in tables)
                groups.Add(table, new List<T>());
        }
        if (groups.Count == 0)
            return 0;
        var ownTransaction = _ado.Transaction == null;
        if (ownTransaction)
            await _ado.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var affected = 0;
            foreach (var group in groups)
                affected += await ExecuteOnTableAsync(_entities == null ? null : group.Value, group.Key, cancellationToken).ConfigureAwait(false);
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
    /// 在指定表上执行删除
    /// </summary>
    private async Task<int> ExecuteOnTableAsync(IEnumerable<T>? entities, string tableName, CancellationToken cancellationToken)
    {
        var deletable = new DeletableProvider<T>(_ado, _dbProvider, entities);
        deletable._whereClause = _whereClause;
        deletable._whereParameters = _whereParameters;
        deletable._inPrimaryKeyValues = _inPrimaryKeyValues;
        deletable._tableNameOverride = tableName;
        deletable.UseParameterized = UseParameterized;

        return await deletable.ExecuteAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// 获取分表名称列表
    /// </summary>
    private Task<IReadOnlyList<string>> GetSplitTableNamesAsync(CancellationToken cancellationToken)
    {
        return SplitTableResolver.GetSplitTableNamesAsync(
            GetTableName(), _splitTableContext, _splitTableService, _rowCountSplitTableService, _ado, cancellationToken);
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


    /// <inheritdoc/>
    public (string Sql, Dictionary<string, object?> Parameters) ToSql()
    {
        var parameters = new Dictionary<string, object?>(_inPrimaryKeyValues?.Length ?? 1);
        using var sb = new ValueStringBuilder();

        var tableName = _dbProvider.QuoteName(GetTableName());

        // IN 删除
        if (_inPrimaryKeyValues != null)
        {
            if (_inPrimaryKeyValues.Length == 0)
            {
                return ("DELETE FROM " + tableName + " WHERE 1=0", parameters);
            }

            var primaryKeys = _entityInfo.PrimaryKeys;
            if (primaryKeys.Count != 1)
                throw new InvalidOperationException("In only supports single primary key");
            var pk = primaryKeys[0];
            object[] convertedValues = new object[_inPrimaryKeyValues.Length];
            for (int i = 0; i < _inPrimaryKeyValues.Length; i++)
            {
                var convertedValue = GetConvertedValue(_inPrimaryKeyValues[i], pk.PropertyType);
                convertedValues[i] = convertedValue;
            }

            sb.Append("DELETE FROM ");
            sb.Append(tableName);
            sb.Append(" WHERE ");
            sb.Append(_dbProvider.QuoteName(pk.ColumnName));

            if (_inPrimaryKeyValues.Length == 1)
            {
                var name = $"{_dbProvider.ParameterPrefix}pk_0";
                sb.Append(" = ");
                sb.Append(name);
                parameters.Add(name, convertedValues[0]);
            }
            else
            {
                sb.Append(" IN (");

                for (int i = 0; i < _inPrimaryKeyValues.Length; i++)
                {
                    if (i > 0) sb.Append(',');

                    var name = $"{_dbProvider.ParameterPrefix}pk_{i}";
                    sb.Append(name);

                    parameters.Add(name, convertedValues[i]);
                }

                sb.Append(')');
            }

            return (sb.ToString(), parameters);
        }

        // Where 删除
        if (_whereClause != null)
        {
            sb.Append("DELETE FROM ");
            sb.Append(tableName);
            sb.Append(" WHERE ");
            sb.Append(_whereClause);

            if (_whereParameters != null)
            {
                foreach (var item in _whereParameters)
                {
                    parameters.Add(item.Item1, item.Item2);
                }
            }

            return (sb.ToString(), parameters);
        }

        // Entities 删除
        if (_entities != null)
        {
            var primaryKeys = _entityInfo.PrimaryKeys;
            if (primaryKeys.Count == 0)
                throw new InvalidOperationException($"Entity {typeof(T).Name} has no primary key defined");

            var entityList = _entities as ICollection<T> ?? _entities.ToArray();
            var isBatch = entityList.Count > 1;


            if (isBatch || primaryKeys.Count > 1)
            {


                int index = 0;

                var sql = _dbProvider.SqlBuilder.BuildbBulkDelete(
                    GetEffectiveEntityInfo(),
                    primaryKeys,
                    entityList.Count);
                sb.Append(sql);
                foreach (var entity in entityList)
                {

                    for (int i = 0; i < primaryKeys.Count; i++)
                    {
                        var pk = primaryKeys[i];
                        var converted = GetConvertedValue(entity, pk);

                        var name = $"{_dbProvider.ParameterPrefix}{pk.ColumnName}_{index}";

                        parameters.Add(name, converted);
                    }

                    index++;
                }

            }
            else
            {
                var entity = entityList.First();
                var sql = _dbProvider.SqlBuilder.BuildDelete(
    GetEffectiveEntityInfo(),
    primaryKeys,
    null);
                sb.Append(sql);
                var pk = primaryKeys[0];
                var converted = GetConvertedValue(entity, pk);

                var name = $"{_dbProvider.ParameterPrefix}w_{pk.ColumnName}";

                parameters.Add(name, converted);
            }
            return (sb.ToString(), parameters);
        }

        // 全表删除
        sb.Append("DELETE FROM ");
        sb.Append(tableName);

        return (sb.ToString(), parameters);
    }

    /// <summary>
    /// 获取转换后的值
    /// </summary>
    /// <param name="entity">实体对象</param>
    /// <param name="column">列信息</param>
    /// <returns>转换后的值</returns>
    protected virtual object GetConvertedValue(T entity, EntityColumnInfo column)
    {
        var value = GetAopValue(entity, column, DataExecutingType.Delete);
        return column.IsJson
            ? _dbProvider.DbBind.SerializeJsonValue(value)
            : _dbProvider.DbBind.ConvertParameterValue(value, column.PropertyType);
    }

    /// <summary>
    /// 获取转换后的值
    /// </summary>
    /// <param name="value">原始值</param>
    /// <param name="type">类型</param>
    /// <returns>转换后的值</returns>
    protected virtual object GetConvertedValue(object value, Type type)
    {
        return _dbProvider.DbBind.ConvertParameterValue(value, type);
    }

    /// <summary>
    /// 获取AOP处理后的值
    /// </summary>
    /// <param name="entity">实体对象</param>
    /// <param name="column">列信息</param>
    /// <param name="dataExecutingType">数据执行类型</param>
    /// <returns>AOP处理后的值</returns>
    protected virtual object? GetAopValue(T entity, EntityColumnInfo column, DataExecutingType dataExecutingType)
    {
        return AopHelper.GetAopValue(entity, column, GetTableName(), dataExecutingType, null, _ado.Aop, DataExecutingEventArgsPool, writeBackToEntity: false);
    }


}
