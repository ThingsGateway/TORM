

namespace TORM;

/// <summary>
/// 分表服务接口，支持自定义分表逻辑
/// </summary>
public interface ISplitTableService
{
    /// <summary>
    /// 是否启用
    /// </summary>
    public bool Enable { get; }
    /// <summary>
    /// 根据时间获取分表后缀
    /// </summary>
    /// <param name="baseTableName">基础表名</param>
    /// <param name="dateTime">分表依据时间</param>
    /// <returns>完整的分表名</returns>
    string GetTableName(string baseTableName, DateTime dateTime);

    /// <summary>
    /// 获取指定时间范围内的所有分表名
    /// </summary>
    /// <param name="baseTableName">基础表名</param>
    /// <param name="startTime">开始时间</param>
    /// <param name="endTime">结束时间</param>
    /// <returns>所有分表名</returns>
    IReadOnlyList<string> GetTableNames(string baseTableName, DateTime startTime, DateTime endTime);

    /// <summary>
    /// 从分表名解析时间
    /// </summary>
    /// <param name="tableName">分表名</param>
    /// <param name="baseTableName">基础表名</param>
    /// <param name="time">解析出的时间，如果解析失败则为 null</param>
    /// <returns>是否成功解析</returns>
    bool TryParseTableTime(string tableName, string baseTableName, out DateTime? time);
}
