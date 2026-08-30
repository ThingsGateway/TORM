namespace TORM;

/// <summary>
/// 统一解析插入和批量导入使用的列集合，确保仅忽略插入列在所有入口保持一致。
/// </summary>
internal static class InsertColumnResolver
{
    /// <summary>
    /// 根据实体元数据和可选的显式忽略列生成插入列列表。
    /// </summary>
    /// <param name="entityInfo">实体元数据。</param>
    /// <param name="ignoreColumns">调用方额外忽略的属性名集合。</param>
    /// <returns>可写入数据库的列列表。</returns>
    public static EntityColumnInfo[] Resolve(EntityInfo entityInfo, IReadOnlySet<string>? ignoreColumns = null)
    {
        return entityInfo.Columns
            .Where(column => !column.IsIdentity && !column.IsOnlyIgnoreInsert)
            .Where(column => ignoreColumns == null || !ignoreColumns.Contains(column.PropertyName))
            .ToArray();
    }
}
