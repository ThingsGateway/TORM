//------------------------------------------------------------------------------
//  此代码版权声明为全文件覆盖，如有原作者特别声明，会在下方手动补充
//  此代码版权（除特别声明外的代码）归作者本人Diego所有
//  源代码使用协议遵循本仓库的开源协议及附加协议
//  Gitee源代码仓库：https://gitee.com/diego2098/ThingsGateway
//  Github源代码仓库：https://github.com/kimdiego2098/ThingsGateway
//  使用文档：https://thingsgateway.cn/
//  QQ群：605534569
//------------------------------------------------------------------------------

using System.Data.Common;

namespace TORM;

/// <summary>
/// 数据库提供程序接口，每个数据库实现自己的Provider
/// </summary>
public interface IDbProvider : IAsyncDisposable, IDisposable
{
    /// <summary>
    /// 数据库类型
    /// </summary>
    DatabaseType DatabaseType { get; }

    /// <summary>
    /// 创建数据库连接
    /// </summary>
    DbConnection CreateConnection(string connectionString);

    /// <summary>
    /// 创建参数
    /// </summary>
    DbParameter CreateParameter(string ParameterName, object ParameterValue);

    /// <summary>
    /// 获取参数前缀符号，如 @ : ?
    /// </summary>
    string ParameterPrefix { get; }

    /// <summary>
    /// 获取标识符左引号，如 [ ` "
    /// </summary>
    string QuoteLeft { get; }

    /// <summary>
    /// 获取标识符右引号，如 ] ` "
    /// </summary>
    string QuoteRight { get; }

    /// <summary>
    /// 包装标识符名称
    /// </summary>
    string QuoteName(string name) => $"{QuoteLeft}{name}{QuoteRight}";

    /// <summary>
    /// 获取将表达式转换为 double 类型的 SQL 表达式
    /// </summary>
    string GetCastToDoubleExpression(string expression) => $"CAST({expression} AS FLOAT)";

    #region 组件

    /// <summary>
    /// SQL构建器
    /// </summary>
    ISqlBuilder SqlBuilder { get; }

    /// <summary>
    /// 数据库类型绑定，负责CLR与数据库之间的类型转换
    /// </summary>
    IDbBind DbBind { get; }

    #endregion

    #region 工厂方法

    /// <summary>
    /// 创建ADO操作实例
    /// </summary>
    IAdo CreateAdo(ConnectionConfig config) => new AdoProvider(config, this);

    /// <summary>
    /// 可选清空池等资源，ADO实例在Dispose时会调用此方法，默认不做任何操作
    /// </summary>
    /// <param name="ado"></param>
    /// <returns></returns>
    ValueTask AdoCleanAsync(IAdo ado)
    {
        AdoClean(ado);
        return ValueTask.CompletedTask;
    }
    /// <summary>
    /// 可选清空池等资源，ADO实例在Dispose时会调用此方法，默认不做任何操作
    /// </summary>
    /// <param name="ado"></param>
    /// <returns></returns>
    void AdoClean(IAdo ado);
    /// <summary>
    /// 创建CodeFirst实例，null表示不支持
    /// </summary>
    ICodeFirst? CreateCodeFirst(IAdo ado, IDbMaintenance dbMaintenance) => null;

    /// <summary>
    /// 创建DbMaintenance实例，null表示不支持
    /// </summary>
    IDbMaintenance? CreateDbMaintenance(IAdo ado) => null;

    /// <summary>
    /// 创建查询操作
    /// </summary>
    IOrmQueryable<T> CreateQueryable<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(IAdo ado) where T : class
        => new OrmQueryableProvider<T>(ado, this);

    /// <summary>
    /// 创建插入操作
    /// </summary>
    IInsertable<T> CreateInsertable<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(IAdo ado, IEnumerable<T> entities) where T : class
        => new InsertableProvider<T>(ado, this, entities);

    /// <summary>
    /// 创建删除操作
    /// </summary>
    IDeleteable<T> CreateDeleteable<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(IAdo ado, IEnumerable<T>? entities = null) where T : class
        => new DeleteableProvider<T>(ado, this, entities);

    /// <summary>
    /// 创建更新操作
    /// </summary>
    IUpdateable<T> CreateUpdateable<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(IAdo ado, IEnumerable<T>? entities = null) where T : class
        => new UpdateableProvider<T>(ado, this, entities);

    /// <summary>
    /// 创建插入或更新操作
    /// </summary>
    ISaveable<T> CreateSaveable<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(IAdo ado, IEnumerable<T> entities) where T : class
        => new SaveableProvider<T>(ado, this, entities);

    /// <summary>
    /// 创建大数据批量操作
    /// </summary>
    IBulkCopy<T> CreateBulkCopy<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(IAdo ado) where T : class;

    #endregion
}
