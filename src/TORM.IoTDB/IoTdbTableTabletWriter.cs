namespace TORM.IoTDB;

/// <summary>
/// 将强类型行实体按批次写入表模型 Tablet writer。
/// </summary>
public sealed class IoTdbTableTabletWriter<[System.Diagnostics.CodeAnalysis.DynamicallyAccessedMembers(System.Diagnostics.CodeAnalysis.DynamicallyAccessedMemberTypes.All)] T> where T : class
{
    /// <summary>
    /// 执行表模型 Tablet 写入的客户端。
    /// </summary>
    private readonly IoTdbTableClient _client;

    /// <summary>
    /// 创建表模型批量 writer。
    /// </summary>
    public IoTdbTableTabletWriter(IoTdbTableClient client)
    {
        _client = client ?? throw new ArgumentNullException(nameof(client));
    }

    /// <summary>
    /// 单次 Native Tablet 最大行数。
    /// </summary>
    public int BatchSize { get; set; } = 2000;

    /// <summary>
    /// 按 BatchSize 分片写入实体序列。
    /// </summary>
    public async Task<int> InsertAsync(IEnumerable<T> entities, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(entities);
        if (BatchSize < 1)
            throw new ArgumentOutOfRangeException(nameof(BatchSize), BatchSize, "IoTDB BatchSize must be positive.");
        var total = 0;
        foreach (var batch in entities.Chunk(BatchSize))
            total = checked(total + await _client.InsertAsync(batch, cancellationToken).ConfigureAwait(false));
        return total;
    }
}
