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
/// 索引排序方式
/// </summary>
public enum OrderByType
{
    /// <summary>
    /// 升序
    /// </summary>
    Asc,

    /// <summary>
    /// 降序
    /// </summary>
    Desc
}

/// <summary>
/// 索引特性，用于标记实体类上的数据库索引
/// <para>
/// 使用示例：
/// <code>
/// // 单列索引
/// [OrmIndex("IX_Name", nameof(Name), OrderByType.Asc)]
/// 
/// // 单列唯一索引
/// [OrmIndex("IX_Code_Unique", nameof(Code), OrderByType.Asc, true)]
/// 
/// // 多列索引
/// [OrmIndex("IX_Name_Age", nameof(Name), OrderByType.Asc, nameof(Age), OrderByType.Desc)]
/// 
/// // 多列唯一索引
/// [OrmIndex("IX_Name_Code_Unique", nameof(Name), OrderByType.Asc, nameof(Code), OrderByType.Desc, true)]
/// </code>
/// </para>
/// </summary>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = true)]
public sealed class OrmIndexAttribute : Attribute
{
    /// <summary>
    /// 索引名称
    /// </summary>
    public string Name { get; set; }

    /// <summary>
    /// 索引包含的列名列表
    /// </summary>
    public string[] Columns { get; set; }

    /// <summary>
    /// 索引排序方式列表，与Columns一一对应
    /// </summary>
    public OrderByType[] OrderByTypes { get; set; }

    /// <summary>
    /// 是否为唯一索引
    /// </summary>
    public bool IsUnique { get; set; }

    /// <summary>
    /// 创建单列索引
    /// </summary>
    /// <param name="name">索引名称</param>
    /// <param name="column1">列名</param>
    /// <param name="orderBy1">排序方式</param>
    public OrmIndexAttribute(string name, string column1, OrderByType orderBy1)
    {
        Name = name;
        Columns = [column1];
        OrderByTypes = [orderBy1];
        IsUnique = false;
    }

    /// <summary>
    /// 创建单列索引
    /// </summary>
    /// <param name="name">索引名称</param>
    /// <param name="column1">列名</param>
    /// <param name="orderBy1">排序方式</param>
    /// <param name="isUnique">是否唯一索引</param>
    public OrmIndexAttribute(string name, string column1, OrderByType orderBy1, bool isUnique)
    {
        Name = name;
        Columns = [column1];
        OrderByTypes = [orderBy1];
        IsUnique = isUnique;
    }

    /// <summary>
    /// 创建两列索引
    /// </summary>
    /// <param name="name">索引名称</param>
    /// <param name="column1">第一列名</param>
    /// <param name="orderBy1">第一列排序方式</param>
    /// <param name="column2">第二列名</param>
    /// <param name="orderBy2">第二列排序方式</param>
    public OrmIndexAttribute(string name, string column1, OrderByType orderBy1, string column2, OrderByType orderBy2)
    {
        Name = name;
        Columns = [column1, column2];
        OrderByTypes = [orderBy1, orderBy2];
        IsUnique = false;
    }

    /// <summary>
    /// 创建两列索引
    /// </summary>
    /// <param name="name">索引名称</param>
    /// <param name="column1">第一列名</param>
    /// <param name="orderBy1">第一列排序方式</param>
    /// <param name="column2">第二列名</param>
    /// <param name="orderBy2">第二列排序方式</param>
    /// <param name="isUnique">是否唯一索引</param>
    public OrmIndexAttribute(string name, string column1, OrderByType orderBy1, string column2, OrderByType orderBy2, bool isUnique)
    {
        Name = name;
        Columns = [column1, column2];
        OrderByTypes = [orderBy1, orderBy2];
        IsUnique = isUnique;
    }

    /// <summary>
    /// 创建三列索引
    /// </summary>
    /// <param name="name">索引名称</param>
    /// <param name="column1">第一列名</param>
    /// <param name="orderBy1">第一列排序方式</param>
    /// <param name="column2">第二列名</param>
    /// <param name="orderBy2">第二列排序方式</param>
    /// <param name="column3">第三列名</param>
    /// <param name="orderBy3">第三列排序方式</param>
    public OrmIndexAttribute(string name, string column1, OrderByType orderBy1, string column2, OrderByType orderBy2, string column3, OrderByType orderBy3)
    {
        Name = name;
        Columns = [column1, column2, column3];
        OrderByTypes = [orderBy1, orderBy2, orderBy3];
        IsUnique = false;
    }

    /// <summary>
    /// 创建三列索引
    /// </summary>
    /// <param name="name">索引名称</param>
    /// <param name="column1">第一列名</param>
    /// <param name="orderBy1">第一列排序方式</param>
    /// <param name="column2">第二列名</param>
    /// <param name="orderBy2">第二列排序方式</param>
    /// <param name="column3">第三列名</param>
    /// <param name="orderBy3">第三列排序方式</param>
    /// <param name="isUnique">是否唯一索引</param>
    public OrmIndexAttribute(string name, string column1, OrderByType orderBy1, string column2, OrderByType orderBy2, string column3, OrderByType orderBy3, bool isUnique)
    {
        Name = name;
        Columns = [column1, column2, column3];
        OrderByTypes = [orderBy1, orderBy2, orderBy3];
        IsUnique = isUnique;
    }

    /// <summary>
    /// 创建四列索引
    /// </summary>
    /// <param name="name">索引名称</param>
    /// <param name="column1">第一列名</param>
    /// <param name="orderBy1">第一列排序方式</param>
    /// <param name="column2">第二列名</param>
    /// <param name="orderBy2">第二列排序方式</param>
    /// <param name="column3">第三列名</param>
    /// <param name="orderBy3">第三列排序方式</param>
    /// <param name="column4">第四列名</param>
    /// <param name="orderBy4">第四列排序方式</param>
    public OrmIndexAttribute(string name, string column1, OrderByType orderBy1, string column2, OrderByType orderBy2, string column3, OrderByType orderBy3, string column4, OrderByType orderBy4)
    {
        Name = name;
        Columns = [column1, column2, column3, column4];
        OrderByTypes = [orderBy1, orderBy2, orderBy3, orderBy4];
        IsUnique = false;
    }

    /// <summary>
    /// 创建四列索引
    /// </summary>
    /// <param name="name">索引名称</param>
    /// <param name="column1">第一列名</param>
    /// <param name="orderBy1">第一列排序方式</param>
    /// <param name="column2">第二列名</param>
    /// <param name="orderBy2">第二列排序方式</param>
    /// <param name="column3">第三列名</param>
    /// <param name="orderBy3">第三列排序方式</param>
    /// <param name="column4">第四列名</param>
    /// <param name="orderBy4">第四列排序方式</param>
    /// <param name="isUnique">是否唯一索引</param>
    public OrmIndexAttribute(string name, string column1, OrderByType orderBy1, string column2, OrderByType orderBy2, string column3, OrderByType orderBy3, string column4, OrderByType orderBy4, bool isUnique)
    {
        Name = name;
        Columns = [column1, column2, column3, column4];
        OrderByTypes = [orderBy1, orderBy2, orderBy3, orderBy4];
        IsUnique = isUnique;
    }
}
