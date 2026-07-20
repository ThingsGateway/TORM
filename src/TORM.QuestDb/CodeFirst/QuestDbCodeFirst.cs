//------------------------------------------------------------------------------
//  此代码版权声明为全文件覆盖，如有原作者特别声明，会在下方手动补充
//  此代码版权（除特别声明外的代码）归作者本人Diego所有
//  源代码使用协议遵循本仓库的开源协议及附加协议
//  Gitee源代码仓库：https://gitee.com/diego2098/ThingsGateway
//  Github源代码仓库：https://github.com/kimdiego2098/ThingsGateway
//  使用文档：https://runtime.thingsgateway.cn/
//  QQ群：605534569
//------------------------------------------------------------------------------

using QuestDbDriver;

namespace TORM;

/// <summary>
/// QuestDB CodeFirst实现
/// </summary>
public class QuestDbCodeFirst : ICodeFirst
{
    private readonly QuestDbClient _client;

    /// <summary>
    /// 自定义表名覆盖（用于分表场景）
    /// </summary>
    private string? _tableNameOverride;

    /// <summary>
    /// 自定义TTL覆盖
    /// </summary>
    private string? _ttlOverride;

    /// <summary>
    /// 自定义分区类型覆盖
    /// </summary>
    private QuestDbPartitionBy? _partitionByOverride;

    /// <summary>
    /// 自定义分区列覆盖
    /// </summary>
    private string? _partitionColumnOverride;

    /// <summary>
    /// 自定义WAL覆盖
    /// </summary>
    private bool? _walOverride;

    /// <summary>
    /// 自定义O3覆盖
    /// </summary>
    private bool? _o3Override;

    /// <summary>
    /// 构造函数
    /// </summary>
    public QuestDbCodeFirst(string connectionString)
    {
        var builder = new ConnectionStringBuilder(connectionString);
        _client = new QuestDbClient(builder);
    }

    /// <inheritdoc/>
    public ICodeFirst As(string tableName)
    {
        _tableNameOverride = tableName;
        return this;
    }

    /// <summary>
    /// 设置TTL（数据保留时间）
    /// </summary>
    /// <param name="ttl">TTL值，如 "30d", "7d", "1h" 等</param>
    /// <returns>返回当前实例以支持链式调用</returns>
    public QuestDbCodeFirst WithTtl(string ttl)
    {
        _ttlOverride = ttl;
        return this;
    }

    /// <summary>
    /// 设置分区方式
    /// </summary>
    /// <param name="partitionBy">分区类型（Hour, Day, Month, Year）</param>
    /// <returns>返回当前实例以支持链式调用</returns>
    public QuestDbCodeFirst WithPartitionBy(QuestDbPartitionBy partitionBy)
    {
        _partitionByOverride = partitionBy;
        return this;
    }

    /// <summary>
    /// 设置分区列
    /// </summary>
    /// <param name="partitionColumn">分区列名</param>
    /// <returns>返回当前实例以支持链式调用</returns>
    public QuestDbCodeFirst WithPartitionColumn(string partitionColumn)
    {
        _partitionColumnOverride = partitionColumn;
        return this;
    }

    /// <summary>
    /// 设置是否启用WAL
    /// </summary>
    /// <param name="enable">是否启用WAL</param>
    /// <returns>返回当前实例以支持链式调用</returns>
    public QuestDbCodeFirst WithWal(bool enable = true)
    {
        _walOverride = enable;
        return this;
    }

    /// <summary>
    /// 设置是否启用O3
    /// </summary>
    /// <param name="enable">是否启用O3</param>
    /// <returns>返回当前实例以支持链式调用</returns>
    public QuestDbCodeFirst WithO3(bool enable = true)
    {
        _o3Override = enable;
        return this;
    }

    /// <inheritdoc/>
    public Task InitDatabaseAsync(CancellationToken cancellationToken = default)
    {
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task InitTableAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(CancellationToken cancellationToken = default) where T : class
    {
        var entityInfo = EntityInfo.GetEntityInfo<T>();
        var tableName = _tableNameOverride ?? entityInfo.TableName;
        return InitTableAsync(tableName, entityInfo, cancellationToken);
    }

    /// <inheritdoc/>
    public Task InitTableAsync([DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] Type type, CancellationToken cancellationToken = default)
    {
        var entityInfo = EntityInfo.GetEntityInfo(type);
        var tableName = _tableNameOverride ?? entityInfo.TableName;
        return InitTableAsync(tableName, entityInfo, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task InitTableAsync(string tableName, EntityInfo entityInfo, CancellationToken cancellationToken = default)
    {
        var sql = BuildCreateTableSql(tableName, entityInfo);
        await _client.ExecuteAsync(sql, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<bool> TableExistsAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(CancellationToken cancellationToken = default) where T : class
    {
        var entityInfo = EntityInfo.GetEntityInfo<T>();
        var sql = $"SELECT count(*) FROM tables() WHERE table_name = '{entityInfo.TableName}'";
        var response = await _client.QueryAsync(sql, cancellationToken).ConfigureAwait(false);
        if (response.Dataset == null || response.Dataset.Count == 0)
            return false;

        var value = response.Dataset[0][0];
        if (value is System.Text.Json.JsonElement jsonElement)
        {
            return jsonElement.GetInt64() > 0;
        }

        return Convert.ToInt64(value) > 0;
    }

    /// <summary>
    /// 构建CREATE TABLE SQL语句
    /// </summary>
    private string BuildCreateTableSql(string tableName, EntityInfo entityInfo)
    {
        var columns = entityInfo.Columns;
        var columnDefs = new List<string>();
        string? timestampColumn = null;

        foreach (var col in columns)
        {
            var colType = GetQuestDbType(col);
            var colDef = $"\"{col.ColumnName}\" {colType}";

            if (col.IsPrimaryKey)
            {
                colDef += " NOT NULL";
            }
            else if (!col.IsNullable && !col.QuestDbIsSymbol)
            {
                colDef += " NOT NULL";
            }

            columnDefs.Add(colDef);

            if (col.QuestDbIsTimestamp)
            {
                timestampColumn = col.ColumnName;
            }
        }

        var sql = $"CREATE TABLE IF NOT EXISTS \"{tableName}\" ({string.Join(", ", columnDefs)})";

        if (timestampColumn != null)
        {
            sql += $" TIMESTAMP(\"{timestampColumn}\")";
        }

        var partitionBy = _partitionByOverride ?? entityInfo.QuestDbPartitionBy;
        if (partitionBy != QuestDbPartitionBy.None)
        {
            var partitionColumn = _partitionColumnOverride ?? entityInfo.QuestDbPartitionColumn ?? timestampColumn;
            if (!string.IsNullOrEmpty(partitionColumn))
            {
                var partitionStr = partitionBy switch
                {
                    QuestDbPartitionBy.Hour => "HOUR",
                    QuestDbPartitionBy.Day => "DAY",
                    QuestDbPartitionBy.Month => "MONTH",
                    QuestDbPartitionBy.Year => "YEAR",
                    _ => "DAY"
                };
                sql += $" PARTITION BY {partitionStr}";
            }
        }

        var ttl = _ttlOverride ?? entityInfo.QuestDbTtl;
        if (!string.IsNullOrEmpty(ttl))
        {
            sql += $" TTL {ttl}";
        }

        var enableWal = _walOverride ?? entityInfo.QuestDbEnableWal;
        if (enableWal)
        {
            sql += " WAL";
        }

        var enableO3 = _o3Override ?? entityInfo.QuestDbO3;
        if (!enableO3)
        {
            sql += " DISABLE O3";
        }

        return sql;
    }

    /// <summary>
    /// 获取QuestDB列类型
    /// </summary>
    private static string GetQuestDbType(EntityColumnInfo col)
    {
        var type = Nullable.GetUnderlyingType(col.PropertyType) ?? col.PropertyType;

        if (col.IsJson)
            return "STRING";

        if (col.QuestDbIsSymbol && type == typeof(string))
        {
            var symbolDef = "SYMBOL";
            if (col.QuestDbSymbolIndex)
            {
                symbolDef += " INDEX";
            }
            if (!col.QuestDbCache)
            {
                symbolDef += " NOCACHE";
            }
            return symbolDef;
        }

        if (type == typeof(DateTime))
            return "TIMESTAMP";

        if (type == typeof(DateTimeOffset))
            return "TIMESTAMP";

        if (type == typeof(bool))
            return "BOOLEAN";

        if (type == typeof(byte) || type == typeof(sbyte))
            return "BYTE";

        if (type == typeof(short) || type == typeof(ushort))
            return "SHORT";

        if (type == typeof(int) || type == typeof(uint))
            return "INT";

        if (type == typeof(long) || type == typeof(ulong))
            return "LONG";

        if (type == typeof(float))
            return "FLOAT";

        if (type == typeof(double))
            return "DOUBLE";

        if (type == typeof(decimal))
            return "DOUBLE";

        if (type == typeof(string) || type == typeof(char))
            return "STRING";

        if (type == typeof(byte[]))
            return "BINARY";

        if (type == typeof(Guid))
            return "STRING";

        return "STRING";
    }
}
