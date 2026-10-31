

using System.Data.Common;
using System.Text;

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
    DbParameter CreateParameter(string parameterName, object parameterValue);

    /// <summary>已知映射列时保留类型信息，使空二进制等值不会被驱动推断为字符串。</summary>
    DbParameter CreateParameter(string parameterName, object? parameterValue, EntityColumnInfo? column)
        => CreateParameter(parameterName, parameterValue ?? DBNull.Value);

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

    /// <summary>缓存右引号转义文本，避免 SQL 构建时重复拼接。</summary>
    string EscapedQuoteRight => string.Concat(QuoteRight, QuoteRight);

    /// <summary>
    /// 返回数据库方言用于不区分大小写比较的列表达式；默认依赖列排序规则，避免对列套用函数破坏普通索引。
    /// </summary>
    string GetCaseInsensitiveColumnExpression(string quotedColumn) => quotedColumn;

    /// <summary>
    /// 返回数据库方言用于不区分大小写匹配的LIKE运算符。
    /// </summary>
    string CaseInsensitiveLikeOperator => "LIKE";

    /// <summary>
    /// 返回数据库方言用于不区分大小写等值比较的运算符。
    /// </summary>
    string CaseInsensitiveEqualityOperator => "=";

    /// <summary>
    /// 返回数据库方言用于不区分大小写不等值比较的运算符。
    /// </summary>
    string CaseInsensitiveInequalityOperator => "<>";

    /// <summary>
    /// 标识符允许的最大长度。
    /// </summary>
    int MaxIdentifierLength => 255;

    /// <summary>单条命令的参数预算，为不同数据库保留内部参数余量。</summary>
    int MaxParametersPerCommand => 10000;

    /// <summary>单层联合查询的分支预算，避免超过数据库编译限制。</summary>
    int MaxUnionAllTerms => 1000;

    /// <summary>少量键、多分表时首次定位的表数预算；低延迟本地库可先探测目录首表，网络库默认整批定位。</summary>
    int InitialSplitLookupTables => int.MaxValue;

    /// <summary>由实现库取得跨进程逻辑表写锁；锁必须覆盖结构准备、数据事务及外部事务完成。</summary>
    Task<IAsyncDisposable> AcquireSplitTableWriteLockAsync(IAdo ado, string baseTableName, CancellationToken cancellationToken)
        => throw new NotSupportedException("This provider does not support coordinated split-table writes.");

    /// <summary>锁取得或事务结果未知时淘汰原会话；服务器实现必须防止物理会话携锁返回连接池。</summary>
    ValueTask DiscardSplitTableWriteSessionAsync(DbConnection connection) => new(connection.CloseAsync());

    /// <summary>实现库给出与其服务器锁相同的逻辑身份，使同一外部事务可重入且不混淆大小写敏感对象。</summary>
    string GetSplitTableWriteLockKey(string baseTableName) => baseTableName;

    /// <summary>目录身份采用实现方的保守名称比较，大小写敏感数据库不能把邻近逻辑表混入缓存。</summary>
    StringComparison SplitTableNameComparison => StringComparison.Ordinal;

    /// <summary>实现方规范化可共享状态的存储身份；返回空值表示只能在当前连接内保留状态。</summary>
    string? GetSplitTableStorageIdentity(string connectionString)
        => new DbConnectionStringBuilder { ConnectionString = connectionString }.ConnectionString;

    /// <summary>
    /// 包装并转义标识符名称，拒绝空值和控制字符以避免生成不可预测的SQL。
    /// </summary>
    string QuoteName(string name)
    {
        ValidateIdentifier(name);
        var quoteIndex = name.IndexOf(QuoteRight, StringComparison.Ordinal);
        if (quoteIndex < 0)
            return string.Concat(QuoteLeft, name, QuoteRight);
        var escaped = name.Replace(QuoteRight, EscapedQuoteRight, StringComparison.Ordinal);
        return string.Concat(QuoteLeft, escaped, QuoteRight);
    }

    /// <summary>直接向当前 SQL 缓冲追加转义后的标识符，避免每个列名创建中间字符串；追加前完成字符与长度校验。</summary>
    void AppendQuotedName(StringBuilder builder, string name)
    {
        ValidateIdentifier(name);
        var right = QuoteRight;
        ArgumentException.ThrowIfNullOrEmpty(right);
        var remaining = name.AsSpan();
        builder.Append(QuoteLeft);
        int index;
        while ((index = remaining.IndexOf(right.AsSpan(), StringComparison.Ordinal)) >= 0)
        {
            builder.Append(remaining[..index]);
            builder.Append(EscapedQuoteRight);
            remaining = remaining[(index + right.Length)..];
        }
        builder.Append(remaining);
        builder.Append(right);
    }

    /// <summary>字符串返回与缓冲追加两条路径遵循相同标识符边界，非法名称不能进入执行语句。</summary>
    private void ValidateIdentifier(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (name.Length > MaxIdentifierLength)
            throw new ArgumentOutOfRangeException(nameof(name), name.Length, $"Identifier length cannot exceed {MaxIdentifierLength}.");
        for (var index = 0; index < name.Length; index++)
        {
            if (char.IsControl(name[index]))
                throw new ArgumentException("Identifier cannot contain control characters.", nameof(name));
        }
    }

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
    IDeletable<T> CreateDeletable<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(IAdo ado, IEnumerable<T>? entities = null) where T : class
        => new DeletableProvider<T>(ado, this, entities);

    /// <summary>
    /// 创建更新操作
    /// </summary>
    IUpdatable<T> CreateUpdatable<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(IAdo ado, IEnumerable<T>? entities = null) where T : class
        => new UpdatableProvider<T>(ado, this, entities);

    /// <summary>
    /// 创建插入或更新操作
    /// </summary>
    ISavable<T> CreateSavable<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(IAdo ado, IEnumerable<T> entities) where T : class
        => new SavableProvider<T>(ado, this, entities);

    /// <summary>
    /// 创建大数据批量操作
    /// </summary>
    IBulkCopy<T> CreateBulkCopy<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(IAdo ado) where T : class;

    #endregion
}
