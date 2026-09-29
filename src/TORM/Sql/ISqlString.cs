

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