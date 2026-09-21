//------------------------------------------------------------------------------
//  此代码版权声明为全文件覆盖，如有原作者特别声明，会在下方手动补充
//  此代码版权（除特别声明外的代码）归作者本人Diego所有
//  源代码使用协议遵循本仓库的开源协议及附加协议
//  Gitee源代码仓库：https://gitee.com/diego2098/ThingsGateway
//  Github源代码仓库：https://github.com/kimdiego2098/ThingsGateway
//  使用文档：https://runtime.thingsgateway.cn/
//  QQ群：605534569
//------------------------------------------------------------------------------

using System.Text;

namespace TORM;

/// <summary>
/// SQL构建器接口，每个数据库提供自己的实现
/// </summary>
public interface ISqlBuilder
{
    /// <summary>
    /// LIKE模式使用的转义子句，由数据库方言提供。
    /// </summary>
    string LikeEscapeClause => " ESCAPE '\\'";

    /// <summary>
    /// 构建INSERT语句
    /// </summary>
    string BuildInsert(EntityInfo entityInfo, IReadOnlyList<EntityColumnInfo> insertColumns, bool? isInline = null);

    /// <summary>
    /// 构建DELETE语句
    /// </summary>
    string BuildDelete(EntityInfo entityInfo, IReadOnlyList<EntityColumnInfo> whereColumns, string? paramPrefix);

    /// <summary>
    /// 构建UPDATE语句
    /// </summary>
    string BuildUpdate(EntityInfo entityInfo, IReadOnlyList<EntityColumnInfo> updateColumns, IReadOnlyList<EntityColumnInfo> whereColumns, string? paramPrefix);

    /// <summary>
    /// 构建UPDATE SET子句（不含WHERE），用于自定义WHERE条件的场景
    /// </summary>
    string BuildUpdateSet(EntityInfo entityInfo, IReadOnlyList<EntityColumnInfo> updateColumns, string? paramPrefix);

    /// <summary>
    /// 向调用者的 SQL 缓冲追加 SELECT 主体，后续条件与分页继续使用同一缓冲。
    /// </summary>
    void AppendSelectSql(StringBuilder builder, EntityInfo entityInfo, IReadOnlyList<EntityColumnInfo>? selectColumns = null);

    /// <summary>
    /// 追加分页SQL
    /// </summary>
    void AppendPageSql(StringBuilder builder, int? take, int? skip, string? orderByClause);

    /// <summary>
    /// 获取插入后返回自增Id的SQL片段，null表示不支持
    /// </summary>
    string? GetInsertReturnIdSql(string tableName, string idColumnName);

    /// <summary>
    /// 返回自增Id的SQL是否内联到INSERT语句中（如PostgreSql的RETURNING）
    /// </summary>
    bool IsInsertReturnIdInline { get; set; }

    /// <summary>
    /// 构建批量INSERT语句（多行VALUES），返回SQL模板和每行的参数前缀
    /// </summary>
    string BuildBulkInsert(EntityInfo entityInfo, IReadOnlyList<EntityColumnInfo> insertColumns, int batchCount, bool? isInline = null);

    /// <summary>
    /// 构建批量删除 SQL(AND)
    /// </summary>
    string BuildbBulkDelete(EntityInfo entityInfo, IReadOnlyList<EntityColumnInfo> primaryKeys, int entityCount);

    /// <summary>
    /// 构建UPSERT语句（插入或更新），返回SQL模板
    /// </summary>
    /// <param name="entityInfo">实体信息</param>
    /// <param name="insertColumns">插入列</param>
    /// <param name="updateColumns">更新列（冲突时更新这些列，null表示更新所有非主键列）</param>
    /// <param name="conflictColumns">冲突检测列（null表示使用主键）</param>
    /// <param name="batchCount">批量数量</param>
    /// <returns>UPSERT SQL语句</returns>
    string BuildUpsert(EntityInfo entityInfo, IReadOnlyList<EntityColumnInfo> insertColumns, IReadOnlyList<EntityColumnInfo>? updateColumns, IReadOnlyList<EntityColumnInfo>? conflictColumns, int batchCount);

    /// <summary>
    /// 是否支持原生UPSERT语法
    /// </summary>
    bool SupportsUpsert { get; }

    /// <summary>
    /// 获取日期部分提取的SQL表达式
    /// </summary>
    /// <param name="quotedColumnSql">已引用的列名SQL</param>
    /// <param name="datePart">日期部分：Date, Year, Month, Day, Hour, Minute, Second</param>
    /// <returns>数据库方言对应的日期提取SQL表达式</returns>
    string GetDateExtractExpression(string quotedColumnSql, string datePart);

    /// <summary>
    /// 获取字符串长度计算的SQL表达式
    /// </summary>
    /// <param name="quotedColumnSql">已引用的列名SQL</param>
    /// <returns>数据库方言对应的字符串长度SQL表达式</returns>
    string GetStringLengthExpression(string quotedColumnSql);

    /// <summary>
    /// 获取子字符串截取的SQL表达式
    /// </summary>
    /// <param name="quotedColumnSql">已引用的列名SQL</param>
    /// <param name="startIndex">SQL起始位置（已从C#的0基转换为1基）</param>
    /// <param name="length">截取长度，-1表示不指定长度</param>
    /// <returns>数据库方言对应的子字符串截取SQL表达式</returns>
    string GetSubstringExpression(string quotedColumnSql, int startIndex, int length);

    /// <summary>
    /// 获取整数除法的SQL表达式
    /// </summary>
    /// <param name="leftSql">左侧表达式SQL</param>
    /// <param name="rightSql">右侧表达式SQL</param>
    /// <returns>数据库方言对应的整数除法SQL表达式</returns>
    string GetIntegerDivideExpression(string leftSql, string rightSql);

    /// <summary>
    /// 获取以指定起点和毫秒宽度计算零基时间桶编号的 SQL 表达式。
    /// </summary>
    /// <param name="quotedColumnSql">已经引用的时间列。</param>
    /// <param name="originParameterSql">查询起点参数。</param>
    /// <param name="bucketMillisecondsParameterSql">桶宽毫秒参数。</param>
    /// <returns>数据库方言对应的整数桶编号表达式。</returns>
    string GetTimeBucketIndexExpression(string quotedColumnSql, string originParameterSql, string bucketMillisecondsParameterSql);

    /// <summary>
    /// 获取把布尔列转换为零或一的 SQL 表达式。
    /// </summary>
    /// <param name="quotedColumnSql">已经引用的布尔列。</param>
    /// <returns>数据库方言对应的整数状态表达式。</returns>
    string GetBooleanToIntegerExpression(string quotedColumnSql);
}
