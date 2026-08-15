using System.Data;
using System.Data.Common;

using TDengine.Driver;

namespace TDengine.Data.Client
{
    /// <summary>
    /// 表示 TDengine 数据库的 SQL 命令对象。
    /// </summary>
    public class TDengineCommand : DbCommand
    {
        private readonly Lazy<TDengineParameterCollection> _parameters =
            new Lazy<TDengineParameterCollection>(() => new TDengineParameterCollection());

        private TDengineConnection _connection;
        private string _commandText;

        /// <summary>
        /// 初始化 <see cref="TDengineCommand"/> 类的新实例。
        /// </summary>
        public TDengineCommand()
        {
        }

        /// <summary>
        /// 使用指定的连接初始化 <see cref="TDengineCommand"/> 类的新实例。
        /// </summary>
        /// <param name="connection">要使用的 TDengine 连接。</param>
        public TDengineCommand(TDengineConnection connection)
        {
            _connection = connection;
        }

        /// <summary>
        /// 尝试取消 <see cref="TDengineCommand"/> 的执行。
        /// </summary>
        /// <exception cref="NotSupportedException">TDengine 不支持取消命令执行。</exception>
        public override void Cancel()
        {
            throw new NotSupportedException();
        }

        /// <summary>
        /// 释放 <see cref="TDengineCommand"/> 使用的资源。
        /// </summary>
        /// <param name="disposing">如果为 true，则释放托管和非托管资源；否则只释放非托管资源。</param>
        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
        }

        /// <summary>
        /// 对连接执行 SQL 语句并返回受影响的行数。
        /// </summary>
        /// <returns>受影响的行数。</returns>
        /// <exception cref="InvalidOperationException">连接未打开或命令文本未设置。</exception>
        public override int ExecuteNonQuery()
        {
            if (_connection?.State != ConnectionState.Open)
            {
                throw new InvalidOperationException($"CallRequiresOpenConnection{nameof(ExecuteNonQuery)}");
            }

            if (_commandText == null)
            {
                throw new InvalidOperationException($"CallRequiresSetCommandText{nameof(ExecuteNonQuery)}");
            }

            int result;
            using (var rows = Query())
            {
                result = rows.AffectRows;
            }

            return result;
        }

        /// <summary>
        /// 执行查询，并返回结果集中第一行的第一列。
        /// </summary>
        /// <returns>结果集中第一行的第一列；如果结果集为空，则为 null。</returns>
        /// <exception cref="InvalidOperationException">连接未打开或命令文本未设置。</exception>
        public override object ExecuteScalar()
        {
            if (_connection?.State != ConnectionState.Open)
            {
                throw new InvalidOperationException($"CallRequiresOpenConnection{nameof(ExecuteScalar)}");
            }

            if (_commandText == null)
            {
                throw new InvalidOperationException($"CallRequiresSetCommandText{nameof(ExecuteScalar)}");
            }

            object result;
            using (var rows = Query())
            {
                result = rows.Read() ? rows.GetValue(0) : null;
            }

            return result;
        }

        /// <summary>
        /// 在数据源上创建命令的准备版本。
        /// </summary>
        /// <exception cref="InvalidOperationException">连接未打开或命令文本未设置。</exception>
        public override void Prepare()
        {
            if (_connection?.State != ConnectionState.Open)
            {
                throw new InvalidOperationException($"CallRequiresOpenConnection{nameof(Prepare)}");
            }

            if (string.IsNullOrEmpty(_commandText))
            {
                throw new InvalidOperationException($"CallRequiresSetCommandText{nameof(Prepare)}");
            }
        }

        /// <summary>
        /// 获取或设置要对数据源执行的 SQL 语句。
        /// </summary>
        public override string CommandText
        {
            get => _commandText;
            set
            {
                _commandText = value;
            }
        }

        /// <summary>
        /// 获取或设置命令执行的超时时间（以秒为单位）。
        /// </summary>
        public override int CommandTimeout { get; set; }

        /// <summary>
        /// 获取或设置命令类型。TDengine 仅支持 <see cref="CommandType.Text"/>。
        /// </summary>
        /// <exception cref="ArgumentException">当设置非 <see cref="CommandType.Text"/> 的值时抛出。</exception>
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
        /// 获取或设置命令结果如何应用于 <see cref="DataRow"/>。
        /// </summary>
        public override UpdateRowSource UpdatedRowSource { get; set; }

        /// <summary>
        /// 获取或设置此命令使用的 <see cref="TDengineConnection"/>。
        /// </summary>
        protected override DbConnection DbConnection
        {
            get => _connection;
            set => _connection = value as TDengineConnection ??
                                 throw new ArgumentException(
                                     $"The specified connection is not of type {nameof(TDengineConnection)}.");
        }

        /// <summary>
        /// 获取 <see cref="TDengineParameterCollection"/> 参数集合。
        /// </summary>
        protected override DbParameterCollection DbParameterCollection => _parameters.Value;

        /// <summary>
        /// 获取或设置命令所在的事务。
        /// </summary>
        protected override DbTransaction DbTransaction { get; set; }

        /// <summary>
        /// 获取或设置一个值，指示命令对象是否应在设计时显示。
        /// </summary>
        public override bool DesignTimeVisible { get; set; }

        /// <summary>
        /// 创建一个新的 <see cref="TDengineParameter"/> 实例。
        /// </summary>
        /// <returns>一个新的 <see cref="TDengineParameter"/> 对象。</returns>
        protected override DbParameter CreateDbParameter() => new TDengineParameter();

        /// <summary>
        /// 执行命令并返回 <see cref="DbDataReader"/>。
        /// </summary>
        /// <param name="behavior">命令行为的描述。</param>
        /// <returns>一个 <see cref="TDengineDataReader"/> 对象。</returns>
        protected override DbDataReader ExecuteDbDataReader(CommandBehavior behavior)
        {
            var rows = Query();
            return new TDengineDataReader(rows);
        }

        /// <summary>
        /// 获取 <see cref="TDengineParameterCollection"/> 参数集合。
        /// </summary>
        public new virtual TDengineParameterCollection Parameters => _parameters.Value;

        private IRows Query()
        {
            return _connection.Client.Query(_commandText);
        }

    }
}