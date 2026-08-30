using System.Text;
using QuestDbDriver;

namespace TORM.QuestDb;

/// <summary>
/// 使用受限行数临时文件和 QuestDB `/imp` 的独立 CSV 批量 writer。
/// </summary>
public sealed class QuestDbCsvBulkWriter<[System.Diagnostics.CodeAnalysis.DynamicallyAccessedMembers(System.Diagnostics.CodeAnalysis.DynamicallyAccessedMemberTypes.All)] T> where T : class
{
    private readonly QuestDbClient _client;
    private readonly QuestDbSchema _schema;
    /// <summary>缓存实体属性 getter。</summary>
    private readonly Func<T, object?>[] _getters;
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
        _schema = QuestDbSchema.FromType<T>();
        _getters = _schema.Columns.Select(column => CreateGetter(column.Property)).ToArray();
        _header = string.Join(',', _schema.Columns.Select(column => QuestDbValueConverter.EscapeCsvField(column.Name)));
        _importSchema = _schema.BuildImportSchema();
    }

    /// <summary>每个临时 CSV 文件的最大行数。</summary>
    public int BatchSize { get; set; } = 100000;

    /// <summary>临时 CSV 文件目录；成功、拒绝、取消和异常后均不会保留批次文件。</summary>
    public string TemporaryDirectory { get; set; } = Path.GetTempPath();

    /// <summary>
    /// 分批生成临时 CSV 文件、顺序上传并在所有路径删除文件。
    /// </summary>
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
                var column = _schema.Columns[columnIndex];
                var value = QuestDbValueConverter.FormatCsvValue(_getters[columnIndex](entity), column);
                await writer.WriteAsync(value.AsMemory(), cancellationToken).ConfigureAwait(false);
            }
            await writer.WriteAsync(Environment.NewLine.AsMemory(), cancellationToken).ConfigureAwait(false);
            count++;
        }
        await writer.FlushAsync(cancellationToken).ConfigureAwait(false);
        return count;
    }

    /// <summary>
    /// 为 QuestDB 列创建强类型 getter，避免导入循环重复反射。
    /// </summary>
    private static Func<T, object?> CreateGetter(System.Reflection.PropertyInfo property)
    {
        var parameter = System.Linq.Expressions.Expression.Parameter(typeof(T), "entity");
        var body = System.Linq.Expressions.Expression.Convert(System.Linq.Expressions.Expression.Property(parameter, property), typeof(object));
        return System.Linq.Expressions.Expression.Lambda<Func<T, object?>>(body, parameter).Compile();
    }
}
