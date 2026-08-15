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

using System.Text;

using TUtility.Json.Extension;

namespace TORM;

/// <summary>
/// QuestDB批量复制提供程序（使用CSV流式导入）
/// </summary>
public class QuestDbBulkCopyProvider<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T> : BulkCopyProvider<T> where T : class
{
    /// <summary>
    /// 析构函数，确保QuestDbClient被正确释放
    /// </summary>
    ~QuestDbBulkCopyProvider()
    {
        QuestDbClient?.Dispose();
    }

    /// <summary>
    /// 构造函数
    /// </summary>
    public QuestDbBulkCopyProvider(IAdo ado, IDbProvider dbProvider) : base(ado, dbProvider)
    {
        BatchSize = 100000;
    }
    private QuestDbClient QuestDbClient;

    /// <inheritdoc/>
    public override async Task<int> BulkInsertAsync(IEnumerable<T> entities, CancellationToken cancellationToken = default)
    {
        if (_splitTableContext.EnableSplitTable && (_splitTableService != null || _rowCountSplitTableService != null))
        {
            return await BulkInsertWithSplitTableAsync(entities, cancellationToken).ConfigureAwait(false);
        }

        var entityList = entities;


#pragma warning disable CA2000 // 丢失范围之前释放对象
        var client = QuestDbClient ??= GetClient();
#pragma warning restore CA2000 // 丢失范围之前释放对象
        if (client == null)
        {
            throw new NotSupportedException("QuestDB BulkCopy requires a valid connection string");
        }

        var tableName = GetTableName();
        var insertColumns = _entityInfo.Columns
            .Where(c => !c.IsIdentity)
            .ToList();
        var timecol = _entityInfo.Columns.FirstOrDefault(c => c.QuestDbIsTimestamp);
        var schema = BuildSchema(insertColumns);

        int totalAffected = 0;

        foreach (var batch in entityList.Chunk(BatchSize))
        {
            string? tempFilePath = null;
            try
            {
                tempFilePath = Path.GetTempFileName();
                await WriteCsvToFileAsync(tempFilePath, batch, insertColumns, cancellationToken).ConfigureAwait(false);

#pragma warning disable CA2007
#pragma warning disable CA2000 // 丢失范围之前释放对象
                await using var fileStream = new FileStream(tempFilePath, FileMode.Open, FileAccess.Read, FileShare.Read, 8192, FileOptions.SequentialScan);
#pragma warning restore CA2000 // 丢失范围之前释放对象
#pragma warning restore CA2007

                var response = await client.ImportCsvStreamAsync(fileStream, tableName, schema, timecol?.ColumnName, cancellationToken).ConfigureAwait(false);

                if (response.rowsImported > 0)
                {
                    totalAffected += (int)response.rowsImported;
                }
            }
            finally
            {
                if (tempFilePath != null && File.Exists(tempFilePath))
                {
                    try { File.Delete(tempFilePath); } catch { }
                }
            }
        }

        return totalAffected;
    }

    /// <inheritdoc/>
    protected override BulkCopyProvider<T> CreateInstanceForTable(string tableName)
    {
        var instance = new QuestDbBulkCopyProvider<T>(_ado, _dbProvider);
        instance._whereColumnNames = _whereColumnNames;
        instance._tableNameOverride = tableName;
        instance.BatchSize = BatchSize;
        return instance;
    }

    /// <inheritdoc/>
    public override Task<int> BulkUpdateAsync(IEnumerable<T> entities, CancellationToken cancellationToken = default)
    {
        throw new NotSupportedException("QuestDB does not support bulk update operations");
    }

    /// <inheritdoc/>
    public override Task<int> BulkMergeAsync(IEnumerable<T> entities, CancellationToken cancellationToken = default)
    {
        throw new NotSupportedException("QuestDB does not support bulk merge operations");
    }

    /// <summary>
    /// 获取QuestDB客户端
    /// </summary>
    private QuestDbClient? GetClient()
    {
        var connectionString = _ado.ConnectionConfig.ConnectionString;
        if (string.IsNullOrEmpty(connectionString))
            return null;

        var builder = new ConnectionStringBuilder(connectionString);
        return new QuestDbClient(builder);
    }

    /// <summary>
    /// 构建Schema JSON
    /// </summary>
    private static string BuildSchema(List<EntityColumnInfo> columns)
    {
        var schemaItems = new List<SchemaItem>();

        foreach (var col in columns)
        {
            var type = Nullable.GetUnderlyingType(col.PropertyType) ?? col.PropertyType;
            var dbType = col.IsJson || IsComplexType(type) ? "STRING" : GetQuestDbType(type);

            var item = new SchemaItem
            {
                Name = col.ColumnName,
                Type = dbType
            };

            if (dbType == "TIMESTAMP")
            {
                item.Pattern = "yyyy-MM-ddTHH:mm:ss.SSSUUU";
            }

            schemaItems.Add(item);
        }

        return schemaItems.ToSystemTextJsonString();
    }

    /// <summary>
    /// 获取QuestDB类型名称
    /// </summary>
    private static string GetQuestDbType(Type type)
    {
        if (type == typeof(DateTime) || type == typeof(DateTimeOffset))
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

        return "STRING";
    }

    /// <summary>
    /// 判断是否为复杂类型
    /// </summary>
    private static bool IsComplexType(Type type)
    {
        if (type.IsPrimitive || type == typeof(string) || type == typeof(char) ||
            type == typeof(Guid) || type == typeof(TimeSpan) || type == typeof(DateTime) ||
            type == typeof(DateTimeOffset) || type == typeof(decimal))
        {
            return false;
        }

        return true;
    }

    /// <summary>
    /// 将CSV数据写入文件
    /// </summary>
    private static async Task WriteCsvToFileAsync(string filePath, IList<T> entities, List<EntityColumnInfo> columns, CancellationToken cancellationToken)
    {
#pragma warning disable CA2007
        await using var fileStream = new FileStream(filePath, FileMode.Create, FileAccess.Write, FileShare.None, 8192);
        await using var writer = new StreamWriter(fileStream, Encoding.UTF8);
#pragma warning restore CA2007

        await writer.WriteLineAsync(string.Join(",", columns.Select(c => EscapeCsvField(c.ColumnName))).AsMemory(), cancellationToken).ConfigureAwait(false);

        foreach (var entity in entities)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var values = columns.Select(col =>
            {
                var value = col.PropertyInfo.GetValueFast(entity);
                return FormatCsvValue(value, col);
            });
            await writer.WriteLineAsync(string.Join(",", values).AsMemory(), cancellationToken).ConfigureAwait(false);
        }

        await writer.FlushAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// 格式化CSV值
    /// </summary>
    private static string FormatCsvValue(object? value, EntityColumnInfo col)
    {
        if (value == null || value == DBNull.Value)
            return string.Empty;

        var type = Nullable.GetUnderlyingType(col.PropertyType) ?? col.PropertyType;

        if (type == typeof(DateTime))
        {
            var dt = (DateTime)value;
            return dt.ToString("yyyy-MM-ddTHH:mm:ss.ffffff");
        }

        if (type == typeof(DateTimeOffset))
        {
            var dto = (DateTimeOffset)value;
            return dto.ToString("yyyy-MM-ddTHH:mm:ss.ffffff", System.Globalization.CultureInfo.InvariantCulture);
        }

        if (type == typeof(bool))
        {
            return (bool)value ? "true" : "false";
        }

        if (type == typeof(double) || type == typeof(float))
        {
            return Convert.ToDouble(value).ToString("G17", System.Globalization.CultureInfo.InvariantCulture);
        }

        if (type == typeof(decimal))
        {
            return Convert.ToDecimal(value).ToString("G29", System.Globalization.CultureInfo.InvariantCulture);
        }

        if (col.IsJson || IsComplexType(type))
        {
            var json = value.ToSystemTextJsonString();
            return EscapeCsvField(json);
        }

        if (type.IsPrimitive || type == typeof(string) || type == typeof(char) || type == typeof(Guid) || type == typeof(TimeSpan))
        {
            var strValue = value.ToString() ?? string.Empty;
            return EscapeCsvField(strValue);
        }

        var complexJson = value.ToSystemTextJsonString();
        return EscapeCsvField(complexJson);
    }

    /// <summary>
    /// 转义CSV字段
    /// </summary>
    private static string EscapeCsvField(string field)
    {
        if (string.IsNullOrEmpty(field))
            return string.Empty;

        if (field.Contains(',') || field.Contains('"') || field.Contains('\n') || field.Contains('\r'))
        {
            return $"\"{field.Replace("\"", "\"\"")}\"";
        }

        return field;
    }
}
