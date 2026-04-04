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
using TDengine.Driver;
using TDengine.Driver.Client;

namespace TDengineAdo
{
    /// <summary>
    /// TDengine数据库连接实现
    /// </summary>
    public class TDengineConnection : DbConnection
    {
        /// <summary>
        /// TDengine客户端实例
        /// </summary>
        internal ITDengineClient connection;

        /// <summary>
        /// 连接字符串构建器
        /// </summary>
        private readonly ConnectionStringBuilder connectionStringBuilder;

        /// <summary>
        /// 构造函数
        /// </summary>
        /// <param name="connectionString">连接字符串</param>
        public TDengineConnection(string connectionString)
        {
            connectionStringBuilder = new ConnectionStringBuilder(connectionString);
            this.connection = DbDriver.Open(connectionStringBuilder);
        }

        /// <summary>
        /// 连接字符串
        /// </summary>
        public override string ConnectionString
        {
            get
            {
                return connectionStringBuilder.ConnectionString;
            }
#pragma warning disable CS8765 // 参数类型的为 Null 性与重写成员不匹配(可能是由于为 Null 性特性)。
            set => throw new NotSupportedException();
#pragma warning restore CS8765 // 参数类型的为 Null 性与重写成员不匹配(可能是由于为 Null 性特性)。
        }

        /// <summary>
        /// 数据库名称
        /// </summary>
        public override string Database => connectionStringBuilder.Database;

        /// <summary>
        /// 数据源
        /// </summary>
        public override string DataSource => connectionStringBuilder.Host;

        /// <summary>
        /// 服务器版本
        /// </summary>
        public override string ServerVersion
        {
            get
            {
                try
                {
                    using (var rows = connection.Query("select server_version();"))
                    {
                        return rows.Read() ? rows.GetString(0) : string.Empty;
                    }
                }
                catch
                {
                    return string.Empty;
                }
            }
        }

        /// <summary>
        /// 连接状态
        /// </summary>
        public override ConnectionState State
        {

            get
            {
                if (_state != ConnectionState.Open) return _state;
                var client = connection;
                if (client != null && !client.ConnectionAvailable())
                {
                    SetState(ConnectionState.Broken);
                }

                return _state;
            }
        }

        private ConnectionState _state;

        /// <summary>
        /// 设置连接状态
        /// </summary>
        /// <param name="value">连接状态</param>
        private void SetState(ConnectionState value)
        {
            var originalState = _state;
            if (originalState == value) return;
            _state = value;
            OnStateChange(new StateChangeEventArgs(originalState, value));
        }


        /// <summary>
        /// 开始事务
        /// </summary>
        /// <param name="isolationLevel">隔离级别</param>
        /// <returns>数据库事务</returns>
        protected override DbTransaction BeginDbTransaction(IsolationLevel isolationLevel)
        {
            throw new NotSupportedException(nameof(BeginDbTransaction));
        }

        /// <summary>
        /// 关闭连接
        /// </summary>
        public override void Close()
        {
            if (connection != null)
            {
                connection.Dispose();
                connection = null;
            }
            SetState(ConnectionState.Closed);
        }

        /// <summary>
        /// 打开连接
        /// </summary>
        public override void Open()
        {
            if (this.connection == null)
                this.connection = DbDriver.Open(connectionStringBuilder);
            if (string.IsNullOrEmpty(this.Database))
                return;
            this.connection.Exec("use " + this.Database);
            SetState(ConnectionState.Open);
        }

        /// <summary>
        /// 创建数据库命令
        /// </summary>
        /// <returns>数据库命令</returns>
        protected override DbCommand CreateDbCommand()
        {
            return new TDengineCommand(this);
        }

        /// <summary>
        /// 创建数据库命令
        /// </summary>
        /// <param name="commandText">命令文本</param>
        /// <returns>数据库命令</returns>
        protected DbCommand CreateDbCommand(string commandText)
        {
            return new TDengineCommand(commandText, this);
        }

        /// <summary>
        /// 释放资源
        /// </summary>
        /// <param name="disposing">是否释放托管资源</param>
        protected override void Dispose(bool disposing)
        {
            connection?.Dispose();
        }

        /// <summary>
        /// 更改当前数据库
        /// </summary>
        /// <param name="databaseName">数据库名称</param>
        public override void ChangeDatabase(string databaseName) => connectionStringBuilder.Database = databaseName;
    }
}