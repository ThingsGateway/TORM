//------------------------------------------------------------------------------
//  此代码版权声明为全文件覆盖，如有原作者特别声明，会在下方手动补充
//  此代码版权（除特别声明外的代码）归作者本人Diego所有
//  源代码使用协议遵循本仓库的开源协议及附加协议
//  Gitee源代码仓库：https://gitee.com/diego2098/ThingsGateway
//  Github源代码仓库：https://github.com/kimdiego2098/ThingsGateway
//  使用文档：https://runtime.thingsgateway.cn/
//  QQ群：605534569
//------------------------------------------------------------------------------

using System.Data.Common;

namespace TORM
{
    /// <summary>
    /// SQL字符串接口
    /// </summary>
    public interface ISqlString
    {
        /// <summary>
        /// 获取SQL字符串和参数
        /// </summary>
        /// <returns>SQL字符串和参数元组</returns>
        (string Sql, Dictionary<string, object?> Parameters) ToSql();

        /// <summary>
        /// 获取SQL字符串和参数
        /// </summary>
        /// <param name="sql">SQL字符串</param>
        /// <param name="parameters">参数字典</param>
        /// <returns>SQL字符串和DbParameter数组</returns>
        (string Sql, DbParameter[] Parameters) ToSqlString(string sql, Dictionary<string, object?> parameters);

        /// <summary>
        /// 是否使用参数化查询
        /// </summary>
        public bool UseParameterized { get; }
    }

    /// <summary>
    /// 批量SQL字符串接口
    /// </summary>
    public interface IBatchSqlString
    {
        /// <summary>
        /// 获取SQL字符串列表和参数
        /// </summary>
        /// <returns>SQL字符串和参数元组列表</returns>
        List<(string Sql, Dictionary<string, object?> Parameters)> ToSqlList();

        /// <summary>
        /// 获取SQL字符串和参数
        /// </summary>
        /// <param name="sql">SQL字符串</param>
        /// <param name="parameters">参数字典</param>
        /// <returns>SQL字符串和DbParameter数组</returns>
        (string Sql, DbParameter[] Parameters) ToSqlString(string sql, Dictionary<string, object?> parameters);

        /// <summary>
        /// 获取SQL字符串和参数
        /// </summary>
        /// <returns>SQL字符串和参数元组</returns>
        public (string Sql, Dictionary<string, object?> Parameters) ToSql()
        {
            return ToSqlList().FirstOrDefault();
        }

        /// <summary>
        /// 是否使用参数化查询
        /// </summary>
        public bool UseParameterized { get; set; }

        /// <summary>
        /// 设置是否使用参数化查询
        /// </summary>
        /// <param name="use">是否使用参数化查询</param>
        public void SetUseParameterized(bool use = true)
        {
            UseParameterized = use;
        }
    }
}