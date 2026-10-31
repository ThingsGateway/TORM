using Xunit;
using System.Data.Common;

namespace TGateway.Test.OrmTest;

/// <summary>使用已配置的真实关系型数据库验证分表共用层与原生批量实现的接入。</summary>
public sealed class SplitTableProviderIntegrationTests : OrmTestBase
{
    /// <summary>普通和原生批量修改只触及物理表，后续月份失败会回滚此前月份的数据。</summary>
    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task SplitNativeBulk_RespectsRoutingAndAtomicDataWrites(DatabaseType databaseType, string connectionString)
    {
        using var db = await CreateClient(databaseType, connectionString);
        var name = $"opt_native_{Guid.NewGuid():N}";
        try
        {
            await db.CodeFirst!.InitTableAsync(name, EntityInfo.GetEntityInfo<SplitOptimizationMonth>());
            await db.Insertable(Month(1, 1, 1)).As(name).ExecuteAsync();
            await db.BulkCopy<SplitOptimizationMonth>().As(name).SplitTable().BulkInsertAsync([Month(1, 1, 2), Month(99, 2, 3)]);
            Assert.Equal(1, await db.BulkCopy<SplitOptimizationMonth>().As(name).SplitTable().BulkUpdateAsync([Month(1, 1, 4)]));
            Assert.Equal(1, (await db.Queryable<SplitOptimizationMonth>().As(name).FirstAsync())!.Amount);
            Assert.Equal(4, (await db.Queryable<SplitOptimizationMonth>().As(name).Split().Where(row => row.Id == 1).FirstAsync())!.Amount);
            Assert.Equal(2, await db.BulkCopy<SplitOptimizationMonth>().As(name).SplitTable().BulkMergeAsync([Month(1, 1, 5), Month(2, 3, 6)]));
            Assert.Equal(1, await db.BulkCopy<SplitOptimizationMonth>().As(name).SplitTable().BulkMergeAsync([Month(3, 1, 7)]));
            Assert.Equal(1, await db.Queryable<SplitOptimizationMonth>().As(name).Split().Where(row => row.Id == 3).CountAsync());
            await Assert.ThrowsAnyAsync<DbException>(() => db.InsertableRange(new[] { Month(10, 1, 10), Month(99, 2, 99) }).As(name).SplitTable().ExecuteAsync());
            Assert.Equal(0, await db.Queryable<SplitOptimizationMonth>().As(name).Split().Where(row => row.Id == 10).CountAsync());
            Assert.Equal(4, await db.Queryable<SplitOptimizationMonth>().As(name).Split().CountAsync());
            await Assert.ThrowsAnyAsync<DbException>(() => db.BulkCopy<SplitOptimizationMonth>().As(name).SplitTable()
                .BulkInsertAsync([Month(11, 1, 11), Month(99, 2, 99)]));
            Assert.Equal(0, await db.Queryable<SplitOptimizationMonth>().As(name).Split().Where(row => row.Id == 11).CountAsync());
            if (databaseType == DatabaseType.MySql)
            {
                var physicalTable = name + "_202401";
                var indexName = EntityInfo.GetEntityInfo<SplitOptimizationMonth>().WithTableName(physicalTable).Indexes[0].Name;
                await db.DbMaintenance!.DropIndexAsync(physicalTable, indexName);
                await db.Ado.BeginTransactionAsync();
                await db.Insertable(Month(50, 1, 50)).As(physicalTable).ExecuteAsync();
                await Assert.ThrowsAsync<InvalidOperationException>(() => db.Insertable(Month(51, 1, 51)).As(name).SplitTable().ExecuteAsync());
                Assert.NotNull(db.Ado.Transaction);
                await db.Ado.RollbackTransactionAsync();
                Assert.Equal(0, await db.Queryable<SplitOptimizationMonth>().As(physicalTable).Where(row => row.Id == 50).CountAsync());
            }
        }
        finally
        {
            if (db.Ado.Transaction != null)
                await db.Ado.RollbackTransactionAsync();
            await DropTablesByPatternAsync(db, name + "%");
            CleanupDbFile(connectionString);
        }
    }

    /// <summary>全局聚合、按未投影列分页和数据库比较键必须在各提供程序中实际执行。</summary>
    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task SplitGlobalQueries_ExecuteOnEveryProvider(DatabaseType databaseType, string connectionString)
    {
        using var db = await CreateClient(databaseType, connectionString);
        var name = $"opt_query_{Guid.NewGuid():N}";
        var keyName = $"opt_key_{Guid.NewGuid():N}";
        try
        {
            await db.InsertableRange(new[] { Month(1, 1, 2), Month(2, 1, 2), Month(3, 2, 8) }).As(name).SplitTable().ExecuteAsync();
            Assert.Equal(12, await db.Queryable<SplitOptimizationMonth>().As(name).Split().SumAsync(row => row.Amount));
            Assert.Equal(4, await db.Queryable<SplitOptimizationMonth>().As(name).Split().Select(row => row.Amount).Avg<double>().FirstAsync());
            Assert.Equal(10, await db.Queryable<SplitOptimizationMonth>().As(name).Split().Select(row => row.Amount).Distinct().Sum<int>().FirstAsync());
            Assert.Equal(4, await db.Queryable<SplitOptimizationMonth>().As(name).Split().OrderBy(row => row.Id).Take(2)
                .Select(row => row.Amount).Sum<int>().FirstAsync());
            await Assert.ThrowsAsync<InvalidCastException>(() => db.Queryable<SplitOptimizationMonth>().As(name).Split()
                .Select(row => row.Value).Cast(typeof(int)).ToListAsync());
            Assert.Equal(3, await db.Queryable<SplitOptimizationMonth>().As(name).Split().CountAsync());
            var page = await db.Queryable<SplitOptimizationMonth>().As(name).Split().ToPageListAsync(2, 2);
            Assert.Equal(3, page.Total);
            Assert.Single(page.Records);
            var duplicate = Month(4, 2, 4);
            duplicate.Value = "v-3";
            await Assert.ThrowsAnyAsync<DbException>(() => db.Insertable(duplicate).As(name).SplitTable().ExecuteAsync());
            var key = new DateTime(2024, 1, 2, 3, 4, 5, DateTimeKind.Unspecified);
            await db.Insertable(new SplitOptimizationDateKey { Id = key, Value = "original" }).As(keyName).SplitTable().ExecuteAsync();
            Assert.Equal(1, await db.Updatable(new SplitOptimizationDateKey { Id = key, Value = "changed" }).As(keyName).SplitTable().ExecuteAsync());
            Assert.Equal("changed", (await db.Queryable<SplitOptimizationDateKey>().As(keyName).Split().FirstAsync())!.Value);
        }
        finally
        {
            await DropTablesByPatternAsync(db, name + "%", keyName + "%");
            CleanupDbFile(connectionString);
        }
    }

    /// <summary>已预建的物理桶可以参加外部事务，回滚后批量插入仍使用首桶容量。</summary>
    [Theory]
    [MemberData(nameof(AllAvailableDbTypes))]
    public async Task SplitCapacity_FollowsExternalTransactionOutcome(DatabaseType databaseType, string connectionString)
    {
        using var db = await CreateClient(databaseType, connectionString);
        var name = $"opt_tx_{Guid.NewGuid():N}";
        try
        {
            await db.CodeFirst!.InitTableAsync(name + "_202401_1", EntityInfo.GetEntityInfo<SplitOptimizationHybrid>());
            await db.Ado.BeginTransactionAsync();
            var outcomes = new List<TransactionOutcome>();
            db.Ado.EnlistTransactionCompletion(outcomes.Add);
            await db.BulkCopy<SplitOptimizationHybrid>().As(name).SplitTable().BulkInsertAsync(Hybrid(1, 2));
            await db.Ado.RollbackTransactionAsync();
            Assert.Equal(new TransactionOutcome(false, true), Assert.Single(outcomes));
            await db.InsertableRange(Hybrid(3, 4)).As(name).SplitTable().ExecuteAsync();
            Assert.Equal(2, await db.Queryable<SplitOptimizationHybrid>().As(name + "_202401_1").CountAsync());
            Assert.False(await db.DbMaintenance!.TableExistsAsync(name + "_202401_2"));
            if (databaseType == DatabaseType.MySql)
            {
                await db.Ado.BeginTransactionAsync();
                await Assert.ThrowsAsync<InvalidOperationException>(() => db.Insertable(new SplitOptimizationHybrid
                    { Id = 5, Time = new DateTime(2024, 2, 5) }).As(name).SplitTable().ExecuteAsync());
                Assert.NotNull(db.Ado.Transaction);
                await db.Ado.RollbackTransactionAsync();
            }
        }
        finally
        {
            if (db.Ado.Transaction != null)
                await db.Ado.RollbackTransactionAsync();
            await DropTablesByPatternAsync(db, name + "%");
            CleanupDbFile(connectionString);
        }
    }

    /// <summary>生成相同月份内可按主键和业务唯一值核对的记录。</summary>
    private static SplitOptimizationMonth Month(int id, int month, int amount)
        => new() { Id = id, Time = new DateTime(2024, month, 5), Amount = amount, Value = $"v-{id}" };

    /// <summary>固定月份内两条记录恰好填满首桶。</summary>
    private static SplitOptimizationHybrid[] Hybrid(params int[] ids)
        => ids.Select(id => new SplitOptimizationHybrid { Id = id, Time = new DateTime(2024, 1, 5), Value = $"v-{id}" }).ToArray();
}
