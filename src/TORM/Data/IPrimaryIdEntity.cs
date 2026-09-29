


namespace TORM;

/// <summary>
/// 主键id基类
/// </summary>
public interface IPrimaryIdEntity
{
    /// <summary>
    /// 主键Id
    /// </summary>
    long Id { get; set; }
}
/// <summary>
/// 主键id基类
/// </summary>
public class PrimaryIdEntity : IPrimaryIdEntity
{
    /// <summary>
    /// 主键Id
    /// </summary>
    [OrmColumn(IsPrimaryKey = true)]
    public long Id { get; set; }
}
/// <summary>
/// 主键id基类
/// </summary>
public class PrimaryIdSortEntity : IPrimaryIdEntity
{
    /// <summary>
    /// 主键Id
    /// </summary>
    [OrmColumn(IsPrimaryKey = true)]
    public long Id { get; set; }
    /// <summary>
    /// 排序码
    /// </summary>
    public int SortCode { get; set; }
}
/// <summary>
/// 排序码接口
/// </summary>
public interface ISortCodeEntity
{
    /// <summary>
    /// 排序码
    /// </summary>
    public int SortCode { get; set; }
}

