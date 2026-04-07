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
using System.Text;
using TUtility.Json.Extension;

namespace TORM;

/// <summary>
/// QuestDB批量复制（独立实现，直接使用连接字符串）
/// </summary>
public class QuestDbBulkCopy<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T> where T : class
{
    private readonly string _connectionString;
    private readonly EntityInfo _entityInfo;
    private string? _tableNameOverride;
    private int _batchSize = 10000;

    /// <summary>
    /// 批次大小
    /// </summary>
    public int BatchSize
    {
        get => _batchSize;
        set => _batchSize = value > 0 ? value : 10000;
    }

    /// <summary>
    /// 构造函数
    /// </summary>
    public QuestDbBulkCopy(string connectionString)
    {
        _connectionString = connectionString;
        _entityInfo = EntityInfo.GetEntityInfo<T>();
    }

    /// <summary>
    /// 设置目标表名
    /// </summary>
    public QuestDbBulkCopy<T> As(string tableName)
    {
        _tableNameOverride = tableName;
        return this;
    }
    /// <summary>
    /// 分批
    /// </summary>
    public QuestDbBulkCopy<T> Page(int batchSize)
    {
        BatchSize = batchSize;
        return this;
    }
    /// <summary>
    /// 批量插入
    /// </summary>
    public async Task<int> BulkInsertAsync(IEnumerable<T> entities, CancellationToken cancellationToken = default)
    {
        var entityList = entities as IList<T> ?? entities.ToList();
        if (entityList.Count == 0)
            return 0;

#pragma warning disable CA2000 // 丢失范围之前释放对象
        var client = GetClient();
#pragma warning restore CA2000 // 丢失范围之前释放对象
        if (client == null)
        {
            throw new NotSupportedException("QuestDB BulkCopy需要有效的连接字符串");
        }

        var tableName = _tableNameOverride ?? _entityInfo.TableName;
        var insertColumns = _entityInfo.Columns
            .Where(c => !c.IsIdentity)
            .ToList();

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

                var response = await client.ImportCsvStreamAsync(fileStream, tableName, schema, cancellationToken).ConfigureAwait(false);

                if (response.RowsImported > 0)
                {
                    totalAffected += (int)response.RowsImported;
                }
                else
                {
                    totalAffected += batch.Length;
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

    /// <summary>
    /// 获取QuestDB客户端
    /// </summary>
    private QuestDbClient? GetClient()
    {
        if (string.IsNullOrEmpty(_connectionString))
            return null;

        var builder = new ConnectionStringBuilder(_connectionString);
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
                item.Pattern = "yyyy-MM-dd HH:mm:ss.ffffff";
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
    internal static string FormatCsvValue(object? value, EntityColumnInfo col)
    {
        if (value == null || value == DBNull.Value)
            return string.Empty;

        var type = Nullable.GetUnderlyingType(col.PropertyType) ?? col.PropertyType;

        if (type == typeof(DateTime))
        {
            var dt = (DateTime)value;
            return dt.ToString("yyyy-MM-dd HH:mm:ss.ffffff");
        }

        if (type == typeof(DateTimeOffset))
        {
            var dto = (DateTimeOffset)value;
            return dto.ToString("yyyy-MM-dd HH:mm:ss.ffffff zzz", System.Globalization.CultureInfo.InvariantCulture);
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
    internal static string EscapeCsvField(string field)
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
