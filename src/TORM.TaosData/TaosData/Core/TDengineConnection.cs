using System.Data;
using System.Data.Common;

using TDengine.Driver;
using TDengine.Driver.Client;


namespace TDengine.Data.Client
{
    /// <summary>
    /// Represents a connection to a TDengine database. This class is used to establish a connection to the database, execute commands, and manage transactions.
    /// </summary>
    public class TDengineConnection : DbConnection
    {
        private string _connectionString;
        private ConnectionState _state;

        internal ITDengineClient Client;

        /// <summary>
        /// Gets or sets the connection string used to establish a connection to the TDengine database. The connection string contains information such as the server address, port, username, password, and database name.
        /// </summary>
        public TDengineConnectionStringBuilder ConnectionStringBuilder { get; set; }

        /// <summary>
        /// Initializes a new instance of the TDengineConnection class with the specified connection string. The connection string is parsed and stored in the ConnectionStringBuilder property for later use when opening the connection.
        /// </summary>
        /// <param name="connectionString"></param>
        public TDengineConnection(string connectionString)
        {
            ConnectionString = connectionString;
        }
        /// <inheritdoc/>
        protected override DbTransaction BeginDbTransaction(IsolationLevel isolationLevel)
        {
            throw new NotSupportedException();
        }

        /// <inheritdoc/>
        public override void ChangeDatabase(string databaseName)
        {
            if (string.IsNullOrWhiteSpace(databaseName))
                throw new ArgumentException("Database name cannot be null or empty.", nameof(databaseName));
            foreach (var c in databaseName)
            {
                if (!(char.IsLetterOrDigit(c) || c == '_'))
                    throw new ArgumentException($"Database name '{databaseName}' contains invalid characters. Only letters, digits, and underscores are allowed.", nameof(databaseName));
            }
            Client.Exec("use `" + databaseName + "`;");
        }

        /// <inheritdoc/>
        public override void Close()
        {
            if (State == ConnectionState.Closed) return;
            if (Client != null)
            {
                Client.Dispose();
                Client = null;
            }

            SetState(ConnectionState.Closed);
        }

        /// <inheritdoc/>
        protected override DbCommand CreateDbCommand()
        {
            return new TDengineCommand(this);
        }

        private void SetState(ConnectionState value)
        {
            var originalState = _state;
            if (originalState == value) return;
            _state = value;
            OnStateChange(new StateChangeEventArgs(originalState, value));
        }

        /// <inheritdoc/>
        public override void Open()
        {
            if (State == ConnectionState.Open) return;
            Client = DbDriver.Open(ConnectionStringBuilder);
            SetState(ConnectionState.Open);
        }

        /// <inheritdoc/>
        public sealed override string ConnectionString
        {
            get => _connectionString;
            set
            {
                if (State == ConnectionState.Open)
                {
                    throw new InvalidOperationException("Cannot change connection string on an open connection");
                }

                _connectionString = value;
                ConnectionStringBuilder = new TDengineConnectionStringBuilder(value);
            }
        }

        /// <inheritdoc/>
        public override string Database
        {
            get
            {
                if (State != ConnectionState.Open) return ConnectionStringBuilder.Database;
                try
                {
                    using (var rows = Client.Query("select database();"))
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

        /// <inheritdoc/>
        public override ConnectionState State
        {
            get
            {
                if (_state != ConnectionState.Open) return _state;
                var client = Client;
                if (client != null && !client.ConnectionAvailable())
                {
                    SetState(ConnectionState.Broken);
                }

                return _state;
            }
        }

        /// <inheritdoc/>
        public override string DataSource => ConnectionStringBuilder.Host;

        /// <inheritdoc/>
        public override string ServerVersion
        {
            get
            {
                try
                {
                    using (var rows = Client.Query("select server_version();"))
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
    }
}