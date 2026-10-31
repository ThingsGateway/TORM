using Xunit;

using DatabaseType = TORM.DatabaseType;

namespace TGateway.Test.OrmTest;

/// <summary>
/// 覆盖数据库提供程序、插入列策略和CodeFirst索引行为。
/// </summary>
public sealed class ProviderContractIntegrationTests : OrmTestBase
{
    /// <summary>
    /// 验证各数据库标识符的右引号转义、字符范围和长度上限。
    /// </summary>
    [Theory]
    [MemberData(nameof(AllDbTypes))]
    public void IdentifierPolicy_AllProviders_EnforcesCurrentContract(DatabaseType dbType)
    {
        using var db = CreateNoConnectionStringClient(dbType);
        var provider = db.DbProvider;
        var embeddedRightQuote = $"设备.分组{provider.QuoteRight}列";

        var quoted = provider.QuoteName(embeddedRightQuote);

        Assert.StartsWith(provider.QuoteLeft, quoted, StringComparison.Ordinal);
        Assert.EndsWith(provider.QuoteRight, quoted, StringComparison.Ordinal);
        Assert.Contains(provider.QuoteRight + provider.QuoteRight, quoted, StringComparison.Ordinal);
        Assert.Equal(provider.MaxIdentifierLength + provider.QuoteLeft.Length + provider.QuoteRight.Length, provider.QuoteName(new string('a', provider.MaxIdentifierLength)).Length);
        Assert.Throws<ArgumentException>(() => provider.QuoteName(string.Empty));
        Assert.Throws<ArgumentException>(() => provider.QuoteName("line\nbreak"));
        Assert.Throws<ArgumentOutOfRangeException>(() => provider.QuoteName(new string('a', provider.MaxIdentifierLength + 1)));
    }

    /// <summary>
    /// 验证Insertable、Savable、BulkInsert和BulkMerge共享IsOnlyIgnoreInsert列策略，同时保留更新能力。
    /// </summary>
    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task InsertColumnPolicy_AllWriteEntrypoints_UseSameColumns(DatabaseType dbType, string connectionString)
    {
        const string tableName = "contract_insert_policy";
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await CreateInsertPolicyTableAsync(db, tableName);

            await db.Insertable(new InsertPolicyEntity { Id = 1, Name = "insertable", AuditValue = "ignored-1" }).As(tableName).ExecuteAsync();
            await db.Savable(new InsertPolicyEntity { Id = 2, Name = "savable", AuditValue = "ignored-2" }).As(tableName).ExecuteAsync();
            await db.BulkCopy<InsertPolicyEntity>().As(tableName).BulkInsertAsync([
                new InsertPolicyEntity { Id = 3, Name = "bulk-insert", AuditValue = "ignored-3" },
            ]);
            await db.BulkCopy<InsertPolicyEntity>().As(tableName).BulkMergeAsync([
                new InsertPolicyEntity { Id = 4, Name = "bulk-merge", AuditValue = "ignored-4" },
            ]);

            var insertedRows = await db.Queryable<InsertPolicyEntity>().As(tableName).OrderBy(x => x.Id).ToListAsync();
            Assert.Equal(4, insertedRows.Count);
            Assert.All(insertedRows, row => Assert.Equal("database-default", row.AuditValue));

            await db.BulkCopy<InsertPolicyEntity>()
                .As(tableName)
                .UpdateColumns(nameof(InsertPolicyEntity.AuditValue))
                .BulkMergeAsync([
                    new InsertPolicyEntity { Id = 1, Name = "unchanged", AuditValue = "updated" },
                ]);

            var updated = await db.Queryable<InsertPolicyEntity>().As(tableName).Where(x => x.Id == 1).FirstAsync();
            Assert.Equal("updated", updated!.AuditValue);
            Assert.Equal("insertable", updated.Name);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, tableName);
        }
    }

    /// <summary>
    /// 验证三种原生 BulkMerge 在仅更新插入忽略列时仍走原生合并 SQL，不回退到存在性查询。
    /// </summary>
    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task BulkMerge_OnlyIgnoreInsertColumn_UsesNativeMergePath(DatabaseType dbType, string connectionString)
    {
        const string tableName = "native_merge_policy";
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await CreateInsertPolicyTableAsync(db, tableName);
            await db.Insertable(new InsertPolicyEntity { Id = 1, Name = "initial", AuditValue = "database-default" }).As(tableName).ExecuteAsync();
            var sql = new List<string>();
            db.Aop.OnLogExecuting = (statement, _) => sql.Add(statement);

            await db.BulkCopy<InsertPolicyEntity>()
                .As(tableName)
                .UpdateColumns(nameof(InsertPolicyEntity.AuditValue))
                .BulkMergeAsync([new InsertPolicyEntity { Id = 1, Name = "ignored-name", AuditValue = "updated" }]);

            if (dbType == DatabaseType.SqlServer)
                Assert.Contains(sql, statement => statement.Contains("MERGE", StringComparison.OrdinalIgnoreCase));
            else if (dbType == DatabaseType.MySql)
                Assert.Contains(sql, statement => statement.Contains("ON DUPLICATE KEY UPDATE", StringComparison.OrdinalIgnoreCase));
            else if (dbType == DatabaseType.PostgreSql)
                Assert.Contains(sql, statement => statement.Contains("ON CONFLICT", StringComparison.OrdinalIgnoreCase));
            else
                Assert.Contains(sql, statement => statement.Contains("SELECT", StringComparison.OrdinalIgnoreCase));

            if (dbType is DatabaseType.SqlServer or DatabaseType.MySql or DatabaseType.PostgreSql)
                Assert.DoesNotContain(sql, statement => statement.Contains("SELECT COUNT", StringComparison.OrdinalIgnoreCase));

            var persisted = await db.Queryable<InsertPolicyEntity>().As(tableName).FirstAsync();
            Assert.NotNull(persisted);
            Assert.Equal("initial", persisted.Name);
            Assert.Equal("updated", persisted.AuditValue);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, tableName);
        }
    }

    /// <summary>
    /// 验证新增整数、布尔、日期和小数非空列时不生成字符串默认值，并能读取到完整列定义。
    /// </summary>
    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task AddColumnPolicy_AllProviders_AddTypedNonNullableColumnsWithoutStringDefault(DatabaseType dbType, string connectionString)
    {
        const string tableName = "contract_add_column";
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.As(tableName).InitTableAsync<SchemaBaseEntity>();
            var executedSql = new List<string>();
            db.Aop.OnLogExecuting = (sql, _) => executedSql.Add(sql);
            var definitions = new[]
            {
                "IntValue",
                "BoolValue",
                "DateValue",
                "DecimalValue",
            };

            await db.CodeFirst.As(tableName).InitTableAsync<ExpandedSchemaEntity>();

            var columns = await db.DbMaintenance.GetColumnInfosAsync(tableName);
            Assert.All(definitions, definition => Assert.Contains(columns, column => string.Equals(column.ColumnName, definition, StringComparison.OrdinalIgnoreCase)));
            Assert.DoesNotContain(executedSql, sql => sql.Contains("DEFAULT ''", StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, tableName);
        }
    }

    /// <summary>
    /// 验证索引查询限定物理表，并能读取列顺序、排序方向和唯一性。
    /// </summary>
    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task IndexPolicy_AllProviders_IsTableScopedAndReportsFullDefinition(DatabaseType dbType, string connectionString)
    {
        const string tableName = "contract_index_policy";
        const string otherTableName = "contract_index_other";
        const string indexName = "IX_contract_Code_Name";
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.As(tableName).InitTableAsync<IndexPolicyEntity>();
            await db.CodeFirst.As(otherTableName).InitTableAsync<SchemaBaseEntity>();

            Assert.True(await db.DbMaintenance.IndexExistsAsync(tableName, indexName));
            var schema = dbType == DatabaseType.PostgreSql ? "public" : dbType == DatabaseType.SqlServer ? "dbo" : null;
            Assert.True(await db.DbMaintenance.IndexExistsAsync(tableName, indexName, schema));
            var missingSchema = dbType == DatabaseType.Sqlite ? "temp" : "schema_that_does_not_exist";
            Assert.False(await db.DbMaintenance.IndexExistsAsync(tableName, indexName, missingSchema));
            Assert.False(await db.DbMaintenance.IndexExistsAsync(otherTableName, indexName));

            var index = Assert.Single(await db.DbMaintenance.GetIndexInfosAsync(tableName), item => string.Equals(item.IndexName, indexName, StringComparison.OrdinalIgnoreCase));
            Assert.True(index.IsUnique);
            Assert.Equal(["Code", "Name"], index.Columns);
            Assert.Equal([OrderByType.Desc, OrderByType.Asc], index.OrderByTypes);

            if (dbType is DatabaseType.MySql or DatabaseType.SqlServer)
            {
                await db.DbMaintenance.CreateIndexAsync(otherTableName, indexName, [nameof(SchemaBaseEntity.Value)]);
                Assert.True(await db.DbMaintenance.IndexExistsAsync(otherTableName, indexName));
            }
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, tableName, otherTableName);
        }
    }

    /// <summary>
    /// 验证CodeFirst会删除并重建列顺序、排序方向或唯一性不一致的同名索引。
    /// </summary>
    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task IndexPolicy_CodeFirst_RebuildsMismatchedDefinition(DatabaseType dbType, string connectionString)
    {
        const string tableName = "contract_index_rebuild";
        var indexName = EntityInfo.GetEntityInfo<IndexPolicyEntity>().WithTableName(tableName).Indexes.Single().Name;
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            await db.CodeFirst!.As(tableName).InitTableAsync<IndexPolicyEntity>();
            await db.DbMaintenance.DropIndexAsync(tableName, indexName);
            Assert.False(await db.DbMaintenance.IndexExistsAsync(tableName, indexName));
            await db.DbMaintenance.CreateIndexAsync(tableName, indexName, ["Name", "Code"], false, [OrderByType.Asc, OrderByType.Desc]);

            await db.CodeFirst.As(tableName).InitTableAsync<IndexPolicyEntity>();

            var rebuilt = Assert.Single(await db.DbMaintenance.GetIndexInfosAsync(tableName), item => string.Equals(item.IndexName, indexName, StringComparison.OrdinalIgnoreCase));
            Assert.True(rebuilt.IsUnique);
            Assert.Equal(["Code", "Name"], rebuilt.Columns);
            Assert.Equal([OrderByType.Desc, OrderByType.Asc], rebuilt.OrderByTypes);
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, tableName);
        }
    }

    /// <summary>
    /// 验证普通CodeFirst的As覆盖名同时用于建表和存在性查询。
    /// </summary>
    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task CodeFirst_AsOverride_UsesEffectiveTableNameForExists(DatabaseType dbType, string connectionString)
    {
        const string tableName = "contract_codefirst_override";
        using var db = await CreateClient(dbType, connectionString);
        try
        {
            db.CodeFirst!.As(tableName);
            await db.CodeFirst.InitTableAsync(typeof(SchemaBaseEntity));

            Assert.True(await db.CodeFirst.TableExistsAsync<SchemaBaseEntity>());
            Assert.True(await db.DbMaintenance.TableExistsAsync(tableName));
        }
        finally
        {
            await CleanupTestAsync(db, connectionString, tableName);
        }
    }

    /// <summary>
    /// 创建带数据库默认审计值的物理表，用于验证被忽略列不会覆盖默认值。
    /// </summary>
    private static async Task CreateInsertPolicyTableAsync(OrmClient db, string tableName)
    {
        await db.DbMaintenance.DropTableAsync(tableName);
        Func<string, string> quote = db.DbProvider.QuoteName;
        var stringType = db.DbProvider.DatabaseType switch
        {
            DatabaseType.MySql => "VARCHAR(100)",
            DatabaseType.PostgreSql => "VARCHAR(100)",
            DatabaseType.SqlServer => "NVARCHAR(100)",
            _ => "TEXT",
        };
        var sql = $"CREATE TABLE {quote(tableName)} ({quote("Id")} INT NOT NULL PRIMARY KEY, {quote("Name")} {stringType} NULL, {quote("AuditValue")} {stringType} DEFAULT 'database-default')";
        await db.Ado.ExecuteNonQueryAsync(sql);
    }
}

/// <summary>
/// 验证各写入入口插入列语义的实体。
/// </summary>
[OrmTable(TableName = "contract_insert_policy")]
public sealed class InsertPolicyEntity
{
    /// <summary>业务主键。</summary>
    [OrmColumn(IsPrimaryKey = true)]
    public int Id { get; set; }

    /// <summary>普通写入列。</summary>
    public string? Name { get; set; }

    /// <summary>插入时由数据库负责、更新时仍可写入的审计列。</summary>
    [OrmColumn(IsOnlyIgnoreInsert = true, IsNullable = NullableState.Nullable)]
    public string? AuditValue { get; set; }
}

/// <summary>
/// 提供CodeFirst新增列和索引表域验证所需的最小表结构。
/// </summary>
[OrmTable(TableName = "contract_schema_base")]
public sealed class SchemaBaseEntity
{
    /// <summary>业务主键。</summary>
    [OrmColumn(IsPrimaryKey = true)]
    public int Id { get; set; }

    /// <summary>索引测试列。</summary>
    public int Value { get; set; }
}

/// <summary>
/// 在已有基础表上触发四种非空类型列新增的CodeFirst实体。
/// </summary>
[OrmTable(TableName = "contract_schema_base")]
public sealed class ExpandedSchemaEntity
{
    /// <summary>已有业务主键。</summary>
    [OrmColumn(IsPrimaryKey = true)]
    public int Id { get; set; }

    /// <summary>新增整数列。</summary>
    public int IntValue { get; set; }

    /// <summary>新增布尔列。</summary>
    public bool BoolValue { get; set; }

    /// <summary>新增日期列。</summary>
    public DateTime DateValue { get; set; }

    /// <summary>新增小数列。</summary>
    public decimal DecimalValue { get; set; }
}

/// <summary>
/// 定义需要CodeFirst精确维护的复合唯一索引。
/// </summary>
[OrmTable(TableName = "contract_index_policy")]
[OrmIndex("IX_contract_Code_Name", nameof(Code), OrderByType.Desc, nameof(Name), OrderByType.Asc, true)]
public sealed class IndexPolicyEntity
{
    /// <summary>业务主键。</summary>
    [OrmColumn(IsPrimaryKey = true)]
    public int Id { get; set; }

    /// <summary>复合索引第一列。</summary>
    [OrmColumn(Length = 100)]
    public string Code { get; set; } = string.Empty;

    /// <summary>复合索引第二列。</summary>
    [OrmColumn(Length = 100)]
    public string Name { get; set; } = string.Empty;
}
