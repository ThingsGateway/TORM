namespace TORM.IoTDB;

/// <summary>
/// 将强类型实体按批次写入固定设备路径的树模型 Tablet writer。
/// </summary>
public sealed class IoTdbTreeTabletWriter<[System.Diagnostics.CodeAnalysis.DynamicallyAccessedMembers(System.Diagnostics.CodeAnalysis.DynamicallyAccessedMemberTypes.All)] T> where T : class
{
    /// <summary>
    /// 执行树模型 Tablet 写入的客户端。
    /// </summary>
    private readonly IoTdbTreeClient _client;
    /// <summary>
    /// 当前 writer 固定绑定的设备路径。
    /// </summary>
    private readonly string _devicePath;

    /// <summary>
    /// 创建树模型批量 writer。
    /// </summary>
    public IoTdbTreeTabletWriter(IoTdbTreeClient client, string devicePath)
    {
        _client = client ?? throw new ArgumentNullException(nameof(client));
        ArgumentException.ThrowIfNullOrWhiteSpace(devicePath);
        _devicePath = devicePath;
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
            total = checked(total + await _client.InsertTabletAsync(_devicePath, batch, cancellationToken).ConfigureAwait(false));
        return total;
    }
}
