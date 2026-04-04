//------------------------------------------------------------------------------
//  此代码版权声明为全文件覆盖，如有原作者特别声明，会在下方手动补充
//  此代码版权（除特别声明外的代码）归作者本人Diego所有
//  源代码使用协议遵循本仓库的开源协议及附加协议
//  Gitee源代码仓库：https://gitee.com/diego2098/ThingsGateway
//  Github源代码仓库：https://github.com/kimdiego2098/ThingsGateway
//  使用文档：https://thingsgateway.cn/
//  QQ群：605534569
//------------------------------------------------------------------------------

using System.Data;
using System.Data.Common;
using System.Text.RegularExpressions;

namespace TDengineAdo
{
    /// <summary>
    /// TDengine数据库命令实现
    /// </summary>
    public class TDengineCommand : DbCommand
    {
        private TDengineConnection _connection;

        /// <summary>
        /// 构造函数
        /// </summary>
        /// <param name="connection">数据库连接</param>
        public TDengineCommand(TDengineConnection connection)
        {
            this.Connection = connection;
        }

        /// <summary>
        /// 构造函数
        /// </summary>
        /// <param name="commandText">命令文本</param>
        /// <param name="connection">数据库连接</param>
        public TDengineCommand(string commandText, TDengineConnection connection)
        {
            this.CommandText = commandText;
            this.Connection = connection;
        }

        /// <summary>
        /// 命令文本
        /// </summary>
#pragma warning disable CS8765 // 参数类型的为 Null 性与重写成员不匹配(可能是由于为 Null 性特性)。
        public override string CommandText { get; set; }
#pragma warning restore CS8765 // 参数类型的为 Null 性与重写成员不匹配(可能是由于为 Null 性特性)。

        /// <summary>
        /// 命令超时时间
        /// </summary>
        public override int CommandTimeout { get; set; }

        /// <summary>
        /// 命令类型
        /// </summary>
        public override CommandType CommandType
        {
            get => CommandType.Text;
            set
            {
                if (value != CommandType.Text)
                {
                    throw new ArgumentException($"Invalid CommandType{value}");
                }
            }
        }

        /// <summary>
        /// 设计时可见性
        /// </summary>
        public override bool DesignTimeVisible { get; set; }

        /// <summary>
        /// 更新行源
        /// </summary>
        public override UpdateRowSource UpdatedRowSource { get; set; }

        /// <summary>
        /// 数据库连接
        /// </summary>
        protected override DbConnection? DbConnection
        {
            get => _connection;
            set => _connection = value as TDengineConnection ??
                                 throw new ArgumentException(
                                     $"The specified connection is not of type {nameof(TDengineConnection)}.");
        }

        private TDengineParameterCollection _DbParameterCollection;

        /// <summary>
        /// 参数集合
        /// </summary>
        protected override DbParameterCollection DbParameterCollection
        {
            get
            {
                if (_DbParameterCollection == null)
                {
                    _DbParameterCollection = new TDengineParameterCollection();
                }
                return _DbParameterCollection;
            }
        }

        /// <summary>
        /// 数据库事务
        /// </summary>
        protected override DbTransaction? DbTransaction { get; set; }

        /// <summary>
        /// 取消命令执行
        /// </summary>
        public override void Cancel()
        {
        }

        /// <summary>
        /// 执行非查询命令
        /// </summary>
        /// <returns>影响的行数</returns>
        public override int ExecuteNonQuery()
        {
            if (CommandText == null)
            {
                throw new InvalidOperationException($"CallRequiresSetCommandText{nameof(ExecuteNonQuery)}");
            }
            try
            {
                _connection.Open();

                var sql = GetNoParameterSql(CommandText);
                long res = _connection.connection.Exec(sql);

                _connection.Close();
                return res > int.MaxValue ? int.MaxValue : Convert.ToInt32(res);
            }
            catch
            {
                _connection.Close();
                throw;
            }
        }

        /// <summary>
        /// 执行标量查询
        /// </summary>
        /// <returns>查询结果的第一行第一列</returns>
        public override object ExecuteScalar()
        {
            if (CommandText == null)
            {
                throw new InvalidOperationException($"CallRequiresSetCommandText{nameof(ExecuteScalar)}");
            }
            try
            {
                _connection.Open();

                var sql = GetNoParameterSql(CommandText);

                var res = _connection.connection.Query(sql);
                using (res)
                {
                    res.Read();

                    _connection.Close();
                    return res.GetValue(0);
                }
            }
            catch
            {
                _connection.Close();
                throw;
            }
        }


        /// <summary>
        /// 准备命令
        /// </summary>
        public override void Prepare()
        {
            if (_connection?.State != ConnectionState.Open)
            {
                throw new InvalidOperationException($"CallRequiresOpenConnection{nameof(Prepare)}");
            }

            if (string.IsNullOrEmpty(CommandText))
            {
                throw new InvalidOperationException($"CallRequiresSetCommandText{nameof(Prepare)}");
            }
        }

        /// <summary>
        /// 释放资源
        /// </summary>
        /// <param name="disposing">是否释放托管资源</param>
        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
        }

        /// <summary>
        /// 创建参数
        /// </summary>
        /// <returns>数据库参数</returns>
        protected override DbParameter CreateDbParameter() => new TDengineParameter();


        /// <summary>
        /// 执行数据读取器
        /// </summary>
        /// <param name="behavior">命令行为</param>
        /// <returns>数据读取器</returns>
        protected override DbDataReader ExecuteDbDataReader(CommandBehavior behavior)
        {
            if (string.IsNullOrEmpty(CommandText))
            {
                throw new InvalidOperationException($"CallRequiresSetCommandText{nameof(Prepare)}");
            }
            try
            {
                _connection.Open();

                var sql = GetNoParameterSql(CommandText);

                var res = _connection.connection.Query(sql);
                TDengineDataReader reader = new TDengineDataReader(res);

                _connection.Close();
                return reader;
            }
            catch
            {
                _connection.Close();
                throw;
            }
        }

        #region Helper 

        /// <summary>
        /// 获取无参数SQL，将参数替换为实际值
        /// </summary>
        /// <param name="sql">原始SQL</param>
        /// <returns>替换参数后的SQL</returns>
        string GetNoParameterSql(string sql)
        {
            foreach (TDengineParameter item in this.Parameters.Cast<TDengineParameter>().OrderByDescending(it => it.parameterName.Length))
            {
                if (!item.parameterName.Contains('@'))
                {
                    item.parameterName = "@" + item.parameterName;
                }
                var value = item._value;
                if (item._value == null || item._value == DBNull.Value)
                {
                    sql = Regex.Replace(sql, item.parameterName, "null", RegexOptions.IgnoreCase);
                }
                else if (item._value is DateTime)
                {
                    var dt = (DateTime)item._value;
                    if (item.IsMicrosecond)
                    {
                        sql = Regex.Replace(sql, item.parameterName, Helper.DateTimeToLong16(dt).ObjectToString(), RegexOptions.IgnoreCase);
                    }
                    else if (item.IsNanosecond)
                    {
                        sql = Regex.Replace(sql, item.parameterName, Helper.DateTimeToLong19(dt).ObjectToString(), RegexOptions.IgnoreCase);
                    }
                    else
                    {
                        sql = Regex.Replace(sql, item.parameterName, Helper.ToUnixTimestamp(dt).ObjectToString(), RegexOptions.IgnoreCase);
                    }
                }
                else if (!(item._value is string || item._value is object))
                {
                    sql = Regex.Replace(sql, item.parameterName, $"'{item._value}'", RegexOptions.IgnoreCase);
                }
                else
                {
                    sql = Regex.Replace(sql, item.parameterName, $"'{item._value.ObjectToString().Replace("'", "''")}'", RegexOptions.IgnoreCase);
                }
            }
            return sql;
        }

        #endregion
    }
}