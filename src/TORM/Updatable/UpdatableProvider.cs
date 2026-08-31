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
using System.Linq.Expressions;
using System.Reflection;
using System.Text;

namespace TORM;

/// <summary>
/// 更新操作实现
/// </summary>
public class UpdatableProvider<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T> : IUpdatable<T> where T : class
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
    /// <summary>
    /// 自定义WHERE SQL片段。
    /// </summary>
    protected string? _customWhereClause;
    /// <summary>
    /// 自定义WHERE参数集合。
    /// </summary>
    protected List<(string Name, object? Value)>? _customWhereParams;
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
    public UpdatableProvider(IAdo ado, IDbProvider dbProvider, IEnumerable<T>? entities)
    {
        _ado = ado;
        _dbProvider = dbProvider;
        _entityInfo = EntityInfo.GetEntityInfo<T>();
        _entities = entities;
    }

    /// <summary>
    /// 设置分表服务（内部使用）
    /// </summary>
    internal UpdatableProvider<T> WithSplitTableServices(
        ISplitTableService? splitTableService,
        IRowCountSplitTableService? rowCountSplitTableService)
    {
        _splitTableService = splitTableService;
        _rowCountSplitTableService = rowCountSplitTableService;
        return this;
    }

    /// <inheritdoc/>
    public IUpdatable<T> As(string tableName)
    {
        _tableNameOverride = tableName;
        return this;
    }

    /// <inheritdoc/>
    public IUpdatable<T> BatchSize(int batchSize)
    {
        _batchSize = batchSize > 0 ? batchSize : null;
        return this;
    }

    /// <inheritdoc/>
    public IUpdatable<T> SplitTable()
    {
        if (_splitTableService?.Enable == true || _rowCountSplitTableService?.MaxRowCount > 0)
            _splitTableContext = SplitTableContext.Enabled;
        return this;
    }

    /// <inheritdoc/>
    public IUpdatable<T> Split(DateTime? startTime = null, DateTime? endTime = null)
    {
        if (_splitTableService?.Enable == true || _rowCountSplitTableService?.MaxRowCount > 0)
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
    public IUpdatable<T> UpdateColumns(params string[] columns)
    {
        _updateColumns = new HashSet<string>(columns, StringComparer.OrdinalIgnoreCase);
        return this;
    }

    /// <inheritdoc/>
    public IUpdatable<T> UpdateColumns(Expression<Func<T, object>> expression)
    {
        _updateColumns = ExpressionHelper.ExtractPropertyNames(expression);
        return this;
    }

    /// <inheritdoc/>
    public IUpdatable<T> IgnoreColumns(params string[] columns)
    {
        _ignoreColumns = new HashSet<string>(columns, StringComparer.OrdinalIgnoreCase);
        return this;
    }

    /// <inheritdoc/>
    public IUpdatable<T> IgnoreColumns(Expression<Func<T, object>> expression)
    {
        _ignoreColumns = ExpressionHelper.ExtractPropertyNames(expression);
        return this;
    }

    /// <inheritdoc/>
    public IUpdatable<T> WhereColumns(params string[] columns)
    {
        _whereColumnNames = new HashSet<string>(columns, StringComparer.OrdinalIgnoreCase);
        _customWhereClause = null;
        _customWhereParams = null;
        return this;
    }

    /// <inheritdoc/>
    public IUpdatable<T> WhereColumns(Expression<Func<T, object>> expression)
    {
        _whereColumnNames = ExpressionHelper.ExtractPropertyNames(expression);
        _customWhereClause = null;
        _customWhereParams = null;
        return this;
    }

    /// <inheritdoc/>
    public IUpdatable<T> WhereByPrimaryKey()
    {
        _whereColumnNames = null;
        _customWhereClause = null;
        _customWhereParams = null;
        return this;
    }

    /// <inheritdoc/>
    public IUpdatable<T> Where(string whereClause)
    {
        _whereColumnNames = null;
        _customWhereClause = whereClause;
        _customWhereParams = null;
        return this;
    }

    private int _whereIndex = 0;
    /// <inheritdoc/>
    public IUpdatable<T> Where(Expression<Func<T, bool>> expression)
    {
        var visitor = new ExpressionToSqlVisitor(_entityInfo, _dbProvider);
        var (sql, parameters) = visitor.Resolve(expression, ref _whereIndex);
        _whereColumnNames = null;
        _customWhereClause = sql;
        _customWhereParams = parameters;
        return this;
    }

    /// <summary>
    /// 设置原始条件及其参数，用于验证批量参数重写契约。
    /// </summary>
    internal void SetCustomWhere(string whereClause, List<(string Name, object? Value)> parameters)
    {
        _whereColumnNames = null;
        _customWhereClause = whereClause;
        _customWhereParams = parameters;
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
                throw new InvalidOperationException($"Specified condition column not found in entity {typeof(T).Name}");
            return columns;
        }
        if (_entities == null)
            return [];
        var primaryKeys = _entityInfo.PrimaryKeys;
        if (primaryKeys.Count == 0)
            throw new InvalidOperationException($"Entity {typeof(T).Name} has no primary key defined, cannot execute update");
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
                var routed = await SplitTableEntityRouter.RouteAsync<T>(_entityInfo, _dbProvider, _ado, groupEntities.ToArray(), tableNames, cancellationToken).ConfigureAwait(false);
                foreach (var (tableName, routedEntities) in routed)
                    totalAffected += await ExecuteOnTableAsync(routedEntities, tableName, cancellationToken).ConfigureAwait(false);
            }
        }
        else if (_rowCountSplitTableService != null)
        {
            var tableNames = await _rowCountSplitTableService.GetTableNamesAsync(baseTableName, _ado, cancellationToken).ConfigureAwait(false);
            var routed = await SplitTableEntityRouter.RouteAsync<T>(_entityInfo, _dbProvider, _ado, entityList.ToArray(), tableNames, cancellationToken).ConfigureAwait(false);
            foreach (var (tableName, routedEntities) in routed)
                totalAffected += await ExecuteOnTableAsync(routedEntities, tableName, cancellationToken).ConfigureAwait(false);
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

        if (_entities != null)
        {
            var entityList = _entities as ICollection<T> ?? _entities.ToArray();
            if (entityList.Count == 0)
                return 0;
            if (_splitTableService != null && _rowCountSplitTableService != null)
            {
                var allowedTables = new HashSet<string>(tableNames, StringComparer.OrdinalIgnoreCase);
                var timeGroups = SplitTableHelper.GroupByTimeTable(_entityInfo, entityList, _splitTableService, GetTableName());
                foreach (var (_, (timeTableName, groupEntities)) in timeGroups)
                {
                    var rowTables = await _rowCountSplitTableService.GetTableNamesAsync(timeTableName, _ado, cancellationToken).ConfigureAwait(false);
                    var routed = await SplitTableEntityRouter.RouteAsync<T>(_entityInfo, _dbProvider, _ado, groupEntities.ToArray(), rowTables, cancellationToken).ConfigureAwait(false);
                    foreach (var (tableName, routedEntities) in routed)
                    {
                        if (allowedTables.Contains(tableName))
                            totalAffected += await ExecuteOnTableAsync(routedEntities, tableName, cancellationToken).ConfigureAwait(false);
                    }
                }
            }
            else if (_splitTableService != null)
            {
                var allowedTables = new HashSet<string>(tableNames, StringComparer.OrdinalIgnoreCase);
                var groups = SplitTableHelper.GroupByTable(_entityInfo, entityList, _splitTableService, GetTableName());
                foreach (var (tableName, groupEntities) in groups)
                {
                    if (allowedTables.Contains(tableName))
                        totalAffected += await ExecuteOnTableAsync(groupEntities, tableName, cancellationToken).ConfigureAwait(false);
                }
            }
            else if (_rowCountSplitTableService != null)
            {
                var routed = await SplitTableEntityRouter.RouteAsync<T>(_entityInfo, _dbProvider, _ado, entityList.ToArray(), tableNames, cancellationToken).ConfigureAwait(false);
                foreach (var (tableName, routedEntities) in routed)
                    totalAffected += await ExecuteOnTableAsync(routedEntities, tableName, cancellationToken).ConfigureAwait(false);
            }
            else
            {
                throw new InvalidOperationException("Entity-based cross-table updates require a split-table routing service.");
            }
            return totalAffected;
        }

        foreach (var tableName in tableNames)
        {
            totalAffected += await ExecuteOnTableAsync(null, tableName, cancellationToken).ConfigureAwait(false);
        }

        return totalAffected;
    }

    /// <summary>
    /// 在指定表上执行更新
    /// </summary>
    private async Task<int> ExecuteOnTableAsync(IEnumerable<T>? entities, string tableName, CancellationToken cancellationToken)
    {
        var updatable = new UpdatableProvider<T>(_ado, _dbProvider, entities);
        updatable._updateColumns = _updateColumns;
        updatable._ignoreColumns = _ignoreColumns;
        updatable._whereColumnNames = _whereColumnNames;
        updatable._customWhereClause = _customWhereClause;
        updatable._customWhereParams = _customWhereParams;
        updatable._batchSize = _batchSize;
        updatable._setColumnValueGetters = _setColumnValueGetters;
        updatable._setColumnSqlExpressions = _setColumnSqlExpressions;
        updatable._setColumnSqlParams = _setColumnSqlParams;
        updatable._tableNameOverride = tableName;
        updatable.UseParameterized = UseParameterized;

        return await updatable.ExecuteAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// 获取分表名称列表
    /// </summary>
    private Task<IReadOnlyList<string>> GetSplitTableNamesAsync(CancellationToken cancellationToken)
    {
        return SplitTableResolver.GetSplitTableNamesAsync(
            GetTableName(), _splitTableContext, _splitTableService, _rowCountSplitTableService, _ado, cancellationToken);
    }



    /// <inheritdoc/>
    public List<(string Sql, Dictionary<string, object?> Parameters)> ToSqlList()
    {
        var updateColumns = GetUpdateColumns();
        var useCustomWhere = _customWhereClause != null;

        var entityList = _entities is ICollection<T> values ? values : _entities?.ToArray();
        var totalCount = entityList?.Count ?? 0;


        var effectiveEntityInfo = GetEffectiveEntityInfo();
        var sqlRewritePlans = new Dictionary<string, SqlParameterRewritePlan>(StringComparer.Ordinal);

        IReadOnlyList<EntityColumnInfo>? whereColumns = null;

        string baseSql;

        if (!useCustomWhere)
        {
            whereColumns = GetWhereColumns();
        }

        if (updateColumns.Length == 0)
        {
            return [];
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
                var setBuilder = new StringBuilder(updateColumns.Length * 32);

                for (var columnIndex = 0; columnIndex < updateColumns.Length; columnIndex++)
                {
                    if (columnIndex > 0)
                        setBuilder.Append(", ");
                    var col = updateColumns[columnIndex];
                    var colSql = _dbProvider.QuoteName(col.ColumnName);
                    setBuilder.Append(colSql).Append(" = ");

                    if (_setColumnSqlExpressions != null && _setColumnSqlExpressions.TryGetValue(col.PropertyName, out var sqlExpr))
                    {
                        var sqlParams = _setColumnSqlParams != null && _setColumnSqlParams.TryGetValue(col.PropertyName, out var expressionParams)
                            ? expressionParams
                            : [];
                        if (batch && sqlParams.Count > 0)
                        {
                            if (!sqlRewritePlans.TryGetValue(sqlExpr, out var plan) || !plan.MatchesParameters(sqlParams))
                            {
                                plan = SqlParameterRewritePlan.Create(sqlExpr, sqlParams);
                                sqlRewritePlans[sqlExpr] = plan;
                            }
                            plan.AppendTo(setBuilder, row);
                        }
                        else
                        {
                            setBuilder.Append(sqlExpr);
                        }

                        foreach (var (name, value) in sqlParams)
                        {
                            var paramName = GetScopedParameterName(name, row, batch);
                            parameters.Add(paramName, value ?? DBNull.Value);
                        }
                    }
                    else
                    {
                        var paramName = batch
                            ? $"{_dbProvider.ParameterPrefix}{row}_{col.ColumnName}"
                            : $"{_dbProvider.ParameterPrefix}{col.ColumnName}";
                        var value = GetConvertedValue(entity, col);
                        setBuilder.Append(paramName);
                        parameters.Add(paramName, value);
                    }
                }

                var whereClause = useCustomWhere
                    ? RewriteSqlParameters(_customWhereClause!, _customWhereParams ?? [], row, batch, sqlRewritePlans)
                    : string.Join(" AND ", whereColumns!.Select(c => $"{_dbProvider.QuoteName(c.ColumnName)} = {_dbProvider.ParameterPrefix}{(batch ? $"w_{row}_" : "w_")}{c.ColumnName}"));

                baseSql = $"UPDATE {tableName} SET {setBuilder} WHERE {whereClause}";
            }
            else if (!useCustomWhere)
            {
                baseSql = _dbProvider.SqlBuilder.BuildUpdate(effectiveEntityInfo, updateColumns, whereColumns!, prefix);
            }
            else
            {
                var setSql = _dbProvider.SqlBuilder.BuildUpdateSet(effectiveEntityInfo, updateColumns, prefix);
                baseSql = $"{setSql} WHERE {RewriteSqlParameters(_customWhereClause!, _customWhereParams ?? [], row, batch, sqlRewritePlans)}";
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
                        var paramName = GetScopedParameterName(ParameterName, row, batch);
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
                        var paramName = GetScopedParameterName(ParameterName, row, batch);

                        parameters.Add(paramName, ParameterValue ?? DBNull.Value);
                    }
                }
            }
        }
    }



    /// <summary>
    /// 为批量SQL表达式生成行级参数名，并同步改写SQL中的完整参数标记。
    /// </summary>
    private static string RewriteSqlParameters(string sql, IReadOnlyList<(string Name, object? Value)> sqlParams, int row, bool batch, Dictionary<string, SqlParameterRewritePlan> plans)
    {
        if (!batch || sqlParams.Count == 0)
            return sql;
        if (!plans.TryGetValue(sql, out var plan) || !plan.MatchesParameters(sqlParams))
        {
            plan = SqlParameterRewritePlan.Create(sql, sqlParams);
            plans[sql] = plan;
        }
        return plan.Rewrite(row);
    }

    /// <summary>
    /// 判断字符是否属于SQL标识符。
    /// </summary>
    private static bool IsSqlIdentifierCharacter(char value) => char.IsLetterOrDigit(value) || value == '_';

    /// <summary>
    /// 一次扫描 SQL 后缓存字面片段和参数 token，批量更新时只替换参数名。
    /// </summary>
    private sealed class SqlParameterRewritePlan
    {
        /// <summary>原始 SQL 文本。</summary>
        private readonly string _original;
        /// <summary>一次扫描得到的字面片段和参数 token。</summary>
        private readonly (string Text, string? ParameterName)[] _tokens;
        /// <summary>指示 SQL 是否包含可改写参数。</summary>
        private readonly bool _hasParameters;
        /// <summary>创建计划时使用的参数顺序。</summary>
        private readonly string[] _parameterNames;

        /// <summary>保存一次扫描得到的 SQL 片段、参数 token 和参数顺序。</summary>
        private SqlParameterRewritePlan(string original, (string Text, string? ParameterName)[] tokens, bool hasParameters, string[] parameterNames)
        {
            _original = original;
            _tokens = tokens;
            _hasParameters = hasParameters;
            _parameterNames = parameterNames;
        }

        /// <summary>扫描 SQL 并记录可替换参数 token 与不可执行字面片段。</summary>
        public static SqlParameterRewritePlan Create(string sql, IReadOnlyList<(string Name, object? Value)> parameters)
        {
            var tokens = new List<(string Text, string? ParameterName)>();
            var literalStart = 0;
            var hasParameters = false;
            for (var index = 0; index < sql.Length;)
            {
                var current = sql[index];
                if (current is '\'' or '"' or '`' or '[' || (current == '-' && index + 1 < sql.Length && sql[index + 1] == '-') || (current == '/' && index + 1 < sql.Length && sql[index + 1] == '*'))
                {
                    index = SkipSqlLiteralOrComment(sql, index);
                    continue;
                }
                var matchedName = FindParameterAt(sql, index, parameters);
                if (matchedName == null)
                {
                    index++;
                    continue;
                }
                if (index > literalStart)
                    tokens.Add((sql[literalStart..index], null));
                tokens.Add((string.Empty, matchedName));
                hasParameters = true;
                index += matchedName.Length;
                literalStart = index;
            }
            if (literalStart < sql.Length)
                tokens.Add((sql[literalStart..], null));
            return new SqlParameterRewritePlan(sql, [.. tokens], hasParameters, parameters.Select(parameter => parameter.Name).ToArray());
        }

        /// <summary>确认缓存计划对应当前 SQL 参数名称集合。</summary>
        public bool MatchesParameters(IReadOnlyList<(string Name, object? Value)> parameters)
        {
            if (_parameterNames.Length != parameters.Count)
                return false;
            for (var index = 0; index < _parameterNames.Length; index++)
            {
                if (!string.Equals(_parameterNames[index], parameters[index].Name, StringComparison.Ordinal))
                    return false;
            }
            return true;
        }

        /// <summary>按当前行号生成带作用域参数名的 SQL。</summary>
        public string Rewrite(int row)
        {
            if (!_hasParameters)
                return _original;
            var builder = new StringBuilder(_original.Length + _tokens.Length * 8);
            AppendTo(builder, row);
            return builder.ToString();
        }

        /// <summary>
        /// 将已缓存的 token 计划直接追加到目标 SQL builder，避免每个表达式先生成完整字符串。
        /// </summary>
        public void AppendTo(StringBuilder builder, int row)
        {
            foreach (var token in _tokens)
                builder.Append(token.ParameterName == null ? token.Text : GetScopedParameterName(token.ParameterName, row, true));
        }

        /// <summary>在指定偏移查找最长且边界完整的参数 token。</summary>
        private static string? FindParameterAt(string sql, int index, IReadOnlyList<(string Name, object? Value)> parameters)
        {
            string? match = null;
            for (var parameterIndex = 0; parameterIndex < parameters.Count; parameterIndex++)
            {
                var name = parameters[parameterIndex].Name;
                if (name.Length == 0 || (match != null && name.Length <= match.Length) || index + name.Length > sql.Length || !sql.AsSpan(index, name.Length).SequenceEqual(name.AsSpan()))
                    continue;
                var end = index + name.Length;
                if ((index > 0 && IsSqlIdentifierCharacter(sql[index - 1])) || (end < sql.Length && IsSqlIdentifierCharacter(sql[end])))
                    continue;
                match = name;
            }
            return match;
        }

        /// <summary>跳过字符串、引用标识符和注释，防止误改写其中的参数文本。</summary>
        private static int SkipSqlLiteralOrComment(string sql, int index)
        {
            if (sql[index] == '-' && index + 1 < sql.Length && sql[index + 1] == '-')
            {
                index += 2;
                while (index < sql.Length && sql[index] is not ('\r' or '\n')) index++;
                return index;
            }
            if (sql[index] == '/' && index + 1 < sql.Length && sql[index + 1] == '*')
            {
                index += 2;
                while (index + 1 < sql.Length && !(sql[index] == '*' && sql[index + 1] == '/')) index++;
                return Math.Min(sql.Length, index + 2);
            }
            var closing = sql[index] == '[' ? ']' : sql[index];
            index++;
            while (index < sql.Length)
            {
                if (sql[index] == closing)
                {
                    index++;
                    if (index < sql.Length && sql[index] == closing) { index++; continue; }
                    break;
                }
                index++;
            }
            return index;
        }
    }

    /// <summary>
    /// 生成单行或批量SQL实际使用的参数名。
    /// </summary>
    private static string GetScopedParameterName(string name, int row, bool batch) => batch ? $"{name}_{row}" : name;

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


    /// <summary>
    /// SetColumns生成的逐实体值计算器。
    /// </summary>
    protected Dictionary<string, Func<T?, object?>>? _setColumnValueGetters;
    /// <summary>
    /// SetColumns生成的SQL表达式。
    /// </summary>
    protected Dictionary<string, string>? _setColumnSqlExpressions;
    /// <summary>
    /// SQL表达式对应的参数集合。
    /// </summary>
    protected Dictionary<string, List<(string Name, object? Value)>>? _setColumnSqlParams;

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
    public IUpdatable<T> SetColumns(Expression<Func<T, T>> columns)
    {
        ArgumentNullException.ThrowIfNull(columns);
        _updateColumns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        _setColumnValueGetters = new Dictionary<string, Func<T?, object?>>(StringComparer.OrdinalIgnoreCase);
        _setColumnSqlExpressions = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        _setColumnSqlParams = new Dictionary<string, List<(string Name, object? Value)>>(StringComparer.OrdinalIgnoreCase);

        if (columns.Body is not MemberInitExpression memberInit)
            throw new ArgumentException("Only new { ... } or new T { ... } form expressions are supported", nameof(columns));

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
                var (sql, parameters) = visitor.Resolve(Expression.Lambda(assignment.Expression, columns.Parameters), ref _whereIndex);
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
    public bool UseParameterized { get; set; } = true;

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
    /// <param name="sql">SQL字符串</param>
    /// <param name="parameters">参数字典</param>
    /// <returns>SQL字符串和DbParameter数组</returns>
    public (string Sql, DbParameter[] Parameters) ToSqlString(string sql, Dictionary<string, object?> parameters)
    {

        if (UseParameterized)
        {
            var dbParameters = parameters.Select(p => CreateParameter(
                p.Key,
                p.Value ?? DBNull.Value,
                ResolveParameterColumn(p.Key))).ToArray();
            return (sql, dbParameters);
        }
        else
        {

            var formattedSql = SqlStringHelper.GetSqlString(_dbProvider.ParameterPrefix, sql, parameters, _dbProvider.DbBind);
            return (formattedSql, Array.Empty<DbParameter>());
        }
    }

    /// <summary>
    /// 根据参数名解析对应的实体列，供数据库 provider 设置列专用参数类型。
    /// </summary>
    /// <param name="parameterName">SQL 参数名。</param>
    /// <returns>匹配的实体列；无法匹配时返回空值。</returns>
    protected virtual EntityColumnInfo? ResolveParameterColumn(string parameterName)
    {
        var normalizedName = parameterName;
        var parameterPrefix = _dbProvider.ParameterPrefix;
        if (normalizedName.StartsWith(parameterPrefix, StringComparison.Ordinal))
            normalizedName = normalizedName[parameterPrefix.Length..];

        if (_entityInfo.ParameterColumnKeys.TryGetValue(normalizedName, out var column))
            return column;

        var separatorIndex = normalizedName.LastIndexOf('_');
        if (separatorIndex <= 0 || !int.TryParse(normalizedName[(separatorIndex + 1)..], out _))
            return null;

        var baseName = normalizedName[..separatorIndex];
        return _entityInfo.ParameterColumnKeys.TryGetValue(baseName, out column) ? column : null;
    }

    /// <summary>
    /// 创建更新参数；具体数据库可依据列元数据补充 provider 专用类型信息。
    /// </summary>
    /// <param name="parameterName">SQL 参数名。</param>
    /// <param name="parameterValue">参数值。</param>
    /// <param name="column">参数对应的实体列。</param>
    /// <returns>创建的数据库参数。</returns>
    protected virtual DbParameter CreateParameter(string parameterName, object? parameterValue, EntityColumnInfo? column)
    {
        return _dbProvider.CreateParameter(parameterName, parameterValue ?? DBNull.Value);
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
    /// 获取AOP处理后的值
    /// 注意：此方法会触发 OnDataExecuting AOP 回调，且回调中修改的值会写回原始实体对象
    /// </summary>
    protected virtual object GetAopValue(T entity, EntityColumnInfo column, DataExecutingType dataExecutingType, object? currentValue = null)
    {
        return AopHelper.GetAopValue(entity, column, GetTableName(), dataExecutingType, currentValue, _ado.Aop, DataExecutingEventArgsPool);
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
