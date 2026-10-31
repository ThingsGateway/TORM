namespace TORM;

/// <summary>不查询总数的游标页；下一页令牌只用于同一筛选和物理逻辑表。</summary>
public sealed record CursorPage<T>(IReadOnlyList<T> Records, string? NextCursor, bool HasMore);

/// <summary>保存最后一行的物理表和完整主键，避免不同分表相同主键造成重复或漏读。</summary>
internal sealed record OrmCursorPosition(string Table, string Signature, string[] Keys);
