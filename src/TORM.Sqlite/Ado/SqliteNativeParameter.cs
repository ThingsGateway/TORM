using Microsoft.Data.Sqlite;

namespace TORM;

/// <summary>保留驱动参数的公开行为，同时向原生绑定器提供是否显式设置截断长度的信息。</summary>
internal sealed class SqliteNativeParameter(string name, object value) : SqliteParameter(name, value)
{
    /// <summary>空值表示使用驱动默认长度，零表示明确要求将文本或二进制截断为空。</summary>
    internal int? ExplicitSize { get; private set; }

    /// <summary>先执行驱动校验，只有合法的长度设置才进入原生绑定元数据。</summary>
    public override int Size
    {
        get => base.Size;
        set
        {
            base.Size = value;
            ExplicitSize = value;
        }
    }
}
