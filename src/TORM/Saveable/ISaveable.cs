//------------------------------------------------------------------------------
//  此代码版权声明为全文件覆盖，如有原作者特别声明，会在下方手动补充
//  此代码版权（除特别声明外的代码）归作者本人Diego所有
//  源代码使用协议遵循本仓库的开源协议及附加协议
//  Gitee源代码仓库：https://gitee.com/diego2098/ThingsGateway
//  Github源代码仓库：https://github.com/kimdiego2098/ThingsGateway
//  使用文档：https://thingsgateway.cn/
//  QQ群：605534569
//------------------------------------------------------------------------------

using System.Linq.Expressions;

namespace TORM;

/// <summary>
/// 插入或更新操作接口，先查询数据库判断记录是否存在，再分别执行INSERT和UPDATE
/// </summary>
public interface ISaveable<T> where T : class
{
    /// <summary>
    /// 指定更新列
    /// </summary>
    ISaveable<T> UpdateColumns(params string[] columns);

    /// <summary>
    /// 指定更新列（Lambda表达式）
    /// </summary>
    ISaveable<T> UpdateColumns(Expression<Func<T, object>> expression);

    /// <summary>
    /// 忽略列
    /// </summary>
    ISaveable<T> IgnoreColumns(params string[] columns);

    /// <summary>
    /// 忽略列（Lambda表达式）
    /// </summary>
    ISaveable<T> IgnoreColumns(Expression<Func<T, object>> expression);

    /// <summary>
    /// 指定判断记录是否存在的条件列（替代默认的主键匹配）
    /// </summary>
    ISaveable<T> WhereColumns(params string[] columns);
    /// <summary>
    /// 指定判断记录是否存在的条件列（替代默认的主键匹配）
    /// </summary>
    ISaveable<T> WhereColumns(HashSet<string> columns);

    /// <summary>
    /// 指定判断记录是否存在的条件列（Lambda表达式，替代默认的主键匹配）
    /// </summary>
    ISaveable<T> WhereColumns(Expression<Func<T, object>> expression);

    /// <summary>
    /// 指定操作的表名（用于分表场景覆盖默认表名）
    /// </summary>
    ISaveable<T> As(string tableName);

    /// <summary>
    /// 设置分批次大小，用于批量保存时分批处理
    /// </summary>
    ISaveable<T> BatchSize(int batchSize);

    /// <summary>
    /// 强制使用传统模式（先查询再操作），禁用原生 UPSERT 优化
    /// </summary>
    ISaveable<T> UseLegacyMode();

    /// <summary>
    /// 分离实体为待插入和待更新，通过查询数据库判断记录是否存在
    /// </summary>
    Task<(List<T> ToInsert, List<T> ToUpdate)> SplitAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// 执行插入或更新，返回影响行数
    /// </summary>
    Task<int> ExecuteAsync(CancellationToken cancellationToken = default);
}
