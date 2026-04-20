using System.Data.Common;

namespace TDengine.Data.Client
{
    /// <summary>
    /// 表示 TDengine 数据库提供程序工厂。
    /// </summary>
    public class TDengineFactory : DbProviderFactory
    {
        /// <summary>
        /// 创建一个新的 <see cref="TDengineCommand"/> 实例。
        /// </summary>
        /// <returns>一个新的 <see cref="TDengineCommand"/> 对象。</returns>
        public override DbCommand CreateCommand()
        {
            return new TDengineCommand();
        }

        /// <summary>
        /// 创建一个新的 <see cref="TDengineConnection"/> 实例。
        /// </summary>
        /// <returns>一个新的 <see cref="TDengineConnection"/> 对象。</returns>
        public override DbConnection CreateConnection()
        {
            return new TDengineConnection(string.Empty);
        }

        /// <summary>
        /// 创建一个新的 <see cref="TDengineConnectionStringBuilder"/> 实例。
        /// </summary>
        /// <returns>一个新的 <see cref="TDengineConnectionStringBuilder"/> 对象。</returns>
        public override DbConnectionStringBuilder CreateConnectionStringBuilder()
        {
            return new TDengineConnectionStringBuilder(string.Empty);
        }

        /// <summary>
        /// 创建一个新的 <see cref="TDengineParameter"/> 实例。
        /// </summary>
        /// <returns>一个新的 <see cref="TDengineParameter"/> 对象。</returns>
        public override DbParameter CreateParameter()
        {
            return new TDengineParameter();
        }
    }
}