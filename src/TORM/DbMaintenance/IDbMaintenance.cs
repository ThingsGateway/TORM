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
/// 数据库维护接口
/// </summary>
public interface IDbMaintenance
{
    /// <summary>
    /// 创建数据库（不存在则创建）
    /// </summary>
    Task CreateDatabaseAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// 判断表是否存在
    /// </summary>
    Task<bool> TableExistsAsync(string tableName, CancellationToken cancellationToken = default);

    /// <summary>
    /// 获取所有表名
    /// </summary>
    Task<List<string>> GetTableNamesAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// 获取匹配指定模式的表名
    /// </summary>
    /// <param name="pattern">表名匹配模式（支持SQL LIKE语法）</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns>匹配的表名列表</returns>
    Task<List<string>> GetTableNamesByPatternAsync(string pattern, CancellationToken cancellationToken = default);

    /// <summary>
    /// 获取表的列信息
    /// </summary>
    Task<List<DbColumnInfo>> GetColumnInfosAsync(string tableName, CancellationToken cancellationToken = default);

    /// <summary>
    /// 创建表
    /// </summary>
    Task CreateTableAsync(string tableName, List<DbColumnInfo> columns, CancellationToken cancellationToken = default);

    /// <summary>
    /// 添加列
    /// </summary>
    Task AddColumnAsync(string tableName, DbColumnInfo column, CancellationToken cancellationToken = default);

    /// <summary>
    /// 删除表
    /// </summary>
    Task<bool> DropTableAsync(string tableName, CancellationToken cancellationToken = default);

    /// <summary>
    /// 删除表（泛型版本）
    /// </summary>
    Task<bool> DropTableAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(CancellationToken cancellationToken = default) where T : class;

    /// <summary>
    /// 清空表数据（TRUNCATE TABLE）
    /// <para>注意：SQLite不支持TRUNCATE，将使用删表重建的方法替代</para>
    /// </summary>
    /// <param name="tableName">表名</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns>是否成功</returns>
    Task<bool> TruncateTableAsync(string tableName, CancellationToken cancellationToken = default);

    /// <summary>
    /// 清空表数据（泛型版本，支持自定义表名）
    /// </summary>
    /// <param name="asName">自定义表名</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns>是否成功</returns>
    Task<bool> TruncateTableAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(string asName = default, CancellationToken cancellationToken = default) where T : class;

    /// <summary>
    /// 清空表数据（Type版本，支持自定义表名）
    /// </summary>
    /// <param name="tableName">表名</param>
    /// <param name="entityType">实体类型</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns>是否成功</returns>
    Task<bool> TruncateTableAsync(string tableName, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] Type entityType, CancellationToken cancellationToken = default);

    /// <summary>
    /// 清空分表实体在指定时间范围内的所有分表数据
    /// </summary>
    /// <typeparam name="T">实体类型</typeparam>
    /// <param name="startTime">开始时间（DateTime.MinValue表示查询所有历史表直到endTime）</param>
    /// <param name="endTime">结束时间</param>
    /// <param name="asName">自定义表名前缀</param>
    /// <param name="splitTableType">分表类型，null时使用实体配置的类型</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns>清空的分表数量</returns>
    Task<int> TruncateSplitTablesAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(DateTime startTime, DateTime endTime, string asName, SplitTableType? splitTableType = null, CancellationToken cancellationToken = default) where T : class;

    /// <summary>
    /// 删除表（Type版本）
    /// </summary>
    Task<bool> DropTableAsync([DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] Type entityType, CancellationToken cancellationToken = default);

    /// <summary>
    /// 删除分表实体在指定时间范围内的所有分表
    /// </summary>
    Task<int> DropSplitTablesAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(DateTime startTime, DateTime endTime, string asName, SplitTableType? splitTableType = null, CancellationToken cancellationToken = default) where T : class;

    /// <summary>
    /// 创建索引
    /// </summary>
    /// <param name="tableName">表名</param>
    /// <param name="indexName">索引名</param>
    /// <param name="columns">索引列</param>
    /// <param name="isUnique">是否唯一索引</param>
    /// <param name="orderByTypes">索引排序方式列表，与columns一一对应</param>
    /// <param name="cancellationToken">取消令牌</param>
    Task CreateIndexAsync(string tableName, string indexName, IReadOnlyList<string> columns, bool isUnique = false, IReadOnlyList<OrderByType>? orderByTypes = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// 判断指定表上的索引是否存在。
    /// </summary>
    /// <param name="tableName">目标表名。</param>
    /// <param name="indexName">索引名。</param>
    /// <param name="schema">可选的数据库模式名。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    Task<bool> IndexExistsAsync(string tableName, string indexName, string? schema = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// 删除指定表上的索引，供CodeFirst重建定义不一致的索引。
    /// </summary>
    /// <param name="tableName">目标表名。</param>
    /// <param name="indexName">索引名。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    Task<bool> DropIndexAsync(string tableName, string indexName, CancellationToken cancellationToken = default)
        => throw new NotSupportedException($"Database maintenance does not support dropping index {indexName}.");

    /// <summary>
    /// 获取表的所有索引信息
    /// </summary>
    /// <param name="tableName">表名</param>
    /// <param name="cancellationToken">取消令牌</param>
    Task<List<DbIndexInfo>> GetIndexInfosAsync(string tableName, CancellationToken cancellationToken = default);
}
