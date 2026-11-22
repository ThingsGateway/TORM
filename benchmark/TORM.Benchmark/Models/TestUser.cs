using SqlSugar;

using System.Text.Json.Serialization;

using TORM;

namespace TGateway.Benchmark;

/// <summary>各 ORM 使用同一实体和列名，覆盖标量、日期、空值及枚举读写。</summary>
[OrmTable(TableName = "test_user")]
[SugarTable("test_user")]
[FreeSql.DataAnnotations.Table(Name = "test_user")]
public class TestUser
{
    /// <summary>输入预先提供主键，所有 ORM 均禁用数据库标识生成和标识回读。</summary>
    [OrmColumn(IsPrimaryKey = true)]
    [SugarColumn(IsPrimaryKey = true)]
    [FreeSql.DataAnnotations.Column(IsPrimary = true)]
    public long Id { get; set; }

    /// <summary>使用不同于属性名的可空列，验证列映射和空值更新。</summary>
    [OrmColumn(ColumnName = "user_name")]
    [SugarColumn(ColumnName = "user_name")]
    [FreeSql.DataAnnotations.Column(Name = "user_name")]
    public string? Name { get; set; }

    /// <summary>整型字段参与每次实体更新，避免仅修改少数列影响对比。</summary>
    [OrmColumn]
    [SugarColumn]
    [FreeSql.DataAnnotations.Column]
    public int Age { get; set; }

    /// <summary>浮点字段验证参数绑定和无参数 SQL 的数值精度。</summary>
    [OrmColumn]
    [SugarColumn]
    [FreeSql.DataAnnotations.Column]
    public double Score { get; set; }

    /// <summary>布尔字段作为查询过滤条件，同时验证更新后的状态。</summary>
    [OrmColumn]
    [SugarColumn]
    [FreeSql.DataAnnotations.Column]
    public bool IsActive { get; set; }

    /// <summary>确定性时间值用于验证各提供程序的日期存储和物化。</summary>
    [OrmColumn]
    [SugarColumn]
    [FreeSql.DataAnnotations.Column]
    public DateTime CreateTime { get; set; }

    /// <summary>可空数值在原始集和修改集之间切换，检测忽略空值更新的错误。</summary>
    [OrmColumn(IsNullable = NullableState.Nullable)]
    [SugarColumn(IsNullable = true)]
    [FreeSql.DataAnnotations.Column(IsNullable = true)]
    public int? NullableAge { get; set; }

    /// <summary>数据库按整数存储枚举，保证各 ORM 处理相同列类型。</summary>
    [OrmColumn]
    [SugarColumn]
    [FreeSql.DataAnnotations.Column(MapType = typeof(int))]
    public TestStatus Status { get; set; }
}

/// <summary>基准记录状态；数据库使用整数，JSON 契约使用枚举名称。</summary>
[JsonConverter(typeof(JsonStringEnumConverter<TestStatus>))]
public enum TestStatus
{
    /// <summary>用于过滤和状态切换的有效记录。</summary>
    Active = 0,
    /// <summary>参与状态更新的停用记录。</summary>
    Inactive = 1,
    /// <summary>参与枚举往返验证的删除标记。</summary>
    Deleted = 2
}
