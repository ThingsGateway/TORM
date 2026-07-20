//------------------------------------------------------------------------------
//  此代码版权声明为全文件覆盖，如有原作者特别声明，会在下方手动补充
//  此代码版权（除特别声明外的代码）归作者本人Diego所有
//  源代码使用协议遵循本仓库的开源协议及附加协议
//  Gitee源代码仓库：https://gitee.com/diego2098/ThingsGateway
//  Github源代码仓库：https://github.com/kimdiego2098/ThingsGateway
//  使用文档：https://runtime.thingsgateway.cn/
//  QQ群：605534569
//------------------------------------------------------------------------------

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
