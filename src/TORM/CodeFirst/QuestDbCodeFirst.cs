//------------------------------------------------------------------------------
//  此代码版权声明为全文件覆盖，如有原作者特别声明，会在下方手动补充
//  此代码版权（除特别声明外的代码）归作者本人Diego所有
//  源代码使用协议遵循本仓库的开源协议及附加协议
//  Gitee源代码仓库：https://gitee.com/diego2098/ThingsGateway
//  Github源代码仓库：https://github.com/kimdiego2098/ThingsGateway
//  使用文档：https://thingsgateway.cn/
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
    /// 构造函数
    /// </summary>
    public QuestDbCodeFirst(string connectionString)
    {
        var builder = new ConnectionStringBuilder(connectionString);
        _client = new QuestDbClient(builder);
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
        return InitTableAsync(entityInfo.TableName, entityInfo, cancellationToken);
    }

    /// <inheritdoc/>
    public Task InitTableAsync([DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] Type type, CancellationToken cancellationToken = default)
    {
        var entityInfo = EntityInfo.GetEntityInfo(type);
        return InitTableAsync(entityInfo.TableName, entityInfo, cancellationToken);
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
    private static string BuildCreateTableSql(string tableName, EntityInfo entityInfo)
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
            else if (!col.IsNullable)
            {
                colDef += " NOT NULL";
            }

            columnDefs.Add(colDef);

            if (col.QuestDbIsTimestamp || col.PropertyType == typeof(DateTime) || col.PropertyType == typeof(DateTimeOffset))
            {
                if (timestampColumn == null || col.QuestDbIsTimestamp)
                {
                    timestampColumn = col.ColumnName;
                }
            }
        }

        var sql = $"CREATE TABLE IF NOT EXISTS \"{tableName}\" ({string.Join(", ", columnDefs)})";

        if (timestampColumn != null)
        {
            sql += $" TIMESTAMP(\"{timestampColumn}\")";
        }

        if (entityInfo.QuestDbPartitionBy != QuestDbPartitionBy.None)
        {
            var partitionColumn = entityInfo.QuestDbPartitionColumn ?? timestampColumn;
            if (!string.IsNullOrEmpty(partitionColumn))
            {
                var partitionStr = entityInfo.QuestDbPartitionBy switch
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

        if (!string.IsNullOrEmpty(entityInfo.QuestDbTtl))
        {
            sql += $" TTL {entityInfo.QuestDbTtl}";
        }

        if (entityInfo.QuestDbEnableWal)
        {
            sql += " WAL";
        }

        if (!entityInfo.QuestDbO3)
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
            var symbolCapacity = col.QuestDbSymbolCapacity > 0 ? col.QuestDbSymbolCapacity : 256;
            var symbolDef = $"SYMBOL({symbolCapacity})";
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
