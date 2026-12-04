namespace TORM;

/// <summary>保存有界查询的列顺序及独占行值，不包含业务分页和字段角色。</summary>
public sealed record DbQueryResult(IReadOnlyList<string> Columns, IReadOnlyList<IReadOnlyList<object?>> Rows);
