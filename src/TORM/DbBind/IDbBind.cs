//------------------------------------------------------------------------------
//  此代码版权声明为全文件覆盖，如有原作者特别声明，会在下方手动补充
//  此代码版权（除特别声明外的代码）归作者本人Diego所有
//  源代码使用协议遵循本仓库的开源协议及附加协议
//  Gitee源代码仓库：https://gitee.com/diego2098/ThingsGateway
//  Github源代码仓库：https://github.com/kimdiego2098/ThingsGateway
//  使用文档：https://runtime.thingsgateway.cn/
//  QQ群：605534569
//------------------------------------------------------------------------------

using TUtility.Json.Extension;
using TUtility.StringExtension;

namespace TORM;

/// <summary>
/// 数据库类型绑定接口，负责CLR类型与数据库类型之间的映射和值转换
/// </summary>
public interface IDbBind
{
    /// <summary>
    /// 是否将枚举类型存储为字符串
    /// </summary>
    bool EnumAsString { get; set; }

    /// <summary>
    /// 获取CLR类型对应的数据库类型名称
    /// </summary>
    string GetDbTypeName(Type clrType);

    /// <summary>
    /// 解析列数据类型字符串，支持逗号分隔的多数据库类型配置
    /// <para>格式示例：nvarchar(50),varchar(50),TEXT - 从中匹配当前数据库支持的类型</para>
    /// </summary>
    /// <param name="columnDataType">列数据类型字符串</param>
    /// <returns>匹配的数据库类型字符串</returns>
    string ResolveColumnDataType(string columnDataType);

    /// <summary>
    /// 获取JSON列使用的数据库类型名称
    /// </summary>
    string GetJsonDbTypeName() => "TEXT";

    /// <summary>
    /// 获取数据库类型名称对应的CLR类型
    /// </summary>
    Type GetClrType(string dbTypeName);

    /// <summary>
    /// 应用字符串长度到数据库类型名称
    /// <para>不同数据库对字符串长度的处理方式不同：</para>
    /// <para>- MySQL: longtext 不支持长度，需改用 varchar(n)</para>
    /// <para>- PostgreSQL: text 不支持长度，需改用 varchar(n)</para>
    /// <para>- SQL Server: nvarchar(max) 不支持索引，需改用 nvarchar(n)</para>
    /// </summary>
    /// <param name="dbTypeName">原始数据库类型名称</param>
    /// <param name="length">字符串长度</param>
    /// <returns>处理后的数据库类型名称</returns>
    string ApplyStringLength(string dbTypeName, int length);

    /// <summary>
    /// 将CLR值转换为数据库参数可接受的值
    /// </summary>
    object ConvertParameterValue(object? value, Type propertyType);

    /// <summary>
    /// 将数据库读取的值转换为CLR类型的值
    /// </summary>
    object? ConvertToClrValue(object? value, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] Type targetType);

    /// <summary>
    /// 将JSON列的CLR值序列化为数据库可接受的值
    /// </summary>
    object SerializeJsonValue(object? value)
    {
        if (value == null || value == DBNull.Value)
            return DBNull.Value;
        return value.ToSystemTextJsonString(false);
    }

    /// <summary>
    /// 将数据库读取的JSON列值反序列化为CLR类型
    /// </summary>
    object? DeserializeJsonValue(object? value, Type targetType)
    {
        if (value == null || value == DBNull.Value)
            return null;

        if (value is string jsonStr)
            if (!jsonStr.IsNullOrWhiteSpace())
                return jsonStr.FromSystemTextJsonString(targetType);
            else
                return null;
        return value;
    }

    /// <summary>
    /// 将值格式化为SQL字符串中的字面值
    /// <para>不同数据库对某些类型的字面值格式要求不同，例如PostgreSQL要求boolean使用TRUE/FALSE而非1/0</para>
    /// </summary>
    /// <param name="value">要格式化的值</param>
    /// <returns>格式化后的SQL字面值字符串</returns>
    string FormatSqlValue(object? value);
}
