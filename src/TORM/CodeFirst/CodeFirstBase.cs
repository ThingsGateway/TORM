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
/// CodeFirst基类，从实体自动创建/更新数据库表结构
/// </summary>
public class CodeFirstBase : ICodeFirst
{
    /// <summary>
    /// ADO操作对象
    /// </summary>
    protected IAdo Ado { get; }
    /// <summary>
    /// 数据库提供程序
    /// </summary>
    protected IDbProvider DbProvider { get; }
    /// <summary>
    /// 数据库维护对象
    /// </summary>
    protected IDbMaintenance DbMaintenance { get; }

    /// <summary>
    /// 自定义表名覆盖（用于分表场景）
    /// </summary>
    protected string? _tableNameOverride;

    /// <summary>
    /// 构造函数
    /// </summary>
    /// <param name="ado">ADO操作对象</param>
    /// <param name="dbProvider">数据库提供程序</param>
    /// <param name="dbMaintenance">数据库维护对象</param>
    protected CodeFirstBase(IAdo ado, IDbProvider dbProvider, IDbMaintenance dbMaintenance)
    {
        Ado = ado;
        DbProvider = dbProvider;
        DbMaintenance = dbMaintenance;
    }

    /// <inheritdoc/>
    public virtual ICodeFirst As(string tableName)
    {
        _tableNameOverride = tableName;
        return this;
    }

    /// <inheritdoc/>
    public virtual Task InitDatabaseAsync(CancellationToken cancellationToken = default)
    {
        return DbMaintenance.CreateDatabaseAsync(cancellationToken);
    }

    /// <inheritdoc/>
    public virtual Task InitTableAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(CancellationToken cancellationToken = default) where T : class
    {
        return InitTableAsync(typeof(T), cancellationToken);
    }

    /// <summary>
    /// 根据类型初始化表结构
    /// </summary>
    /// <param name="type">实体类型</param>
    /// <param name="cancellationToken">取消令牌</param>
    public virtual async Task InitTableAsync([DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] Type type, CancellationToken cancellationToken = default)
    {
        var entityInfo = EntityInfo.GetEntityInfo(type);
        var tableName = _tableNameOverride ?? entityInfo.TableName;
        await InitTableAsync(tableName, entityInfo, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public virtual async Task InitTableAsync(string tableName, EntityInfo entityInfo, CancellationToken cancellationToken = default)
    {
        await DbMaintenance.CreateDatabaseAsync(cancellationToken).ConfigureAwait(false);
        if (!await DbMaintenance.TableExistsAsync(tableName, cancellationToken).ConfigureAwait(false))
        {
            var dbColumns = BuildDbColumns(entityInfo);
            await DbMaintenance.CreateTableAsync(tableName, dbColumns, cancellationToken).ConfigureAwait(false);
        }
        else
        {
            var existingColumns = await DbMaintenance.GetColumnInfosAsync(tableName, cancellationToken).ConfigureAwait(false);
            var existingColumnNames = new HashSet<string>(existingColumns.Select(c => c.ColumnName), StringComparer.OrdinalIgnoreCase);

            foreach (var col in entityInfo.Columns)
            {
                if (!existingColumnNames.Contains(col.ColumnName))
                {
                    var dbCol = BuildDbColumn(col);
                    await DbMaintenance.AddColumnAsync(tableName, dbCol, cancellationToken).ConfigureAwait(false);
                }
            }
        }

        // 创建索引
        await CreateIndexesAsync(tableName, entityInfo, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// 创建实体定义的索引
    /// </summary>
    protected virtual async Task CreateIndexesAsync(string tableName, EntityInfo entityInfo, CancellationToken cancellationToken = default)
    {
        var existingIndexes = await DbMaintenance.GetIndexInfosAsync(tableName, cancellationToken).ConfigureAwait(false);
        foreach (var index in entityInfo.Indexes)
        {
            var existing = existingIndexes.FirstOrDefault(item => string.Equals(item.IndexName, index.Name, StringComparison.OrdinalIgnoreCase));
            if (existing == null)
            {
                await DbMaintenance.CreateIndexAsync(tableName, index.Name, index.Columns, index.IsUnique, index.OrderByTypes, cancellationToken).ConfigureAwait(false);
            }
            else if (!IsIndexDefinitionEqual(existing, index))
            {
                await DbMaintenance.DropIndexAsync(tableName, index.Name, cancellationToken).ConfigureAwait(false);
                await DbMaintenance.CreateIndexAsync(tableName, index.Name, index.Columns, index.IsUnique, index.OrderByTypes, cancellationToken).ConfigureAwait(false);
            }
        }
    }

    /// <summary>
    /// 比较索引的列顺序、唯一性和排序定义。
    /// </summary>
    private static bool IsIndexDefinitionEqual(DbIndexInfo actual, EntityIndexInfo expected)
    {
        if (actual.IsUnique != expected.IsUnique || actual.Columns.Count != expected.Columns.Count)
            return false;

        for (var i = 0; i < expected.Columns.Count; i++)
        {
            if (!string.Equals(actual.Columns[i], expected.Columns[i], StringComparison.OrdinalIgnoreCase))
                return false;

            var actualOrder = actual.OrderByTypes.Count > i ? actual.OrderByTypes[i] : OrderByType.Asc;
            var expectedOrder = expected.OrderByTypes.Count > i ? expected.OrderByTypes[i] : OrderByType.Asc;
            if (actualOrder != expectedOrder)
                return false;
        }

        return true;
    }

    /// <inheritdoc/>
    public virtual Task<bool> TableExistsAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(CancellationToken cancellationToken = default) where T : class
    {
        var entityInfo = EntityInfo.GetEntityInfo<T>();
        return DbMaintenance.TableExistsAsync(_tableNameOverride ?? entityInfo.TableName, cancellationToken);
    }

    /// <summary>
    /// 根据实体信息构建数据库列定义列表
    /// </summary>
    protected virtual List<DbColumnInfo> BuildDbColumns(EntityInfo entityInfo)
    {
        var list = new List<DbColumnInfo>(entityInfo.Columns.Count);
        foreach (var col in entityInfo.Columns)
        {
            list.Add(BuildDbColumn(col));
        }
        return list;
    }

    /// <summary>
    /// 根据实体列信息构建单个数据库列定义
    /// </summary>
    protected virtual DbColumnInfo BuildDbColumn(EntityColumnInfo col)
    {
        string dbTypeName;
        if (col.ColumnDataType != null)
            dbTypeName = DbProvider.DbBind.ResolveColumnDataType(col.ColumnDataType);
        else if (col.IsJson)
            dbTypeName = DbProvider.DbBind.GetJsonDbTypeName();
        else
            dbTypeName = DbProvider.DbBind.GetDbTypeName(col.PropertyType);

        // 如果是字符串类型且指定了长度，应用长度信息
        if (col.PropertyType == typeof(string) && col.Length > 0)
        {
            dbTypeName = DbProvider.DbBind.ApplyStringLength(dbTypeName, col.Length);
        }

        return new DbColumnInfo
        {
            ColumnName = col.ColumnName,
            DbTypeName = dbTypeName,
            ClrType = col.PropertyType,
            IsPrimaryKey = col.IsPrimaryKey,
            IsIdentity = col.IsIdentity,
            IsNullable = col.IsNullable,
        };
    }
}
