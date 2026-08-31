//------------------------------------------------------------------------------
//  此代码版权声明为全文件覆盖，如有原作者特别声明，会在下方手动补充
//  此代码版权（除特别声明外的代码）归作者本人Diego所有
//  源代码使用协议遵循本仓库的开源协议及附加协议
//  Gitee源代码仓库：https://gitee.com/diego2098/ThingsGateway
//  Github源代码仓库：https://github.com/kimdiego2098/ThingsGateway
//  使用文档：https://runtime.thingsgateway.cn/
//  QQ群：605534569
//------------------------------------------------------------------------------

using MySqlConnector;

using System.Globalization;
using System.Text;

namespace TORM;

/// <summary>
/// MySQL 大数据批量操作，使用原生MySqlBulkLoader（LOAD DATA LOCAL INFILE）
/// </summary>
public class MySqlBulkCopyProvider<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T> : BulkCopyProvider<T> where T : class
{
    /// <summary>
    /// 构造函数
    /// </summary>
    /// <param name="ado">ADO操作对象</param>
    /// <param name="dbProvider">数据库提供程序</param>
    public MySqlBulkCopyProvider(IAdo ado, IDbProvider dbProvider) : base(ado, dbProvider) { }

    /// <inheritdoc/>
    public override async Task<int> BulkInsertAsync(IEnumerable<T> entities, CancellationToken cancellationToken = default)
    {
        if (_splitTableContext.EnableSplitTable && (_splitTableService != null || _rowCountSplitTableService != null))
        {
            return await BulkInsertWithSplitTableAsync(entities, cancellationToken).ConfigureAwait(false);
        }

        var insertColumns = GetInsertColumns();
        var connection = await _ado.GetOpenedConnectionAsync(cancellationToken).ConfigureAwait(false);
        var mysqlConnection = (MySqlConnection)connection;
        return await BulkLoadAsync(mysqlConnection, GetTableName(), entities, insertColumns, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    protected override BulkCopyProvider<T> CreateInstanceForTable(string tableName)
    {
        var instance = new MySqlBulkCopyProvider<T>(_ado, _dbProvider);
        instance._whereColumnNames = _whereColumnNames;
        instance._updateColumnNames = _updateColumnNames;
        instance._tableNameOverride = tableName;
        instance.BatchSize = BatchSize;
        return instance;
    }

    /// <inheritdoc/>
    public override async Task<int> BulkUpdateAsync(IEnumerable<T> entities, CancellationToken cancellationToken = default)
    {
        var keyColumns = GetWhereColumns();
        var updateColumns = GetUpdateColumns(keyColumns);
        if (updateColumns.Length == 0)
            throw new InvalidOperationException($"Entity {typeof(T).Name} has no updatable columns");

        var allColumns = _entityInfo.Columns.Where(c => !c.IsIdentity).ToArray();
        var tempTableName = CreateTemporaryTableName();

        bool ownTransaction = _ado.Transaction == null;
        if (ownTransaction)
            await _ado.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var connection = await _ado.GetOpenedConnectionAsync(cancellationToken).ConfigureAwait(false);
            var mysqlConnection = (MySqlConnection)connection;

            var createTempSql = BuildCreateTempTableSql(tempTableName, allColumns);
            await _ado.ExecuteNonQueryAsync(createTempSql, null, cancellationToken).ConfigureAwait(false);

            try
            {
                await BulkLoadAsync(mysqlConnection, tempTableName, entities, allColumns, cancellationToken).ConfigureAwait(false);

                var updateSql = BuildJoinUpdateSql(tempTableName, updateColumns, keyColumns);

                var result = await _ado.ExecuteNonQueryAsync(updateSql, null, cancellationToken).ConfigureAwait(false);

                if (ownTransaction)
                    await _ado.CommitTransactionAsync(cancellationToken).ConfigureAwait(false);
                return result;
            }
            finally
            {
                var result = await _ado.ExecuteNonQueryAsync($"DROP TABLE IF EXISTS `{tempTableName}`", null, cancellationToken).ConfigureAwait(false);

            }
        }
        catch
        {
            if (ownTransaction && _ado.Transaction != null)
                await _ado.RollbackTransactionAsync(cancellationToken).ConfigureAwait(false);
            throw;
        }
    }

    /// <inheritdoc/>
    /// <remarks>临时表保留全部源列，冲突更新可直接读取仅更新列。</remarks>
    public override async Task<int> BulkMergeAsync(IEnumerable<T> entities, CancellationToken cancellationToken = default)
    {
        if (HasCustomWhereColumns)
            return await base.BulkMergeAsync(entities, cancellationToken).ConfigureAwait(false);

        var primaryKeys = _entityInfo.PrimaryKeys;
        if (primaryKeys.Count == 0)
            throw new InvalidOperationException($"Entity {typeof(T).Name} has no primary key defined, cannot execute bulk insert or update");

        var updateColumns = GetUpdateColumns(primaryKeys);
        if (updateColumns.Length == 0)
            throw new InvalidOperationException($"Entity {typeof(T).Name} has no updatable columns");
        var allColumns = _entityInfo.Columns.Where(c => !c.IsIdentity).ToArray();
        var tempTableName = CreateTemporaryTableName();

        bool ownTransaction = _ado.Transaction == null;
        if (ownTransaction)
            await _ado.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var connection = await _ado.GetOpenedConnectionAsync(cancellationToken).ConfigureAwait(false);
            var createTempSql = BuildCreateTempTableSql(tempTableName, allColumns);
            await _ado.ExecuteNonQueryAsync(createTempSql, null, cancellationToken).ConfigureAwait(false);

            try
            {
                var mysqlConnection = (MySqlConnection)connection;
                await BulkLoadAsync(mysqlConnection, tempTableName, entities, allColumns, cancellationToken).ConfigureAwait(false);

                var upsertSql = BuildInsertSelectOnDuplicateKeySql(tempTableName, GetInsertColumns(), updateColumns);
                var result = await _ado.ExecuteNonQueryAsync(upsertSql, null, cancellationToken).ConfigureAwait(false);

                if (ownTransaction)
                    await _ado.CommitTransactionAsync(cancellationToken).ConfigureAwait(false);
                return result;
            }
            finally
            {
                await _ado.ExecuteNonQueryAsync($"DROP TABLE IF EXISTS `{tempTableName}`", null, cancellationToken).ConfigureAwait(false);
            }
        }
        catch
        {
            if (ownTransaction && _ado.Transaction != null)
                await _ado.RollbackTransactionAsync(cancellationToken).ConfigureAwait(false);
            throw;
        }
    }

    /// <summary>
    /// 使用MySqlBulkLoader加载数据到指定表，流式写入临时文件以降低内存占用
    /// </summary>
    private async Task<int> BulkLoadAsync(MySqlConnection connection, string tableName, IEnumerable<T> entities, IReadOnlyList<EntityColumnInfo> columns, CancellationToken cancellationToken)
    {
        var tempFilePath = Path.Combine(Path.GetTempPath(), $"bulkload_{Guid.NewGuid():N}.tsv");
        try
        {
            WriteCsvToFile(tempFilePath, entities, columns);
            MySqlBulkLoader? loader = new MySqlBulkLoader(connection)
            {
                CharacterSet = "utf8mb4",
                FileName = tempFilePath,
                TableName = $"`{tableName}`",
                Local = true,
                FieldTerminator = "\t",
                LineTerminator = Environment.NewLine,
                NumberOfLinesToSkip = 0,
            };
            foreach (var col in columns)
                loader.Columns.Add(col.ColumnName);

            var result = await loader.LoadAsync(cancellationToken).ConfigureAwait(false);
            return result;
        }
        catch (MySqlException ex)
        {
            if (ex.Message.Contains("Loading local data is disabled"))
            {
                await this._ado.ExecuteNonQueryAsync("SET GLOBAL local_infile=1", null, cancellationToken).ConfigureAwait(false);
                MySqlBulkLoader? loader = new MySqlBulkLoader(connection)
                {
                    CharacterSet = "utf8mb4",
                    FileName = tempFilePath,
                    TableName = $"`{tableName}`",
                    Local = true,
                    FieldTerminator = "\t",
                    LineTerminator = "\r\n",
                    NumberOfLinesToSkip = 0,
                };
                foreach (var col in columns)
                    loader.Columns.Add(col.ColumnName);

                return await loader.LoadAsync(cancellationToken).ConfigureAwait(false);
            }
            else
            {
                throw;
            }
        }
        finally
        {
            try
            {
                File.Delete(tempFilePath);
            }
            catch
            {
            }
        }
    }


    /// <summary>
    /// 将实体列表流式写入 TSV 格式的临时文件
    /// </summary>
    private void WriteCsvToFile(string filePath, IEnumerable<T> entities, IReadOnlyList<EntityColumnInfo> columns)
    {
        using var writer = new StreamWriter(filePath, false, new UTF8Encoding(false));
        foreach (var entity in entities)
        {
            for (int i = 0; i < columns.Count; i++)
            {
                if (i > 0) writer.Write('\t');
                var col = columns[i];
                var value = col.PropertyInfo.GetValueFast(entity);

                if (col.IsJson)
                {
                    var jsonVal = _dbProvider.DbBind.SerializeJsonValue(value);
                    if (jsonVal is null or DBNull)
                        writer.Write("\\N");
                    else
                        writer.Write(EscapeTsvValue(jsonVal.ToString()!));
                }
                else
                {
                    var converted = _dbProvider.DbBind.ConvertParameterValue(value, col.PropertyType);
                    if (converted is null or DBNull)
                    {
                        writer.Write("\\N");
                    }
                    else if (converted is DateTime dateTimeValue)
                    {
                        writer.Write(dateTimeValue.ToString("yyyy-MM-dd HH:mm:ss.ffffff", CultureInfo.InvariantCulture));
                    }
                    else if (converted is DateTimeOffset dateTimeOffsetValue)
                    {
                        writer.Write(dateTimeOffsetValue.DateTime.ToString("yyyy-MM-dd HH:mm:ss.ffffff", CultureInfo.InvariantCulture));
                    }
                    else if (converted is byte[] bytes)
                    {
                        writer.Write(Convert.ToBase64String(bytes));
                    }
                    else if (converted is bool boolValue)
                    {
                        writer.Write(boolValue ? '1' : '0');
                    }
                    else
                    {
                        writer.Write(EscapeTsvValue(Convert.ToString(converted, CultureInfo.InvariantCulture)!));
                    }
                }
            }
            writer.Write(Environment.NewLine);
        }
    }

    private static string EscapeTsvValue(string value)
    {
        return value
            .Replace("\\", "\\\\")
            .Replace("\t", "\\t")
            .Replace("\n", "\\n")
            .Replace("\r", "\\r");
    }

    private string BuildCreateTempTableSql(string tempTableName, IReadOnlyList<EntityColumnInfo> columns)
    {
        using var sb = new ValueStringBuilder();
        sb.Append($"CREATE TEMPORARY TABLE `{tempTableName}` (");
        for (int i = 0; i < columns.Count; i++)
        {
            if (i > 0) sb.Append(", ");
            var colDbType = columns[i].IsJson
                ? _dbProvider.DbBind.GetJsonDbTypeName()
                : _dbProvider.DbBind.GetDbTypeName(columns[i].PropertyType);
            sb.Append($"`{columns[i].ColumnName}` {colDbType}");
        }
        sb.Append(')');
        return sb.ToString();
    }

    private string BuildJoinUpdateSql(string tempTableName, IReadOnlyList<EntityColumnInfo> updateColumns, IReadOnlyList<EntityColumnInfo> primaryKeys)
    {
        using var sb = new ValueStringBuilder();
        sb.Append($"UPDATE `{GetTableName()}` t INNER JOIN `{tempTableName}` s ON ");
        for (int i = 0; i < primaryKeys.Count; i++)
        {
            if (i > 0) sb.Append(" AND ");
            sb.Append($"t.`{primaryKeys[i].ColumnName}` = s.`{primaryKeys[i].ColumnName}`");
        }
        sb.Append(" SET ");
        for (int i = 0; i < updateColumns.Count; i++)
        {
            if (i > 0) sb.Append(", ");
            sb.Append($"t.`{updateColumns[i].ColumnName}` = s.`{updateColumns[i].ColumnName}`");
        }
        return sb.ToString();
    }

    /// <summary>
    /// 生成不超过 MySQL 64 字符标识符上限的临时表名，并保留随机后缀避免并发冲突。
    /// </summary>
    internal string CreateTemporaryTableName()
    {
        const int maxIdentifierLength = 64;
        var suffix = Guid.NewGuid().ToString("N");
        var prefix = $"tmp_{GetTableName()}_";
        var prefixLength = Math.Min(prefix.Length, maxIdentifierLength - suffix.Length);
        return string.Concat(prefix.AsSpan(0, prefixLength), suffix);
    }

    /// <summary>
    /// 构建 MySQL 原生 INSERT SELECT 冲突更新语句，直接使用源行别名避免重复读取临时表。
    /// </summary>
    private string BuildInsertSelectOnDuplicateKeySql(string tempTableName, IReadOnlyList<EntityColumnInfo> insertColumns, IReadOnlyList<EntityColumnInfo> updateColumns)
    {
        using var sb = new ValueStringBuilder();
        sb.Append($"INSERT INTO `{GetTableName()}` (");
        for (int i = 0; i < insertColumns.Count; i++)
        {
            if (i > 0) sb.Append(", ");
            sb.Append($"`{insertColumns[i].ColumnName}`");
        }
        sb.Append(") SELECT ");
        for (int i = 0; i < insertColumns.Count; i++)
        {
            if (i > 0) sb.Append(", ");
            sb.Append($"`{insertColumns[i].ColumnName}`");
        }
        sb.Append($" FROM `{tempTableName}` AS source ON DUPLICATE KEY UPDATE ");
        for (int i = 0; i < updateColumns.Count; i++)
        {
            if (i > 0) sb.Append(", ");
            var column = updateColumns[i];
            sb.Append($"`{column.ColumnName}` = source.`{column.ColumnName}`");
        }
        return sb.ToString();
    }
}
