using System.Text.Json.Serialization;

namespace TORM.TaosData;

/// <summary>
/// TDengine 客户端固定使用的传输协议。
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<TdengineProtocol>))]
public enum TdengineProtocol
{
    /// <summary>TDengine C Native 协议。</summary>
    Native,
    /// <summary>taosAdapter WebSocket 协议。</summary>
    WebSocket
}

/// <summary>
/// TDengine 当前 transport 的真实能力。
/// </summary>
public sealed record TdengineCapabilities(bool SupportsTrueAsync, bool SupportsRequestCancellation, bool SupportsStmt, bool SupportsSchemaless, bool SupportsTmq);
