namespace TORM.IoTDB;

/// <summary>
/// IoTDB Native API 返回非成功状态时抛出的操作异常。
/// </summary>
public sealed class IoTdbOperationException : Exception
{
    /// <summary>
    /// 初始化 IoTDB 操作异常。
    /// </summary>
    public IoTdbOperationException(string message) : base(message)
    {
    }

    /// <summary>
    /// 初始化带内部异常的 IoTDB 操作异常。
    /// </summary>
    public IoTdbOperationException(string message, Exception innerException) : base(message, innerException)
    {
    }
}
