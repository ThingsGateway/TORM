

using TUtility.StringExtension;

namespace TORM;

/// <summary>
/// 数据库维护基类
/// </summary>
public abstract class DbMaintenanceBase
{
    /// <summary>
    /// ADO操作对象
    /// </summary>
    protected AdoProvider Ado { get; }
    /// <summary>
    /// 数据库提供程序
    /// </summary>
    protected IDbProvider DbProvider { get; }

    /// <summary>
    /// 构造函数
    /// </summary>
    /// <param name="ado">ADO操作对象</param>
    /// <param name="dbProvider">数据库提供程序</param>
    protected DbMaintenanceBase(AdoProvider ado, IDbProvider dbProvider)
    {
        Ado = ado;
        DbProvider = dbProvider;
    }

    /// <summary>创建数据库，数据库已存在时保留现有数据。</summary>
    public abstract Task CreateDatabaseAsync(CancellationToken cancellationToken = default);

    /// <summary>判断指定物理表是否存在。</summary>
    public abstract Task<bool> TableExistsAsync(string tableName, CancellationToken cancellationToken = default);

    /// <summary>获取当前数据库的全部表名。</summary>
    public abstract Task<List<string>> GetTableNamesAsync(CancellationToken cancellationToken = default);

    /// <summary>获取符合指定模式的表名。</summary>
    /// <param name="pattern">支持 SQL LIKE 语法的表名匹配模式。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>匹配的物理表名列表。</returns>
    public abstract Task<List<string>> GetTableNamesByPatternAsync(string pattern, CancellationToken cancellationToken = default);

    /// <summary>获取指定表的列信息。</summary>
    public abstract Task<List<DbColumnInfo>> GetColumnInfosAsync(string tableName, CancellationToken cancellationToken = default);

    /// <summary>读取当前数据库名称，不枚举其他数据库或打开额外连接。</summary>
    public virtual async Task<string> GetDatabaseNameAsync(CancellationToken cancellationToken = default)
        => (await Ado.GetOpenedConnectionAsync(cancellationToken).ConfigureAwait(false)).Database;

    /// <summary>创建一致性数据库快照到新文件，不改动源数据库的业务内容。</summary>
    public virtual Task BackupDatabaseAsync(string destinationPath, CancellationToken cancellationToken = default)
        => throw new NotSupportedException("File database backups are not supported by this provider.");

    /// <summary>关系库对象目录 SQL，由实现库指定当前数据库及关键字匹配语法。</summary>
    protected virtual string ObjectMetadataSql => throw new NotSupportedException("Object metadata discovery is not supported.");

    /// <summary>关系库列目录限定条件，由实现库指定数据库和系统 schema 边界。</summary>
    protected virtual string ColumnMetadataPredicate => throw new NotSupportedException("Column metadata discovery is not supported.");

    /// <summary>有界读取表与视图目录，列顺序为 schema、名称和对象类型。</summary>
    public virtual Task<DbQueryResult> GetObjectMetadataAsync(string? keyword, int maxRows, CancellationToken cancellationToken = default)
        => Ado.QueryRowsAsync(ObjectMetadataSql, maxRows, [Ado.CreateParameter("@keyword", keyword?.Trim() ?? string.Empty)], cancellationToken);

    /// <summary>按 schema 与表名成对选择列目录；每表先限额再合并，避免宽表占满总预算。</summary>
    public virtual Task<DbQueryResult> GetColumnMetadataAsync(IReadOnlyList<(string? Schema, string Name)> tables, int maxRows, CancellationToken cancellationToken = default, int? maxRowsPerTable = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxRows);
        if (maxRowsPerTable.HasValue) ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxRowsPerTable.Value);
        if (tables.Count == 0) return Task.FromResult(new DbQueryResult([], []));
        var parameters = new System.Data.Common.DbParameter[tables.Count * 2];
        var predicates = new string[tables.Count];
        var tableQueries = maxRowsPerTable.HasValue ? new string[tables.Count] : null;
        const string columns = "TABLE_SCHEMA, TABLE_NAME, COLUMN_NAME, DATA_TYPE, IS_NULLABLE, ORDINAL_POSITION";
        var limit = Math.Min(maxRows, maxRowsPerTable ?? maxRows).ToString(System.Globalization.CultureInfo.InvariantCulture);
        for (var index = 0; index < tables.Count; index++)
        {
            var suffix = index.ToString(System.Globalization.CultureInfo.InvariantCulture);
            predicates[index] = $"(TABLE_SCHEMA = @schema_{suffix} AND TABLE_NAME = @table_{suffix})";
            parameters[index * 2] = Ado.CreateParameter($"@schema_{suffix}", tables[index].Schema ?? string.Empty);
            parameters[index * 2 + 1] = Ado.CreateParameter($"@table_{suffix}", tables[index].Name);
            if (tableQueries is not null)
            {
                var tableQuery = $"SELECT {columns} FROM INFORMATION_SCHEMA.COLUMNS WHERE {ColumnMetadataPredicate} AND {predicates[index]} ORDER BY ORDINAL_POSITION";
                var paged = DbProvider.SqlBuilder.BuildPagedQuery(tableQuery, limit, "0", true);
                tableQueries[index] = $"SELECT * FROM ({paged}) AS column_metadata_{suffix}";
            }
        }
        var sql = tableQueries is null
            ? $"SELECT {columns} FROM INFORMATION_SCHEMA.COLUMNS WHERE {ColumnMetadataPredicate} AND ({string.Join(" OR ", predicates)}) ORDER BY TABLE_SCHEMA, TABLE_NAME, ORDINAL_POSITION"
            : DbProvider.SqlBuilder.BuildPagedQuery(string.Join(" UNION ALL ", tableQueries) + " ORDER BY TABLE_SCHEMA, TABLE_NAME, ORDINAL_POSITION", maxRows.ToString(System.Globalization.CultureInfo.InvariantCulture), "0", true);
        return Ado.QueryRowsAsync(sql, maxRows, parameters, cancellationToken);
    }

    /// <summary>按列定义创建物理表，成功后撤销相关分表派生状态。</summary>
    public virtual async Task CreateTableAsync(string tableName, List<DbColumnInfo> columns, CancellationToken cancellationToken = default)
    {
        await CreateTableCoreAsync(tableName, columns, cancellationToken).ConfigureAwait(false);
        NotifyTableChanged(tableName, false);
    }

    /// <summary>提供程序只执行建表，统一入口负责分表目录失效。</summary>
    protected abstract Task CreateTableCoreAsync(string tableName, List<DbColumnInfo> columns, CancellationToken cancellationToken);

    /// <summary>向物理表添加列，成功后撤销该表的自动初始化状态。</summary>
    public virtual async Task AddColumnAsync(string tableName, DbColumnInfo column, CancellationToken cancellationToken = default)
    {
        await AddColumnCoreAsync(tableName, column, cancellationToken).ConfigureAwait(false);
        NotifyTableChanged(tableName, false);
    }

    /// <summary>提供程序执行列变更，成功后统一撤销该表的自动初始化状态。</summary>
    protected abstract Task AddColumnCoreAsync(string tableName, DbColumnInfo column, CancellationToken cancellationToken);

    /// <summary>删除指定物理表，成功后清理其目录和容量状态。</summary>
    public virtual async Task<bool> DropTableAsync(string tableName, CancellationToken cancellationToken = default)
    {
        var result = await DropTableCoreAsync(tableName, cancellationToken).ConfigureAwait(false);
        if (result)
            NotifyTableChanged(tableName, true);
        return result;
    }

    /// <summary>提供程序执行删除，统一入口同步清理目录和容量。</summary>
    protected abstract Task<bool> DropTableCoreAsync(string tableName, CancellationToken cancellationToken);

    /// <summary>删除实体类型映射的物理表。</summary>
    public virtual Task<bool> DropTableAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(CancellationToken cancellationToken = default) where T : class
    {
        return DropTableAsync(typeof(T), cancellationToken);
    }

    /// <summary>删除指定实体类型映射的物理表。</summary>
    public virtual Task<bool> DropTableAsync([DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] Type entityType, CancellationToken cancellationToken = default)
    {
        var entityInfo = EntityInfo.GetEntityInfo(entityType);
        return DropTableAsync(entityInfo.TableName, cancellationToken);
    }

    /// <summary>清空物理表数据，具体数据库的清空方式由方言实现。</summary>
    /// <param name="tableName">物理表名。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>是否成功清空。</returns>
    public virtual async Task<bool> TruncateTableAsync(string tableName, CancellationToken cancellationToken = default)
    {
        var result = await TruncateTableCoreAsync(tableName, cancellationToken).ConfigureAwait(false);
        if (result)
            NotifyTableChanged(tableName, true);
        return result;
    }

    /// <summary>提供程序清空数据，统一入口撤销容量快照。</summary>
    protected abstract Task<bool> TruncateTableCoreAsync(string tableName, CancellationToken cancellationToken);

    /// <summary>维护成功及事务结束都会清理派生状态，避免回滚后继续使用已撤销的目录。</summary>
    protected void NotifyTableChanged(string tableName, bool resetCounts)
    {
        var runtime = SplitTableRuntime.Get(Ado);
        runtime.InvalidateTable(tableName, resetCounts);
        if (Ado.Transaction != null)
            Ado.EnlistTransactionCompletion(_ => runtime.InvalidateTable(tableName, resetCounts));
    }

    /// <summary>清空实体表数据，允许覆盖默认表名。</summary>
    /// <param name="asName">可选的物理表名。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>是否成功清空。</returns>
    public virtual Task<bool> TruncateTableAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(string asName = default, CancellationToken cancellationToken = default) where T : class
    {
        var entityInfo = EntityInfo.GetEntityInfo<T>();
        if (!asName.IsNullOrEmpty())
        {
            entityInfo = entityInfo.WithTableName(asName);
        }
        return TruncateTableAsync(entityInfo.TableName, cancellationToken);
    }

    /// <summary>使用指定实体映射清空自定义物理表。</summary>
    /// <param name="tableName">物理表名。</param>
    /// <param name="entityType">实体类型。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>是否成功清空。</returns>
    public virtual Task<bool> TruncateTableAsync(string tableName, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] Type entityType, CancellationToken cancellationToken = default)
    {
        var entityInfo = EntityInfo.GetEntityInfo(entityType).WithTableName(tableName);
        return TruncateTableAsync(entityInfo.TableName, cancellationToken);
    }

    /// <summary>清空实体在指定时间范围内的全部实际分表。</summary>
    /// <typeparam name="T">分表实体类型。</typeparam>
    /// <param name="startTime">开始时间，DateTime.MinValue 表示读取截至结束时间的全部历史表。</param>
    /// <param name="endTime">结束时间。</param>
    /// <param name="asName">自定义表名前缀。</param>
    /// <param name="splitTableType">分表类型，空值使用实体配置。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>成功清空的分表数量。</returns>
    public virtual async Task<int> TruncateSplitTablesAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(DateTime startTime, DateTime endTime, string asName, SplitTableType? splitTableType = null, CancellationToken cancellationToken = default) where T : class
    {
        var info = EntityInfo.GetEntityInfo<T>().WithTableName(asName);
        var tables = await ResolveMaintenanceTablesAsync(info, startTime, endTime, splitTableType, cancellationToken).ConfigureAwait(false);
        var count = 0;
        foreach (var table in tables)
            if (await TruncateTableAsync(table, cancellationToken).ConfigureAwait(false))
                count++;
        return count;
    }

    /// <summary>删除实体在指定时间范围内的全部实际分表。</summary>
    public virtual async Task<int> DropSplitTablesAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(DateTime startTime, DateTime endTime, string asName, SplitTableType? splitTableType = null, CancellationToken cancellationToken = default) where T : class
    {
        var info = EntityInfo.GetEntityInfo<T>().WithTableName(asName);
        var tables = await ResolveMaintenanceTablesAsync(info, startTime, endTime, splitTableType, cancellationToken).ConfigureAwait(false);
        var count = 0;
        foreach (var table in tables)
            if (await DropTableAsync(table, cancellationToken).ConfigureAwait(false))
                count++;
        return count;
    }

    /// <summary>维护与查询共用真实目录，覆盖时间、行数及混合策略；错误和取消均向调用方传播。</summary>
    private Task<IReadOnlyList<string>> ResolveMaintenanceTablesAsync(EntityInfo info, DateTime startTime, DateTime endTime,
        SplitTableType? splitType, CancellationToken cancellationToken)
    {
        var type = splitType ?? info.SplitType;
        var time = Ado.ConnectionConfig.SplitTableService ?? new DefaultSplitTableService(type);
        ISplitTableService? enabledTime = time.Enable ? time : null;
        IRowCountSplitTableService? rows = info.MaxRowCount > 0
            ? Ado.ConnectionConfig.RowCountSplitTableService ?? new RowCountSplitTableService(info.MaxRowCount) : null;
        return SplitTableResolver.GetSplitTableNamesAsync(info.TableName, SplitTableContext.CrossTable(startTime, endTime), enabledTime, rows, Ado, cancellationToken);
    }

    /// <summary>创建索引，成功后撤销该表的自动初始化状态。</summary>
    /// <param name="tableName">目标表名。</param>
    /// <param name="indexName">索引名。</param>
    /// <param name="columns">索引列。</param>
    /// <param name="isUnique">是否为唯一索引。</param>
    /// <param name="orderByTypes">与索引列逐项对应的排序方式。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    public virtual async Task CreateIndexAsync(string tableName, string indexName, IReadOnlyList<string> columns, bool isUnique = false, IReadOnlyList<OrderByType>? orderByTypes = null, CancellationToken cancellationToken = default)
    {
        await CreateIndexCoreAsync(tableName, indexName, columns, isUnique, orderByTypes, cancellationToken).ConfigureAwait(false);
        NotifyTableChanged(tableName, false);
    }

    /// <summary>索引 DDL 与目录状态的通知分离，所有提供程序使用同一失效边界。</summary>
    protected abstract Task CreateIndexCoreAsync(string tableName, string indexName, IReadOnlyList<string> columns, bool isUnique, IReadOnlyList<OrderByType>? orderByTypes, CancellationToken cancellationToken);

    /// <summary>判断指定表的索引是否存在。</summary>
    /// <param name="tableName">目标表名。</param>
    /// <param name="indexName">索引名。</param>
    /// <param name="schema">可选的数据库模式名。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    public abstract Task<bool> IndexExistsAsync(string tableName, string indexName, string? schema = null, CancellationToken cancellationToken = default);

    /// <summary>删除指定表的索引，供 CodeFirst 重建定义不一致的索引。</summary>
    /// <param name="tableName">目标表名。</param>
    /// <param name="indexName">索引名。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    public virtual async Task<bool> DropIndexAsync(string tableName, string indexName, CancellationToken cancellationToken = default)
    {
        var result = await DropIndexCoreAsync(tableName, indexName, cancellationToken).ConfigureAwait(false);
        if (result)
            NotifyTableChanged(tableName, false);
        return result;
    }

    /// <summary>提供程序删除索引，未实现时保留明确的不支持错误。</summary>
    protected virtual Task<bool> DropIndexCoreAsync(string tableName, string indexName, CancellationToken cancellationToken)
    {
        throw new NotSupportedException($"Database maintenance does not support dropping index {indexName}.");
    }

    /// <summary>获取指定表的全部索引定义。</summary>
    /// <param name="tableName">物理表名。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    public abstract Task<List<DbIndexInfo>> GetIndexInfosAsync(string tableName, CancellationToken cancellationToken = default);
}
