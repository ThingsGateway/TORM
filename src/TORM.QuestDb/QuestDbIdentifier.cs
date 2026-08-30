using System.Text.RegularExpressions;

namespace TORM.QuestDb;

/// <summary>
/// 校验和引用 QuestDB 动态标识符。
/// </summary>
internal static partial class QuestDbIdentifier
{
    /// <summary>生成 QuestDB 标识符校验表达式。</summary>
    [GeneratedRegex("^[A-Za-z_][A-Za-z0-9_]*$", RegexOptions.CultureInvariant)]
    private static partial Regex Pattern();

    /// <summary>
    /// 校验单段标识符。
    /// </summary>
    public static void Validate(string? value, string parameterName)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > 127 || !Pattern().IsMatch(value))
            throw new ArgumentException($"QuestDB identifier '{value}' is invalid.", parameterName);
    }

    /// <summary>
    /// 使用双引号引用已校验标识符。
    /// </summary>
    public static string Quote(string value)
    {
        Validate(value, nameof(value));
        return $"\"{value.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";
    }
}
