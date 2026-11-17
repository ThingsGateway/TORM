using System.Globalization;
using System.Linq.Expressions;
using System.Text;

namespace TORM;

/// <summary>
/// 为实体查询提供数据库侧时间桶聚合能力。
/// </summary>
public partial class OrmQueryableProvider<T> where T : class
{
    /// <summary>
    /// 数据库结果中桶编号列的固定别名。
    /// </summary>
    private const string TimeBucketIndexAlias = "_torm_bucket_index";

    /// <summary>
    /// 数据库结果中聚合数值列的固定别名。
    /// </summary>
    private const string TimeBucketValueAlias = "_torm_bucket_value";

    /// <summary>
    /// 数据库结果中聚合状态列的固定别名。
    /// </summary>
    private const string TimeBucketStateAlias = "_torm_bucket_state";

    /// <summary>
    /// 联合数据源中桶内排序时间列的固定别名。
    /// </summary>
    private const string TimeBucketTimeAlias = "_torm_bucket_time";

    /// <summary>
    /// 首末值窗口查询中行号列的固定别名。
    /// </summary>
    private const string TimeBucketRowNumberAlias = "_torm_bucket_row_number";

    /// <summary>在数据库侧按时间桶聚合数值和状态，保留当前表名、分表范围及筛选条件。</summary>
    /// <typeparam name="TValue">数值列的 CLR 类型。</typeparam>
    /// <param name="timeSelector">用于桶编号和桶内排序的时间列。</param>
    /// <param name="valueSelector">聚合数值列。</param>
    /// <param name="stateSelector">随时间桶聚合的布尔状态列。</param>
    /// <param name="query">时间桶起点、宽度、聚合方式和返回上限。</param>
    /// <param name="cancellationToken">数据库读取取消令牌。</param>
    /// <returns>按桶编号升序排列的聚合结果。</returns>
    public async Task<List<OrmTimeBucketResult<TValue>>> ToTimeBucketListAsync<TValue>(
        Expression<Func<T, DateTime>> timeSelector,
        Expression<Func<T, TValue>> valueSelector,
        Expression<Func<T, bool>> stateSelector,
        OrmTimeBucketQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(timeSelector);
        ArgumentNullException.ThrowIfNull(valueSelector);
        ArgumentNullException.ThrowIfNull(stateSelector);
        ArgumentNullException.ThrowIfNull(query);
        if (query.BucketMilliseconds <= 0)
            throw new ArgumentOutOfRangeException(nameof(query.BucketMilliseconds), "Time bucket width must be positive.");
        if (query.Take <= 0)
            throw new ArgumentOutOfRangeException(nameof(query.Take), "Time bucket result limit must be positive.");

        var tables = await GetTimeBucketTableNamesAsync(cancellationToken).ConfigureAwait(false);
        if (tables.Count == 0)
            return [];

        var timeColumn = ResolveTimeBucketColumn(timeSelector);
        var valueColumn = ResolveTimeBucketColumn(valueSelector);
        var stateColumn = ResolveTimeBucketColumn(stateSelector);
        var parameters = new Dictionary<string, object?>(_whereParameters);
        var originParameter = AddTimeBucketParameter(parameters, "origin", query.Origin, typeof(DateTime));
        var bucketParameter = AddTimeBucketParameter(parameters, "milliseconds", query.BucketMilliseconds, typeof(int));
        var sql = BuildTimeBucketSql(
            tables,
            timeColumn,
            valueColumn,
            stateColumn,
            originParameter,
            bucketParameter,
            query.Aggregation,
            query.Take);
        var (commandSql, commandParameters) = ToSqlString(sql, parameters);
        var result = new List<OrmTimeBucketResult<TValue>>();
        using var reader = await _ado.ExecuteReaderAsync(commandSql, commandParameters, cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            result.Add(new OrmTimeBucketResult<TValue>
            {
                BucketIndex = Convert.ToInt64(reader[TimeBucketIndexAlias], CultureInfo.InvariantCulture),
                Value = ConvertTimeBucketValue<TValue>(reader[TimeBucketValueAlias]),
                State = Convert.ToInt32(reader[TimeBucketStateAlias], CultureInfo.InvariantCulture) != 0
            });
        }
        return result;
    }

    /// <summary>
    /// 解析当前查询实际覆盖的普通表或分表名称。
    /// </summary>
    /// <param name="cancellationToken">分表元数据读取取消令牌。</param>
    /// <returns>参与当前时间桶查询的物理表名。</returns>
    private async Task<IReadOnlyList<string>> GetTimeBucketTableNamesAsync(CancellationToken cancellationToken)
    {
        if (_splitTableContext.EnableCrossTable && (_splitTableService != null || _rowCountSplitTableService != null))
            return await GetSplitTableNamesAsync(cancellationToken).ConfigureAwait(false);
        return [GetTableName()];
    }

    /// <summary>
    /// 从单列选择表达式解析实体列元数据。
    /// </summary>
    /// <typeparam name="TProperty">列的 CLR 类型。</typeparam>
    /// <param name="selector">单列选择表达式。</param>
    /// <returns>对应的实体列元数据。</returns>
    private EntityColumnInfo ResolveTimeBucketColumn<TProperty>(Expression<Func<T, TProperty>> selector)
    {
        var propertyNames = ExpressionHelper.ExtractPropertyNames(selector);
        if (propertyNames.Count != 1)
            throw new NotSupportedException("Each time bucket selector must contain exactly one entity property.");
        var propertyName = propertyNames.Single();
        return _entityInfo.ParameterColumnKeys.TryGetValue(propertyName, out var column)
            ? column
            : throw new InvalidOperationException($"Property {propertyName} is not mapped to a database column.");
    }

    /// <summary>
    /// 添加不会与筛选参数冲突的时间桶内部参数。
    /// </summary>
    /// <param name="parameters">当前查询参数。</param>
    /// <param name="suffix">内部参数用途后缀。</param>
    /// <param name="value">参数值。</param>
    /// <param name="propertyType">参数对应的实体属性类型。</param>
    /// <returns>可直接写入 SQL 的参数名。</returns>
    private string AddTimeBucketParameter(Dictionary<string, object?> parameters, string suffix, object value, Type propertyType)
    {
        var index = 0;
        string parameterName;
        do
        {
            parameterName = $"{_dbProvider.ParameterPrefix}torm_bucket_{suffix}_{index++}";
        }
        while (ContainsParameterName(parameters, parameterName));
        parameters.Add(parameterName, _dbProvider.DbBind.ConvertParameterValue(value, propertyType));
        return parameterName;
    }

    /// <summary>
    /// 构建跨物理分表联合后再统一聚合的时间桶 SQL。
    /// </summary>
    /// <param name="tables">参与查询的物理表。</param>
    /// <param name="timeColumn">时间列元数据。</param>
    /// <param name="valueColumn">数值列元数据。</param>
    /// <param name="stateColumn">状态列元数据。</param>
    /// <param name="originParameter">查询起点参数名。</param>
    /// <param name="bucketParameter">桶宽参数名。</param>
    /// <param name="aggregation">数值聚合方式。</param>
    /// <param name="take">最多返回的桶数量。</param>
    /// <returns>可由当前数据库提供程序执行的参数化 SQL。</returns>
    private string BuildTimeBucketSql(
        IReadOnlyList<string> tables,
        EntityColumnInfo timeColumn,
        EntityColumnInfo valueColumn,
        EntityColumnInfo stateColumn,
        string originParameter,
        string bucketParameter,
        OrmTimeBucketAggregation aggregation,
        int take)
    {
        var quotedTime = _dbProvider.QuoteName(timeColumn.ColumnName);
        var quotedValue = _dbProvider.QuoteName(valueColumn.ColumnName);
        var quotedState = _dbProvider.QuoteName(stateColumn.ColumnName);
        var bucketExpression = _dbProvider.SqlBuilder.GetTimeBucketIndexExpression(quotedTime, originParameter, bucketParameter);
        var stateExpression = _dbProvider.SqlBuilder.GetBooleanToIntegerExpression(quotedState);
        var builder = new StringBuilder(1024 + tables.Count * 256);
        builder.Append("WITH _torm_bucket_source AS (");
        builder.Append(SplitTableSqlBuilder.BuildUnion(_dbProvider, tables, tableName =>
        {
            var branch = new StringBuilder("SELECT ");
            branch.Append(bucketExpression).Append(" AS ").Append(TimeBucketIndexAlias)
                .Append(", ").Append(quotedTime).Append(" AS ").Append(TimeBucketTimeAlias)
                .Append(", ").Append(quotedValue).Append(" AS ").Append(TimeBucketValueAlias)
                .Append(", ").Append(stateExpression).Append(" AS ").Append(TimeBucketStateAlias)
                .Append(" FROM ").Append(QuoteTimeBucketTable(tableName));
            AppendTimeBucketWhere(branch);
            return branch.ToString();
        }));
        builder.Append(')');
        AppendTimeBucketAggregate(builder, aggregation);
        _dbProvider.SqlBuilder.AppendPageSql(builder, take, null, $"{TimeBucketIndexAlias} ASC");
        return builder.ToString();
    }

    /// <summary>
    /// 为单个物理表追加当前查询已经收集的筛选条件。
    /// </summary>
    /// <param name="builder">正在构建的时间桶 SQL。</param>
    private void AppendTimeBucketWhere(StringBuilder builder)
    {
        if (_whereClauses.Count == 0)
            return;
        builder.Append(" WHERE ");
        builder.AppendJoin(" AND ", _whereClauses.Select(clause => $"({clause})"));
    }

    /// <summary>
    /// 根据聚合方式追加普通聚合或首末值窗口查询。
    /// </summary>
    /// <param name="builder">正在构建的时间桶 SQL。</param>
    /// <param name="aggregation">数值聚合方式。</param>
    private static void AppendTimeBucketAggregate(StringBuilder builder, OrmTimeBucketAggregation aggregation)
    {
        if (aggregation is OrmTimeBucketAggregation.First or OrmTimeBucketAggregation.Last)
        {
            var direction = aggregation == OrmTimeBucketAggregation.First ? "ASC" : "DESC";
            builder.Append(", _torm_bucket_ranked AS (SELECT ");
            builder.Append(TimeBucketIndexAlias);
            builder.Append(", ");
            builder.Append(TimeBucketValueAlias);
            builder.Append(", ");
            builder.Append(TimeBucketStateAlias);
            builder.Append(", ROW_NUMBER() OVER (PARTITION BY ");
            builder.Append(TimeBucketIndexAlias);
            builder.Append(" ORDER BY ");
            builder.Append(TimeBucketTimeAlias);
            builder.Append(' ');
            builder.Append(direction);
            builder.Append(") AS ");
            builder.Append(TimeBucketRowNumberAlias);
            builder.Append(" FROM _torm_bucket_source) SELECT ");
            builder.Append(TimeBucketIndexAlias);
            builder.Append(", ");
            builder.Append(TimeBucketValueAlias);
            builder.Append(", ");
            builder.Append(TimeBucketStateAlias);
            builder.Append(" FROM _torm_bucket_ranked WHERE ");
            builder.Append(TimeBucketRowNumberAlias);
            builder.Append(" = 1");
            return;
        }

        var aggregateFunction = aggregation switch
        {
            OrmTimeBucketAggregation.Average => "AVG",
            OrmTimeBucketAggregation.Minimum => "MIN",
            OrmTimeBucketAggregation.Maximum => "MAX",
            _ => throw new ArgumentOutOfRangeException(nameof(aggregation), aggregation, "Unsupported time bucket aggregate.")
        };
        builder.Append(" SELECT ");
        builder.Append(TimeBucketIndexAlias);
        builder.Append(", ");
        builder.Append(aggregateFunction);
        builder.Append('(');
        builder.Append(TimeBucketValueAlias);
        builder.Append(") AS ");
        builder.Append(TimeBucketValueAlias);
        builder.Append(", MIN(");
        builder.Append(TimeBucketStateAlias);
        builder.Append(") AS ");
        builder.Append(TimeBucketStateAlias);
        builder.Append(" FROM _torm_bucket_source GROUP BY ");
        builder.Append(TimeBucketIndexAlias);
    }

    /// <summary>
    /// 安全引用可能携带模式前缀的物理表名。
    /// </summary>
    /// <param name="tableName">物理表名。</param>
    /// <returns>按当前数据库方言引用后的表名。</returns>
    private string QuoteTimeBucketTable(string tableName)
    {
        return string.Join('.', tableName.Split('.').Select(part =>
        {
            var escaped = part.Replace(_dbProvider.QuoteRight, _dbProvider.QuoteRight + _dbProvider.QuoteRight, StringComparison.Ordinal);
            return $"{_dbProvider.QuoteLeft}{escaped}{_dbProvider.QuoteRight}";
        }));
    }

    /// <summary>
    /// 把数据库聚合值转换为调用方选择列的 CLR 类型。
    /// </summary>
    /// <typeparam name="TValue">目标数值类型。</typeparam>
    /// <param name="value">数据库读取值。</param>
    /// <returns>完成数据库类型归一化后的数值。</returns>
    private static TValue ConvertTimeBucketValue<TValue>(object value)
    {
        if (value == DBNull.Value)
            return default!;
        if (value is TValue typedValue)
            return typedValue;
        var targetType = Nullable.GetUnderlyingType(typeof(TValue)) ?? typeof(TValue);
        return (TValue)Convert.ChangeType(value, targetType, CultureInfo.InvariantCulture);
    }
}
