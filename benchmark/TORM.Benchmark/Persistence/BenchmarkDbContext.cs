using Microsoft.EntityFrameworkCore;

namespace TGateway.Benchmark;

/// <summary>将 EF Core 映射到共享基准表，关闭原生批量写入不需要的自动变更检测。</summary>
public sealed class BenchmarkDbContext : DbContext
{
    /// <summary>上下文由单个基准实例独占，范围增改显式建立实体状态。</summary>
    public BenchmarkDbContext(DbContextOptions<BenchmarkDbContext> options) : base(options)
    {
        ChangeTracker.AutoDetectChangesEnabled = false;
    }

    /// <summary>明确主键非生成、重命名列和枚举整数映射，避免写入时触发标识回读。</summary>
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var user = modelBuilder.Entity<TestUser>();
        user.ToTable("test_user");
        user.HasKey(x => x.Id);
        user.Property(x => x.Id).ValueGeneratedNever();
        user.Property(x => x.Name).HasColumnName("user_name");
        user.Property(x => x.Status).HasConversion<int>();
    }
}
