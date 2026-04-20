using TDengine.Driver;

namespace TDengine.Data.Client
{
    /// <inheritdoc/>
    public class TDengineConnectionStringBuilder : ConnectionStringBuilder
    {
        /// <inheritdoc/>
        public TDengineConnectionStringBuilder(string connectionString) : base(connectionString)
        {
        }
    }
}