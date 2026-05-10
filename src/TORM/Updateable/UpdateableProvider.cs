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
using System.Reflection;
using System.Text;

namespace TORM;

/// <summary>
/// 更新操作实现
/// </summary>
public class UpdateableProvider<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T> : IUpdateable<T> where T : class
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
    private HashSet<string>? _updateColumns;
    private HashSet<string>? _ignoreColumns;
    private HashSet<string>? _whereColumnNames;
    private string? _customWhereClause;
    private List<(string Name, object? Value)>? _customWhereParams;
    private string? _tableNameOverride;
    private int? _batchSize;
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
    /// 构造函数
    /// </summary>
    /// <param name="ado">ADO接口</param>
    /// <param name="dbProvider">数据库提供程序</param>
    /// <param name="entities">实体集合</param>
    public UpdateableProvider(IAdo ado, IDbProvider dbProvider, IEnumerable<T>? entities)
    {
        _ado = ado;
        _dbProvider = dbProvider;
        _entityInfo = EntityInfo.GetEntityInfo<T>();
        _entities = entities;
    }

    /// <summary>
    /// 设置分表服务（内部使用）
    /// </summary>
    internal UpdateableProvider<T> WithSplitTableServices(
        ISplitTableService? splitTableService,
        IRowCountSplitTableService? rowCountSplitTableService)
    {
        _splitTableService = splitTableService;
        _rowCountSplitTableService = rowCountSplitTableService;
        return this;
    }

    /// <inheritdoc/>
    public IUpdateable<T> As(string tableName)
    {
        _tableNameOverride = tableName;
        return this;
    }

    /// <inheritdoc/>
    public IUpdateable<T> BatchSize(int batchSize)
    {
        _batchSize = batchSize > 0 ? batchSize : null;
        return this;
    }

    /// <inheritdoc/>
    public IUpdateable<T> SplitTable()
    {
        _splitTableContext = SplitTableContext.Enabled;
        return this;
    }

    /// <inheritdoc/>
    public IUpdateable<T> Split(DateTime? startTime = null, DateTime? endTime = null)
    {
        _splitTableContext = SplitTableContext.CrossTable(startTime, endTime);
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

    /// <inheritdoc/>
    public IUpdateable<T> UpdateColumns(params string[] columns)
    {
        _updateColumns = new HashSet<string>(columns, StringComparer.OrdinalIgnoreCase);
        return this;
    }

    /// <inheritdoc/>
    public IUpdateable<T> UpdateColumns(Expression<Func<T, object>> expression)
    {
        _updateColumns = ExpressionHelper.ExtractPropertyNames(expression);
        return this;
    }

    /// <inheritdoc/>
    public IUpdateable<T> IgnoreColumns(params string[] columns)
    {
        _ignoreColumns = new HashSet<string>(columns, StringComparer.OrdinalIgnoreCase);
        return this;
    }

    /// <inheritdoc/>
    public IUpdateable<T> IgnoreColumns(Expression<Func<T, object>> expression)
    {
        _ignoreColumns = ExpressionHelper.ExtractPropertyNames(expression);
        return this;
    }

    /// <inheritdoc/>
    public IUpdateable<T> WhereColumns(params string[] columns)
    {
        _whereColumnNames = new HashSet<string>(columns, StringComparer.OrdinalIgnoreCase);
        _customWhereClause = null;
        _customWhereParams = null;
        return this;
    }

    /// <inheritdoc/>
    public IUpdateable<T> WhereColumns(Expression<Func<T, object>> expression)
    {
        _whereColumnNames = ExpressionHelper.ExtractPropertyNames(expression);
        _customWhereClause = null;
        _customWhereParams = null;
        return this;
    }

    /// <inheritdoc/>
    public IUpdateable<T> WhereByPrimaryKey()
    {
        _whereColumnNames = null;
        _customWhereClause = null;
        _customWhereParams = null;
        return this;
    }

    /// <inheritdoc/>
    public IUpdateable<T> Where(string whereClause)
    {
        _whereColumnNames = null;
        _customWhereClause = whereClause;
        _customWhereParams = null;
        return this;
    }

    private int whereIndex = 0;
    /// <inheritdoc/>
    public IUpdateable<T> Where(Expression<Func<T, bool>> expression)
    {
        var visitor = new ExpressionToSqlVisitor(_entityInfo, _dbProvider);
        var (sql, parameters) = visitor.Resolve(expression, ref whereIndex);
        _whereColumnNames = null;
        _customWhereClause = sql;
        _customWhereParams = parameters;
        return this;
    }

    /// <summary>
    /// 获取条件列
    /// </summary>
    /// <returns>条件列列表</returns>
    protected virtual IReadOnlyList<EntityColumnInfo> GetWhereColumns()
    {
        if (_whereColumnNames != null)
        {
            var columns = _entityInfo.Columns.Where(c => _whereColumnNames.Contains(c.PropertyName)).ToList();
            if (columns.Count == 0)
                throw new InvalidOperationException($"实体 {typeof(T).Name} 中未找到指定的条件列");
            return columns;
        }
        if (_entities == null)
            return [];
        var primaryKeys = _entityInfo.PrimaryKeys;
        if (primaryKeys.Count == 0)
            throw new InvalidOperationException($"实体 {typeof(T).Name} 未定义主键，无法执行更新");
        return primaryKeys;
    }

    /// <summary>
    /// 获取更新列
    /// </summary>
    /// <returns>更新列数组</returns>
    protected virtual EntityColumnInfo[] GetUpdateColumns()
    {
        var columns = _entityInfo.NonPrimaryKeys.AsEnumerable();

        // 排除自增列
        columns = columns.Where(c => !c.IsIdentity);

        // 排除仅忽略更新的列
        columns = columns.Where(c => !c.IsOnlyIgnoreUpdate);

        if (_updateColumns != null)
        {
            if (_updateColumns.Count == 0)
            {
                return Array.Empty<EntityColumnInfo>();
            }
            columns = columns.Where(c => _updateColumns.Contains(c.PropertyName));
        }
        if (_ignoreColumns != null)
        {
            columns = columns.Where(c => !_ignoreColumns.Contains(c.PropertyName));
        }

        return columns.ToArray();
    }

    /// <inheritdoc/>
    public virtual async Task<int> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        if (_splitTableContext.EnableSplitTable && (_splitTableService != null || _rowCountSplitTableService != null))
        {
            return await ExecuteWithSplitTableAsync(cancellationToken).ConfigureAwait(false);
        }

        List<(string sql, Dictionary<string, object?> parameters)> list = ToSqlList();
        if (list.Count == 0)
            return 0;

        int result = 0;
        bool ownTransaction = _ado.Transaction == null;
        if (ownTransaction)
            await _ado.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var connection = await _ado.GetOpenedConnectionAsync(cancellationToken).ConfigureAwait(false);
            using var command = connection.CreateCommand();
            command.Transaction = _ado.Transaction;

            for (int i = 0; i < list.Count; i++)
            {
                (string sql, Dictionary<string, object?> parameters) = list[i];
                var (sql1, parameters1) = ToSqlString(sql, parameters);
                command.CommandText = sql1;
                command.Parameters.Clear();
                command.Parameters.AddRange(parameters1);
                result += await _ado.ExecuteNonQueryAsync(command, parameters1, cancellationToken).ConfigureAwait(false);
            }

            if (ownTransaction)
                await _ado.CommitTransactionAsync(cancellationToken).ConfigureAwait(false);
            return result;
        }
        catch
        {
            if (ownTransaction && _ado.Transaction != null)
                await _ado.RollbackTransactionAsync(cancellationToken).ConfigureAwait(false);
            throw;
        }
    }

    /// <summary>
    /// 执行分表更新
    /// </summary>
    protected async Task<int> ExecuteWithSplitTableAsync(CancellationToken cancellationToken)
    {
        if (_splitTableContext.EnableCrossTable)
        {
            return await ExecuteCrossTableUpdateAsync(cancellationToken).ConfigureAwait(false);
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
    /// 跨分表执行条件更新
    /// </summary>
    private async Task<int> ExecuteCrossTableUpdateAsync(CancellationToken cancellationToken)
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
    /// 在指定表上执行更新
    /// </summary>
    private async Task<int> ExecuteOnTableAsync(IEnumerable<T>? entities, string tableName, CancellationToken cancellationToken)
    {
        var updateable = new UpdateableProvider<T>(_ado, _dbProvider, entities);
        updateable._updateColumns = _updateColumns;
        updateable._ignoreColumns = _ignoreColumns;
        updateable._whereColumnNames = _whereColumnNames;
        updateable._customWhereClause = _customWhereClause;
        updateable._customWhereParams = _customWhereParams;
        updateable._batchSize = _batchSize;
        updateable._setColumnValueGetters = _setColumnValueGetters;
        updateable._setColumnSqlExpressions = _setColumnSqlExpressions;
        updateable._setColumnSqlParams = _setColumnSqlParams;
        updateable._tableNameOverride = tableName;

        return await updateable.ExecuteAsync(cancellationToken).ConfigureAwait(false);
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



    /// <inheritdoc/>
    public List<(string Sql, Dictionary<string, object?> Parameters)> ToSqlList()
    {
        var updateColumns = GetUpdateColumns();
        var useCustomWhere = _customWhereClause != null;

        var entityList = _entities is ICollection<T> values ? values : _entities?.ToArray();
        var totalCount = entityList?.Count ?? 0;


        var effectiveEntityInfo = GetEffectiveEntityInfo();

        IReadOnlyList<EntityColumnInfo>? whereColumns = null;

        string baseSql;

        if (!useCustomWhere)
        {
            whereColumns = GetWhereColumns();
        }

        if (updateColumns.Length == 0)
        {
            var tableName = _dbProvider.QuoteName(GetTableName());
            var sql = $"UPDATE {tableName} SET 1=1 WHERE 1=1";
            return new() { (sql, new Dictionary<string, object?>()) };
        }



        if (entityList == null)
        {
            var sqlBuilder = new StringBuilder(256);
            var parameters = new Dictionary<string, object?>(256);
            BuildSql(sqlBuilder, parameters, 0, null, false);
            return new() { (sqlBuilder.ToString(), parameters) };
        }
        else
        {

            var isMultiple = entityList.Count > 1;

            bool batchEnable = false;
            if (_batchSize.HasValue && _batchSize < totalCount)
            {
                batchEnable = true;
            }
            var batchCount = Math.Min(_batchSize > 0 ? _batchSize.Value : totalCount, totalCount);

            if (batchEnable)
            {

                var result = new List<(string Sql, Dictionary<string, object?> Parameters)>(16);
                var sqlBuilder = new StringBuilder(16 * batchCount);
                foreach (var batchData in entityList!.Chunk(batchCount))
                {
                    sqlBuilder.Clear();
                    var parameters = new Dictionary<string, object?>(batchCount * 16);
                    int row = 0;
                    foreach (var entity in batchData)
                    {
                        if (row > 0)
                            sqlBuilder.Append(';');
                        BuildSql(sqlBuilder, parameters, row, entity, isMultiple);

                        row++;
                    }
                    if (sqlBuilder.Length > 0)
                        result.Add((sqlBuilder.ToString(), parameters));
                }
                return result;
            }
            else
            {
                if (totalCount == 0)
                {
                    return new();
                }
                var parameters = new Dictionary<string, object?>(batchCount * 16);
                var sqlBuilder = new StringBuilder(16 * batchCount);

                int row = 0;
                foreach (var entity in entityList)
                {
                    if (row > 0)
                        sqlBuilder.Append(';');
                    BuildSql(sqlBuilder, parameters, row, entity, isMultiple);

                    row++;
                }
                return new() { (sqlBuilder.ToString(), parameters) };
            }


        }
        void BuildSql(StringBuilder sqlBuilder, Dictionary<string, object?> parameters, int row, T? entity, bool batch)
        {
            string prefix = batch ? $"{row}_" : null;

            var hasSqlExpressions = _setColumnSqlExpressions != null && _setColumnSqlExpressions.Count > 0;

            if (hasSqlExpressions)
            {
                var tableName = _dbProvider.QuoteName(GetTableName());
                var setClauses = new List<string>(updateColumns.Length);

                foreach (var col in updateColumns)
                {
                    var colSql = _dbProvider.QuoteName(col.ColumnName);

                    if (_setColumnSqlExpressions != null && _setColumnSqlExpressions.TryGetValue(col.PropertyName, out var sqlExpr))
                    {
                        setClauses.Add($"{colSql} = {sqlExpr}");

                        if (_setColumnSqlParams != null && _setColumnSqlParams.TryGetValue(col.PropertyName, out var sqlParams))
                        {
                            foreach (var (name, value) in sqlParams)
                            {
                                var paramName = batch ? $"{name}_{row}" : name;
                                parameters.Add(paramName, value ?? DBNull.Value);
                            }
                        }
                    }
                    else
                    {
                        var paramName = batch
                            ? $"{_dbProvider.ParameterPrefix}{row}_{col.ColumnName}"
                            : $"{_dbProvider.ParameterPrefix}{col.ColumnName}";
                        var value = GetConvertedValue(entity, col);
                        setClauses.Add($"{colSql} = {paramName}");
                        parameters.Add(paramName, value);
                    }
                }

                var whereClause = useCustomWhere
                    ? _customWhereClause
                    : string.Join(" AND ", whereColumns!.Select(c => $"{_dbProvider.QuoteName(c.ColumnName)} = {_dbProvider.ParameterPrefix}{(batch ? $"w_{row}_" : "w_")}{c.ColumnName}"));

                baseSql = $"UPDATE {tableName} SET {string.Join(", ", setClauses)} WHERE {whereClause}";
            }
            else if (!useCustomWhere)
            {
                baseSql = _dbProvider.SqlBuilder.BuildUpdate(effectiveEntityInfo, updateColumns, whereColumns!, prefix);
            }
            else
            {
                var setSql = _dbProvider.SqlBuilder.BuildUpdateSet(effectiveEntityInfo, updateColumns, prefix);
                baseSql = $"{setSql} WHERE {_customWhereClause}";
            }

            sqlBuilder.Append(baseSql);

            if (hasSqlExpressions)
            {
                if (!useCustomWhere && entity != null)
                {
                    foreach (var col in whereColumns!)
                    {
                        var paramName = batch
                            ? $"{_dbProvider.ParameterPrefix}w_{row}_{col.ColumnName}"
                            : $"{_dbProvider.ParameterPrefix}w_{col.ColumnName}";
                        var value = GetWhereConvertedValue(entity, col);
                        parameters.Add(paramName, value);
                    }
                }
                else if (_customWhereParams != null)
                {
                    foreach (var (ParameterName, ParameterValue) in _customWhereParams)
                    {
                        var paramName = batch ? $"{ParameterName}_{row}" : ParameterName;
                        parameters.Add(paramName, ParameterValue ?? DBNull.Value);
                    }
                }
                return;
            }

            var setParamNames = PreBuildParamNames(updateColumns, prefix);

            if (!useCustomWhere)
            {
                var whereParamNames = PreBuildParamNames(whereColumns!, batch ? $"w_{row}_" : "w_");

                foreach (var parameter in BuildUpdateParameters(entity!, updateColumns, setParamNames, whereColumns!, whereParamNames))
                {
                    parameters.Add(parameter.ParameterName, parameter.ParameterValue);
                }
            }
            else
            {
                foreach (var col in updateColumns)
                {
                    var paramName = batch
                        ? $"{_dbProvider.ParameterPrefix}{row}_{col.ColumnName}"
                        : $"{_dbProvider.ParameterPrefix}{col.ColumnName}";

                    var value = GetConvertedValue(entity, col);
                    parameters.Add(paramName, value);
                }

                if (_customWhereParams != null)
                {
                    foreach (var (ParameterName, ParameterValue) in _customWhereParams)
                    {
                        var paramName = batch ? $"{ParameterName}_{row}" : ParameterName;

                        parameters.Add(paramName, ParameterValue ?? DBNull.Value);
                    }
                }
            }
        }
    }



    /// <summary>
    /// 构建更新参数
    /// </summary>
    /// <param name="entity">实体对象</param>
    /// <param name="updateColumns">更新列</param>
    /// <param name="setParamNames">设置参数名</param>
    /// <param name="whereColumns">条件列</param>
    /// <param name="whereParamNames">条件参数名</param>
    /// <returns>参数列表</returns>
    protected virtual List<(string ParameterName, object? ParameterValue)> BuildUpdateParameters(T entity,
        IReadOnlyList<EntityColumnInfo> updateColumns, string[] setParamNames,
        IReadOnlyList<EntityColumnInfo> whereColumns, string[] whereParamNames)
    {
        var parameters = new List<(string ParameterName, object? ParameterValue)>(updateColumns.Count + whereColumns.Count);
        for (int i = 0; i < updateColumns.Count; i++)
        {
            var convertedValue = GetConvertedValue(entity, updateColumns[i]);
            parameters.Add((setParamNames[i], convertedValue));
        }
        for (int i = 0; i < whereColumns.Count; i++)
        {
            var col = whereColumns[i];
            var convertedValue = GetWhereConvertedValue(entity, col);
            parameters.Add((whereParamNames[i], convertedValue));
        }
        return parameters;
    }


    private Dictionary<string, Func<T?, object?>>? _setColumnValueGetters;
    private Dictionary<string, string>? _setColumnSqlExpressions;
    private Dictionary<string, List<(string Name, object? Value)>>? _setColumnSqlParams;

    private static bool ContainsParameterMember(Expression expr, ParameterExpression param)
    {
        return expr switch
        {
            MemberExpression member when member.Expression == param => true,
            MemberExpression member => ContainsParameterMember(member.Expression!, param),
            BinaryExpression binary => ContainsParameterMember(binary.Left, param) || ContainsParameterMember(binary.Right, param),
            UnaryExpression unary => ContainsParameterMember(unary.Operand, param),
            MethodCallExpression method when method.Object != null => ContainsParameterMember(method.Object, param) || method.Arguments.Any(a => ContainsParameterMember(a, param)),
            MethodCallExpression method => method.Arguments.Any(a => ContainsParameterMember(a, param)),
            _ => false
        };
    }

    /// <summary>
    /// 直接设置更新值（支持匿名对象、实体或表达式计算）
    /// </summary>
    [UnconditionalSuppressMessage("AOT", "IL3050", Justification = "类型来自表达式树中已知的静态类型")]
    public IUpdateable<T> SetColumns(Expression<Func<T, T>> columns)
    {
        ArgumentNullException.ThrowIfNull(columns);
        _updateColumns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        _setColumnValueGetters = new Dictionary<string, Func<T?, object?>>(StringComparer.OrdinalIgnoreCase);
        _setColumnSqlExpressions = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        _setColumnSqlParams = new Dictionary<string, List<(string Name, object? Value)>>(StringComparer.OrdinalIgnoreCase);

        if (columns.Body is not MemberInitExpression memberInit)
            throw new ArgumentException("只支持 new { ... } 或 new T { ... } 形式的表达式", nameof(columns));

        foreach (var binding in memberInit.Bindings)
        {
            if (binding is not MemberAssignment assignment)
                continue;

            var propertyName = assignment.Member.Name;
            _updateColumns.Add(propertyName);

            if (assignment.Expression is ConstantExpression cex)
            {
                var constValue = cex.Value;
                _setColumnValueGetters[propertyName] = _ => constValue;
                continue;
            }

            if (ContainsParameterMember(assignment.Expression, columns.Parameters[0]))
            {
                var visitor = new ExpressionToSqlVisitor(_entityInfo, _dbProvider);
                var (sql, parameters) = visitor.Resolve(Expression.Lambda(assignment.Expression, columns.Parameters), ref whereIndex);
                _setColumnSqlExpressions[propertyName] = sql;
                _setColumnSqlParams[propertyName] = parameters;
            }
            else if (assignment.Expression is MemberExpression memberExpr)
            {
                if (memberExpr.Member is PropertyInfo propInfo)
                {
                    if (memberExpr.Expression is ConstantExpression constExpr)
                    {
                        var closureObj = constExpr.Value;
                        _setColumnValueGetters[propertyName] = _ => propInfo.GetValueFast(closureObj);
                    }
                    else
                    {
                        _setColumnValueGetters[propertyName] = _ => propInfo.GetValueFast(null);
                    }
                }
                else if (memberExpr.Member is FieldInfo fieldInfo)
                {
                    if (memberExpr.Expression is ConstantExpression constExpr)
                    {
                        var closureObj = constExpr.Value;
                        _setColumnValueGetters[propertyName] = _ => fieldInfo.GetValueFast(closureObj);
                    }
                    else
                    {
                        _setColumnValueGetters[propertyName] = _ => fieldInfo.GetValueFast(null);
                    }
                }
                else
                {
                    var lambda = Expression.Lambda<Func<T?, object?>>(
                        Expression.Convert(assignment.Expression, typeof(object)),
                        columns.Parameters);
                    _setColumnValueGetters[propertyName] = lambda.Compile();
                }
            }
            else
            {
                var lambda = Expression.Lambda<Func<T?, object?>>(
                    Expression.Convert(assignment.Expression, typeof(object)),
                    columns.Parameters);
                _setColumnValueGetters[propertyName] = lambda.Compile();
            }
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

    /// <summary>
    /// DataExecutingEventArgs对象池
    /// </summary>
    protected static ObjectPool<DataExecutingEventArgs> DataExecutingEventArgsPool = new();

    /// <summary>
    /// 转换为SQL字符串和参数
    /// </summary>
    /// <param name="Sql">SQL字符串</param>
    /// <param name="Parameters">参数字典</param>
    /// <returns>SQL字符串和DbParameter数组</returns>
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

    /// <summary>
    /// 获取条件列转换后的值
    /// </summary>
    /// <param name="entity">实体对象</param>
    /// <param name="col">列信息</param>
    /// <returns>转换后的值</returns>
    protected virtual object GetWhereConvertedValue(T? entity, EntityColumnInfo col)
    {
        var value = col.PropertyInfo.GetValueFast(entity);
        var convertedValue = _dbProvider.DbBind.ConvertParameterValue(value, col.PropertyType);
        return convertedValue;
    }
    /// <summary>
    /// 获取更新列的转换后值，优先使用 SetColumns 提供的 getter，支持 AOP 修改值后再转换
    /// </summary>
    protected virtual object GetConvertedValue(T? entity, EntityColumnInfo column)
    {
        object? value = null;
        if (_setColumnValueGetters != null &&
            _setColumnValueGetters.TryGetValue(column.PropertyName, out var getter))
        {
            value = getter(entity); // 如果是常量，entity可以为null

            if (entity != null && value is T entitySet) { value = GetAopValue(entitySet, column, DataExecutingType.Update); }

        }
        else
        {
            ArgumentNullException.ThrowIfNull(entity);
            value = GetAopValue(entity, column, DataExecutingType.Update);
        }

        return column.IsJson
            ? _dbProvider.DbBind.SerializeJsonValue(value)
            : _dbProvider.DbBind.ConvertParameterValue(value, column.PropertyType);
    }

    /// <summary>
    /// AOP 扩展，允许传入已计算的值
    /// </summary>
    protected virtual object GetAopValue(T entity, EntityColumnInfo column, DataExecutingType dataExecutingType, object? currentValue = null)
    {
        var value = currentValue ?? column.PropertyInfo.GetValueFast(entity);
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
        else
        {
            if (value != null && value.GetType() != type)
            {
                column.PropertyInfo.SetValueFast(entity, value.ChangeTypeEx(type));
            }
        }

        return value;
    }

    /// <summary>
    /// 判断是否可以赋值
    /// </summary>
    /// <param name="targetType">目标类型</param>
    /// <param name="value">值</param>
    /// <returns>是否可以赋值</returns>
    protected static bool CanAssignValue(Type targetType, object? value)
    {
        if (value == null)
            return !targetType.IsValueType || Nullable.GetUnderlyingType(targetType) != null;

        var actualType = Nullable.GetUnderlyingType(targetType) ?? targetType;
        return actualType.IsInstanceOfType(value);
    }

    /// <summary>
    /// 预构建参数名数组，避免循环内字符串插值
    /// </summary>
    protected string[] PreBuildParamNames(IReadOnlyList<EntityColumnInfo> columns, string? prefix = "")
    {
        var names = new string[columns.Count];
        var paramPrefix = _dbProvider.ParameterPrefix;
        for (int i = 0; i < columns.Count; i++)
            names[i] = string.Concat(paramPrefix, prefix, columns[i].ColumnName);
        return names;
    }
}
