using System.Buffers;
using System.Text.Json;

namespace QuestDbDriver;

/// <summary>逐行解析有界REST查询，元数据可位于数据集前后，不预先缓存整个响应。</summary>
internal sealed class QuestDbBoundedQueryReader(int maxRows)
{
    /// <summary>跨网络分片保留JSON解析状态。</summary>
    private JsonReaderState _state;
    /// <summary>仅在完整值提交后推进的响应结构状态。</summary>
    private Stage _stage;
    /// <summary>当前根对象属性名。</summary>
    private string? _property;
    /// <summary>独立保存非数据集元数据，最后仍交给既有AOT序列化契约解释。</summary>
    private readonly Dictionary<string, JsonElement> _metadata = new(StringComparer.Ordinal);
    /// <summary>最多物化指定数量的数据行，JSON空数据集保持null。</summary>
    private List<List<JsonElement?>>? _rows;

    /// <summary>共享池缓冲仅保留未完成的单个值，所有成功、失败和取消路径均归还。</summary>
    internal static async Task<QueryResponse> ReadAsync(Stream stream, int maxRows, CancellationToken cancellationToken)
    {
        var parser = new QuestDbBoundedQueryReader(maxRows);
        var buffer = ArrayPool<byte>.Shared.Rent(8192);
        var count = 0;
        var final = false;
        try
        {
            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var consumed = parser.Consume(buffer.AsSpan(0, count), final, cancellationToken);
                var remaining = count - consumed;
                if (final)
                    return parser.Complete();
                buffer.AsSpan(consumed, remaining).CopyTo(buffer);
                if (remaining == buffer.Length)
                {
                    var expanded = ArrayPool<byte>.Shared.Rent(checked(buffer.Length * 2));
                    buffer.AsSpan(0, remaining).CopyTo(expanded);
                    ArrayPool<byte>.Shared.Return(buffer, clearArray: true);
                    buffer = expanded;
                }
                var read = await stream.ReadAsync(buffer.AsMemory(remaining), cancellationToken).ConfigureAwait(false);
                count = remaining + read;
                final = read == 0;
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer, clearArray: true);
        }
    }

    /// <summary>仅接受完整的单个值；分片不足时回退到该值之前，不丢失UTF8或嵌套JSON状态。</summary>
    private int Consume(ReadOnlySpan<byte> bytes, bool final, CancellationToken cancellationToken)
    {
        var reader = new Utf8JsonReader(bytes, final, _state);
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var checkpoint = reader;
            if (!reader.Read())
                break;
            switch (_stage)
            {
                case Stage.Root:
                    if (reader.TokenType != JsonTokenType.StartObject)
                        throw new JsonException("QuestDB query response must be an object.");
                    _stage = Stage.Property;
                    break;
                case Stage.Property:
                    if (reader.TokenType == JsonTokenType.EndObject)
                    {
                        _stage = Stage.End;
                        break;
                    }
                    if (reader.TokenType != JsonTokenType.PropertyName)
                        throw new JsonException("Expected a QuestDB response property.");
                    _property = reader.GetString();
                    _stage = Stage.Value;
                    break;
                case Stage.Value when _property == "dataset":
                    if (reader.TokenType == JsonTokenType.Null)
                    {
                        _rows = null;
                        _stage = Stage.Property;
                        break;
                    }
                    if (reader.TokenType != JsonTokenType.StartArray)
                        throw new JsonException("QuestDB dataset must be an array or null.");
                    _rows = [];
                    _stage = Stage.Rows;
                    break;
                case Stage.Rows when reader.TokenType == JsonTokenType.EndArray:
                    _stage = Stage.Property;
                    break;
                case Stage.Rows:
                    if (reader.TokenType != JsonTokenType.StartArray)
                        throw new JsonException("QuestDB dataset rows must be arrays.");
                    if (_rows!.Count == maxRows)
                        throw new InvalidOperationException($"QuestDB query result exceeds materialization limit {maxRows} rows.");
                    if (!JsonDocument.TryParseValue(ref reader, out var rowDocument))
                    {
                        reader = checkpoint;
                        goto NeedMore;
                    }
                    using (rowDocument)
                    {
                        _rows.Add(rowDocument.RootElement.EnumerateArray()
                            .Select(value => value.ValueKind == JsonValueKind.Null ? (JsonElement?)null : value.Clone()).ToList());
                    }
                    break;
                case Stage.Value:
                    if (!JsonDocument.TryParseValue(ref reader, out var metadataDocument))
                    {
                        reader = checkpoint;
                        goto NeedMore;
                    }
                    using (metadataDocument)
                        _metadata[_property!] = metadataDocument.RootElement.Clone();
                    _stage = Stage.Property;
                    break;
                default:
                    throw new JsonException("Unexpected data after QuestDB response.");
            }
        }
    NeedMore:
        _state = reader.CurrentState;
        return checked((int)reader.BytesConsumed);
    }

    /// <summary>完整关闭根对象后再恢复既有响应契约，避免截断JSON被误报为查询成功。</summary>
    private QueryResponse Complete()
    {
        if (_stage != Stage.End)
            throw new JsonException("Incomplete QuestDB query response.");
        var buffer = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(buffer))
        {
            writer.WriteStartObject();
            foreach (var item in _metadata)
            {
                writer.WritePropertyName(item.Key);
                item.Value.WriteTo(writer);
            }
            writer.WriteEndObject();
        }
        var response = JsonSerializer.Deserialize(buffer.WrittenSpan, QuestDbJsonSerializerContext.Default.QueryResponse)
            ?? throw new QuestDbException("Unable to parse response content");
        response.Dataset = _rows;
        return response;
    }

    /// <summary>将根对象、属性值和数据行边界分离，防止跨分片提前提交。</summary>
    private enum Stage
    {
        /// <summary>等待根对象。</summary>
        Root,
        /// <summary>等待属性名或根对象结尾。</summary>
        Property,
        /// <summary>等待当前属性的完整值。</summary>
        Value,
        /// <summary>等待数据集中的下一行或数组结尾。</summary>
        Rows,
        /// <summary>只允许尾随空白与EOF。</summary>
        End
    }
}
