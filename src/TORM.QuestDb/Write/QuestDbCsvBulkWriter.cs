using QuestDbDriver;

using System.Text;

namespace TORM.QuestDb;

/// <summary>
/// 使用受限行数临时文件和 QuestDB `/imp` 的独立 CSV 批量 writer。
/// </summary>
public sealed class QuestDbCsvBulkWriter<[System.Diagnostics.CodeAnalysis.DynamicallyAccessedMembers(System.Diagnostics.CodeAnalysis.DynamicallyAccessedMemberTypes.All)] T> where T : class
{
    private readonly QuestDbClient _client;
    private readonly QuestDbSchema _schema;
    /// <summary>缓存按属性真实类型编译的 CSV formatter，常用值类型不经过 object 装箱。</summary>
    private readonly Func<T, string>[] _formatters;
    /// <summary>缓存 CSV 表头。</summary>
    private readonly string _header;
    /// <summary>缓存 QuestDB 导入 schema。</summary>
    private readonly string _importSchema;

    /// <summary>
    /// 创建绑定 QuestDB 客户端和强类型 schema 的 CSV writer。
    /// </summary>
    public QuestDbCsvBulkWriter(QuestDbClient client)
    {
        _client = client ?? throw new ArgumentNullException(nameof(client));
        var plan = CachedWritePlan.Value;
        _schema = plan.Schema;
        _formatters = plan.Formatters;
        _header = plan.Header;
        _importSchema = plan.ImportSchema;
    }

    /// <summary>每个临时 CSV 文件的最大行数。</summary>
    public int BatchSize { get; set; } = 100000;

    /// <summary>临时 CSV 文件目录；成功、拒绝、取消和异常后均不会保留批次文件。</summary>
    public string TemporaryDirectory { get; set; } = Path.GetTempPath();

    /// <summary>
    /// 分批生成临时 CSV 文件、顺序上传并在所有路径删除文件。
    /// </summary>
    /// <remarks>INT/LONG最小值是NULL哨兵，UInt64不能超过Int64最大值；不可表示的值在当前批次发送前拒绝，已提交的前序批次不会回滚。服务端回执行数不能完整覆盖当前批次时报告未知提交，不自动重试。</remarks>
    /// <exception cref="OverflowException">整数值无法由声明的QuestDB列无损表示。</exception>
    /// <exception cref="QuestDbWriteException">服务端拒绝行，或无法确认当前批次的完整提交状态。</exception>
    public async Task<QuestDbWriteResult> WriteAsync(IEnumerable<T> entities, string? tableName = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(entities);
        if (BatchSize < 1)
            throw new ArgumentOutOfRangeException(nameof(BatchSize), BatchSize, "QuestDB BatchSize must be positive.");
        if (string.IsNullOrWhiteSpace(TemporaryDirectory) || !Directory.Exists(TemporaryDirectory))
            throw new DirectoryNotFoundException($"QuestDB temporary CSV directory does not exist: {TemporaryDirectory}");
        var target = tableName ?? _schema.Table.TableName;
        QuestDbIdentifier.Validate(target, nameof(tableName));
        var submitted = 0;
        long accepted = 0;
        using var enumerator = entities.GetEnumerator();
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var batchCount = 0;
            string? temporaryFile = null;
            try
            {
                temporaryFile = Path.Combine(TemporaryDirectory, Path.GetRandomFileName());
                batchCount = await WriteCsvAsync(temporaryFile, enumerator, cancellationToken).ConfigureAwait(false);
                if (batchCount == 0)
                    break;
                submitted = checked(submitted + batchCount);
#pragma warning disable CA2000
                using var stream = new FileStream(temporaryFile, FileMode.Open, FileAccess.Read, FileShare.Read, 8192, FileOptions.SequentialScan);
#pragma warning restore CA2000
                var response = await _client.ImportCsvStreamAsync(stream, target, _importSchema, _schema.Timestamp.Name, cancellationToken).ConfigureAwait(false);
                // 回执必须覆盖本批；先限定导入数再作差，避免极值计数相加溢出或被误报为已提交。
                if (response.rowsImported < 0 || response.rowsImported > batchCount || response.rowsRejected != batchCount - response.rowsImported)
                    throw new QuestDbWriteException($"QuestDB import acknowledgement does not account for submitted batch: submitted {batchCount}, imported {response.rowsImported}, rejected {response.rowsRejected}. Commit state is unknown.", QuestDbCommitState.Unknown);
                if (response.rowsRejected > 0)
                    throw new QuestDbWriteException($"QuestDB rejected {response.rowsRejected} of {response.rowsImported + response.rowsRejected} rows. Response: {response.ResponseContent}", QuestDbCommitState.Rejected);
                accepted = checked(accepted + response.rowsImported);
                if (accepted > int.MaxValue)
                    throw new OverflowException($"QuestDB accepted row count exceeds Int32.MaxValue: {accepted}.");
            }
            catch (QuestDbWriteException)
            {
                throw;
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (OverflowException)
            {
                throw;
            }
            catch (Exception ex)
            {
                throw new QuestDbWriteException("QuestDB CSV upload failed and commit state is unknown.", QuestDbCommitState.Unknown, ex);
            }
            finally
            {
                if (temporaryFile != null && File.Exists(temporaryFile))
                {
                    try { File.Delete(temporaryFile); } catch { }
                }
            }
            if (batchCount < BatchSize)
                break;
        }
        return new QuestDbWriteResult(submitted, checked((int)accepted), 0, null, QuestDbCommitState.Committed);
    }

    /// <summary>
    /// 将单个批次逐行写入临时 CSV 文件。
    /// </summary>
    private async Task<int> WriteCsvAsync(string filePath, IEnumerator<T> enumerator, CancellationToken cancellationToken)
    {
        using var file = new FileStream(filePath, FileMode.Create, FileAccess.Write, FileShare.None, 8192);
        using var writer = new StreamWriter(file, new UTF8Encoding(false), 8192);
        await writer.WriteLineAsync(_header.AsMemory(), cancellationToken).ConfigureAwait(false);
        var count = 0;
        while (count < BatchSize && enumerator.MoveNext())
        {
            cancellationToken.ThrowIfCancellationRequested();
            var entity = enumerator.Current;
            for (var columnIndex = 0; columnIndex < _schema.Columns.Count; columnIndex++)
            {
                if (columnIndex > 0)
                    await writer.WriteAsync(',').ConfigureAwait(false);
                var value = _formatters[columnIndex](entity);
                await writer.WriteAsync(value.AsMemory(), cancellationToken).ConfigureAwait(false);
            }
            await writer.WriteAsync(Environment.NewLine.AsMemory(), cancellationToken).ConfigureAwait(false);
            count++;
        }
        await writer.FlushAsync(cancellationToken).ConfigureAwait(false);
        return count;
    }

    /// <summary>
    /// 为 QuestDB 列创建强类型 formatter，固定数值、布尔和时间属性不会在逐列循环装箱。
    /// </summary>
    private static Func<T, string> CreateFormatter(QuestDbColumnDefinition column)
    {
        var property = column.Property;
        var parameter = System.Linq.Expressions.Expression.Parameter(typeof(T), "entity");
        var propertyValue = System.Linq.Expressions.Expression.Property(parameter, property);
        var columnValue = System.Linq.Expressions.Expression.Constant(column);
        System.Reflection.MethodInfo method;
        System.Linq.Expressions.Expression value;
        if (property.PropertyType == typeof(string))
        {
            method = typeof(QuestDbCsvBulkWriter<T>).GetMethod(nameof(FormatString), System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)!;
            value = propertyValue;
        }
        else if (property.PropertyType == typeof(DateTime))
        {
            method = typeof(QuestDbCsvBulkWriter<T>).GetMethod(nameof(FormatDateTime), System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)!;
            value = propertyValue;
        }
        else if (property.PropertyType == typeof(DateTimeOffset))
        {
            method = typeof(QuestDbCsvBulkWriter<T>).GetMethod(nameof(FormatDateTimeOffset), System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)!;
            value = propertyValue;
        }
        else if (property.PropertyType == typeof(bool))
        {
            method = typeof(QuestDbCsvBulkWriter<T>).GetMethod(nameof(FormatBoolean), System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)!;
            value = propertyValue;
        }
        else if (TryGetNumberFormatter(property.PropertyType, out method))
        {
            value = propertyValue;
        }
        else
        {
            method = typeof(QuestDbCsvBulkWriter<T>).GetMethod(nameof(FormatFallback), System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)!;
            value = System.Linq.Expressions.Expression.Convert(propertyValue, typeof(object));
        }
        var body = System.Linq.Expressions.Expression.Call(method, value, columnValue);
        return System.Linq.Expressions.Expression.Lambda<Func<T, string>>(body, parameter).Compile();
    }

    /// <summary>格式化字符串并执行 RFC 4180 转义。</summary>
    private static string FormatString(string? value, QuestDbColumnDefinition column) => value == null ? string.Empty : QuestDbValueConverter.EscapeCsvField(value);

    /// <summary>将 DateTime 规范化为 QuestDB UTC 微秒文本。</summary>
    private static string FormatDateTime(DateTime value, QuestDbColumnDefinition column)
    {
        var utc = value.Kind == DateTimeKind.Unspecified ? DateTime.SpecifyKind(value, DateTimeKind.Utc) : value.ToUniversalTime();
        return utc.ToString(QuestDbValueConverter.TimestampTextFormat, System.Globalization.CultureInfo.InvariantCulture);
    }

    /// <summary>将 DateTimeOffset 规范化为 QuestDB UTC 微秒文本。</summary>
    private static string FormatDateTimeOffset(DateTimeOffset value, QuestDbColumnDefinition column) => value.UtcDateTime.ToString(QuestDbValueConverter.TimestampTextFormat, System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>使用 QuestDB 布尔字面量格式化布尔属性。</summary>
    private static string FormatBoolean(bool value, QuestDbColumnDefinition column) => value ? "true" : "false";

    /// <summary>为常用数值类型选择无装箱 formatter。</summary>
    private static bool TryGetNumberFormatter(Type type, out System.Reflection.MethodInfo method)
    {
        var name = type == typeof(byte) ? nameof(FormatByte)
            : type == typeof(sbyte) ? nameof(FormatSByte)
            : type == typeof(short) ? nameof(FormatInt16)
            : type == typeof(ushort) ? nameof(FormatUInt16)
            : type == typeof(int) ? nameof(FormatInt32)
            : type == typeof(uint) ? nameof(FormatUInt32)
            : type == typeof(long) ? nameof(FormatInt64)
            : type == typeof(ulong) ? nameof(FormatUInt64)
            : type == typeof(float) ? nameof(FormatSingle)
            : type == typeof(double) ? nameof(FormatDouble)
            : type == typeof(decimal) ? nameof(FormatDecimal)
            : null;
        method = name == null ? null! : typeof(QuestDbCsvBulkWriter<T>).GetMethod(name, System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)!;
        return name != null;
    }

    /// <summary>格式化 Byte 数值。</summary>
    private static string FormatByte(byte value, QuestDbColumnDefinition column) => value.ToString(System.Globalization.CultureInfo.InvariantCulture);
    /// <summary>格式化 SByte 数值。</summary>
    private static string FormatSByte(sbyte value, QuestDbColumnDefinition column) => value.ToString(System.Globalization.CultureInfo.InvariantCulture);
    /// <summary>格式化 Int16 数值。</summary>
    private static string FormatInt16(short value, QuestDbColumnDefinition column) => value.ToString(System.Globalization.CultureInfo.InvariantCulture);
    /// <summary>格式化 UInt16 数值。</summary>
    private static string FormatUInt16(ushort value, QuestDbColumnDefinition column) => value.ToString(System.Globalization.CultureInfo.InvariantCulture);
    /// <summary>格式化 Int32 数值。</summary>
    private static string FormatInt32(int value, QuestDbColumnDefinition column) => QuestDbValueConverter.FormatInt32(value);
    /// <summary>格式化 UInt32 数值。</summary>
    private static string FormatUInt32(uint value, QuestDbColumnDefinition column) => value.ToString(System.Globalization.CultureInfo.InvariantCulture);
    /// <summary>格式化 Int64 数值。</summary>
    private static string FormatInt64(long value, QuestDbColumnDefinition column) => QuestDbValueConverter.FormatInt64(value);
    /// <summary>格式化 UInt64 数值。</summary>
    private static string FormatUInt64(ulong value, QuestDbColumnDefinition column) => QuestDbValueConverter.FormatUInt64(value);
    /// <summary>格式化 Single 数值。</summary>
    private static string FormatSingle(float value, QuestDbColumnDefinition column) => value.ToString("G17", System.Globalization.CultureInfo.InvariantCulture);
    /// <summary>格式化 Double 数值。</summary>
    private static string FormatDouble(double value, QuestDbColumnDefinition column) => value.ToString("G17", System.Globalization.CultureInfo.InvariantCulture);
    /// <summary>格式化 Decimal 数值。</summary>
    private static string FormatDecimal(decimal value, QuestDbColumnDefinition column) => value.ToString("G29", System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>复杂、可空和二进制属性保留通用 JSON/CSV 转换路径。</summary>
    private static string FormatFallback(object? value, QuestDbColumnDefinition column) => QuestDbValueConverter.FormatCsvValue(value, column);

    /// <summary>
    /// 为每个实体类型只创建一次 schema 与强类型 CSV formatter 计划。
    /// </summary>
    private static class CachedWritePlan
    {
        /// <summary>当前泛型实体共享的不可变写入计划。</summary>
        public static readonly CsvWritePlan Value = Create();

        /// <summary>解析 attribute schema 并编译固定列 formatter。</summary>
        private static CsvWritePlan Create()
        {
            var schema = QuestDbSchema.FromType<T>();
            return new CsvWritePlan(
                schema,
                schema.Columns.Select(CreateFormatter).ToArray(),
                string.Join(',', schema.Columns.Select(column => QuestDbValueConverter.EscapeCsvField(column.Name))),
                schema.BuildImportSchema());
        }
    }

    /// <summary>
    /// 保存泛型实体共享的 QuestDB CSV schema、formatter、表头和导入定义。
    /// </summary>
    private sealed record CsvWritePlan(QuestDbSchema Schema, Func<T, string>[] Formatters, string Header, string ImportSchema);
}
