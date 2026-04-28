//------------------------------------------------------------------------------
//  此代码版权声明为全文件覆盖，如有原作者特别声明，会在下方手动补充
//  此代码版权（除特别声明外的代码）归作者本人Diego所有
//  源代码使用协议遵循本仓库的开源协议及附加协议
//  Gitee源代码仓库：https://gitee.com/diego2098/ThingsGateway
//  Github源代码仓库：https://github.com/kimdiego2098/ThingsGateway
//  使用文档：https://thingsgateway.cn/
//  QQ群：605534569
//------------------------------------------------------------------------------

using System.Collections;
using System.Data.Common;
using System.Linq.Expressions;
using System.Text;

namespace TORM;

/// <summary>
/// 删除操作实现
/// </summary>
public class DeleteableProvider<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T> : IDeleteable<T> where T : class
{
    /// <summary>
    /// ADO接口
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
    /// 构造函数
    /// </summary>
    /// <param name="ado">ADO接口</param>
    /// <param name="dbProvider">数据库提供程序</param>
    /// <param name="entities">实体集合</param>
    public DeleteableProvider(IAdo ado, IDbProvider dbProvider, IEnumerable<T>? entities = null)
    {
        _ado = ado;
        _dbProvider = dbProvider;
        _entityInfo = EntityInfo.GetEntityInfo<T>();
        _entities = entities;
    }

    /// <summary>
    /// 设置分表服务（内部使用）
    /// </summary>
    internal DeleteableProvider<T> WithSplitTableServices(
        ISplitTableService? splitTableService,
        IRowCountSplitTableService? rowCountSplitTableService)
    {
        _splitTableService = splitTableService;
        _rowCountSplitTableService = rowCountSplitTableService;
        return this;
    }

    /// <inheritdoc/>
    public IDeleteable<T> As(string tableName)
    {
        _tableNameOverride = tableName;
        return this;
    }

    /// <inheritdoc/>
    public IDeleteable<T> SplitTable()
    {
        _splitTableContext = SplitTableContext.Enabled;
        return this;
    }

    /// <inheritdoc/>
    public IDeleteable<T> Split(DateTime? startTime = null, DateTime? endTime = null)
    {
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


    /// <inheritdoc/>
    public IDeleteable<T> Where(string whereClause, params (string ParameterName, object? ParameterValue)[] parameters)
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
    private int whereIndex = 0;
    /// <inheritdoc/>
    public IDeleteable<T> Where(Expression<Func<T, bool>> expression)
    {
        var visitor = new ExpressionToSqlVisitor(_entityInfo, _dbProvider);
        var (sql, parameters) = visitor.Resolve(expression, ref whereIndex);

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

    /// <inheritdoc/>
    public IDeleteable<T> In(params object[] primaryKeyValues)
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
    public bool UseParameterized { get; set; }
    /// <summary>
    /// 设置是否使用参数化查询
    /// </summary>
    /// <param name="useParameterized">是否使用参数化查询</param>
    public void SetUseParameterized(bool useParameterized = true)
    {
        UseParameterized = useParameterized;
    }

    /// <inheritdoc/>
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

    /// <summary>
    /// 执行分表删除
    /// </summary>
    private async Task<int> ExecuteWithSplitTableAsync(CancellationToken cancellationToken)
    {
        if (_splitTableContext.EnableCrossTable)
        {
            return await ExecuteCrossTableDeleteAsync(cancellationToken).ConfigureAwait(false);
        }

        if (_entities == null)
            return 0;

        var entityList = _entities as ICollection<T> ?? _entities.ToArray();
        if (entityList.Count == 0)
            return 0;

        int totalAffected = 0;
        var baseTableName = GetTableName();

        if (_rowCountSplitTableService != null && _splitTableService != null)
        {
            var timeGroups = SplitTableHelper.GroupByTimeTable(_entityInfo, entityList, _splitTableService, baseTableName);
            foreach (var (_, (timeTableName, groupEntities)) in timeGroups)
            {
                var tableNames = await _rowCountSplitTableService.GetTableNamesAsync(timeTableName, _ado, cancellationToken).ConfigureAwait(false);
                foreach (var tableName in tableNames)
                {
                    totalAffected += await ExecuteOnTableAsync(groupEntities, tableName, cancellationToken).ConfigureAwait(false);
                }
            }
        }
        else if (_rowCountSplitTableService != null)
        {
            var tableNames = await _rowCountSplitTableService.GetTableNamesAsync(baseTableName, _ado, cancellationToken).ConfigureAwait(false);
            foreach (var tableName in tableNames)
            {
                totalAffected += await ExecuteOnTableAsync(entityList, tableName, cancellationToken).ConfigureAwait(false);
            }
        }
        else if (_splitTableService != null)
        {
            var groups = SplitTableHelper.GroupByTable(_entityInfo, entityList, _splitTableService, baseTableName);
            foreach (var (tableName, groupEntities) in groups)
            {
                totalAffected += await ExecuteOnTableAsync(groupEntities, tableName, cancellationToken).ConfigureAwait(false);
            }
        }

        return totalAffected;
    }

    /// <summary>
    /// 跨分表执行条件删除
    /// </summary>
    private async Task<int> ExecuteCrossTableDeleteAsync(CancellationToken cancellationToken)
    {
        var tableNames = await GetSplitTableNamesAsync(cancellationToken).ConfigureAwait(false);
        int totalAffected = 0;

        foreach (var tableName in tableNames)
        {
            try
            {
                totalAffected += await ExecuteOnTableAsync(_entities, tableName, cancellationToken).ConfigureAwait(false);
            }
            catch
            {
            }
        }

        return totalAffected;
    }

    /// <summary>
    /// 在指定表上执行删除
    /// </summary>
    private async Task<int> ExecuteOnTableAsync(IEnumerable<T>? entities, string tableName, CancellationToken cancellationToken)
    {
        var deleteable = new DeleteableProvider<T>(_ado, _dbProvider, entities);
        deleteable._whereClause = _whereClause;
        deleteable._whereParameters = _whereParameters;
        deleteable._inPrimaryKeyValues = _inPrimaryKeyValues;
        deleteable._tableNameOverride = tableName;

        return await deleteable.ExecuteAsync(cancellationToken).ConfigureAwait(false);
    }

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
                throw new InvalidOperationException("In 仅支持单主键");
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
                throw new InvalidOperationException($"实体 {typeof(T).Name} 未定义主键");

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
        var value = GetAopValue(entity, column, DataExecutingType.Insert);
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
        return column.PropertyInfo.GetValueFast(entity);
    }


}
