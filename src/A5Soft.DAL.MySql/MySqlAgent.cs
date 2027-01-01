using A5Soft.DAL.Core;
using A5Soft.DAL.Core.MicroOrm;
using MySqlConnector;
using System;
using System.Collections.Generic;
using System.Data;
using System.Data.Common;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

namespace A5Soft.DAL.MySql
{
    /// <summary>
    /// Represents an abstraction over the native MySql data access and schema methods.
    /// </summary>
    /// <remarks>Connection pool. Every query, open reader and transaction holds a connection, and loading of an object whose
    /// lookups are not cached needs one more while its own is busy. If all the connections are held by callers that wait
    /// for another one, they fail with "All pooled connections are in use" when the connection timeout ends. Therefore
    /// Maximum Pool Size of the connection string (100 by default) should be at least the largest number of objects and lists
    /// that are loaded at once (incl. those within transactions) plus the number of lookup lists that are fetched at once,
    /// see <see cref="ILookupResolver"/>. The pools of all the app instances together should be smaller than max_connections of the server (151 by default).</remarks>
    public class MySqlAgent : AdoNetAgentBase
    {
        internal const string ImplementationId = "mysql";
        // ER_LOCK_NOWAIT, the connector does not have a constant for it
        private const int LockNoWaitErrorCode = 3572;

        private string _connectionString;


        /// <summary>
        /// Initializes a new MySqlAgent instance.
        /// </summary>
        /// <param name="baseConnectionString">a connection string to use to connect to
        /// a database (should not include database parameter that is added by the
        /// SqlAgent implementation depending on the database chosen, should include password
        /// (if any), password replacement (if needed) should be handled by the user class)</param>
        /// <param name="databaseName">a name of the database to use (if any)</param>
        /// <param name="sqlDictionary">an implementation of SQL dictionary to use (if any)</param>
        public MySqlAgent(string baseConnectionString, string databaseName, ISqlDictionary sqlDictionary)
            : this(baseConnectionString, databaseName, sqlDictionary, null) { }

        /// <summary>
        /// Initializes a new MySqlAgent instance that reports changes of the health of the server.
        /// </summary>
        /// <param name="baseConnectionString">see the other constructor</param>
        /// <param name="databaseName">a name of the database to use (if any)</param>
        /// <param name="sqlDictionary">an implementation of SQL dictionary to use (if any)</param>
        /// <param name="healthChangeHandler">a method to invoke once when the health of the server drops and
        /// once when it recovers (if any). It is invoked on a thread of the thread pool, outside of any transaction,
        /// i.e. it can use the same agent and does not hold up a query. Its exceptions are ignored.</param>
        public MySqlAgent(string baseConnectionString, string databaseName, ISqlDictionary sqlDictionary,
            Action<HealthCheckResult> healthChangeHandler)
            : base(baseConnectionString, false, databaseName, sqlDictionary, healthChangeHandler) { }

        /// <summary>
        /// Clones a MySqlAgent instance.
        /// </summary>
        /// <param name="agentToClone">a MySqlAgent instance to clone</param>
        private MySqlAgent(MySqlAgent agentToClone) : base(agentToClone) { }

        #region Properties

        /// <summary>
        /// Gets a name of the SQL implementation behind the SqlAgent, i. e. MySql connector.
        /// </summary>
        public override string Name => "MySql connector";

        /// <summary>
        /// Gets an id of the concrete SQL implementation, i.e. mysql.
        /// The id is used to select an appropriate SQL token dictionary.
        /// </summary>
        public override string SqlImplementationId => ImplementationId;

        /// <summary>
        /// Gets a value indicating whether the SQL engine is file based, i.e. false.
        /// </summary>
        public override bool IsFileBased => false;

        /// <summary>
        /// Gets a name of the root user as defined in the SQL implementation behind the SqlAgent, i.e. root.
        /// </summary>
        public override string RootName => "root";

        /// <summary>
        /// Gets a symbol used as a wildcard for the SQL implementation behind the SqlAgent, i.e. %.
        /// </summary>
        public override string Wildcart => "%";

        #endregion

        #region AdoNetAgentBase Implementation

        /// <inheritdoc />
        public override string ParameterPrefix => "?";

        /// <inheritdoc />
        public override string QuoteName(string name) => $"`{name.ToConventional(this)}`";

        /// <inheritdoc />
        protected override async Task<DbConnection> OpenConnectionAsync(CancellationToken cancellationToken = default)
        {
            _connectionString ??= CurrentDatabase.Trim().Length < 1 ? BaseConnectionString
                : new MySqlConnectionStringBuilder(BaseConnectionString) { Database = CurrentDatabase.Trim() }
                    .ConnectionString;

            var result = new MySqlConnection(_connectionString);
            try
            {
                await result.OpenAsync(cancellationToken).ConfigureAwait(false);
                return result;
            }
            catch (Exception ex)
            {
                await CloseAsync(result).ConfigureAwait(false);
                if (ex is MySqlException) throw ToSqlException(ex, string.Empty);
                throw;
            }
        }

        /// <inheritdoc />
        protected override async Task<long> ExecuteInsertCommandAsync(DbCommand command)
        {
            await command.ExecuteNonQueryAsync().ConfigureAwait(false);
            return ((MySqlCommand)command).LastInsertedId;
        }

        /// <inheritdoc />
        protected override SqlException ToSqlException(Exception exception, string statement)
        {
            var ex = exception as MySqlException;

            // the connector does not convert some of these; otherwise they are the inner exceptions without an error code
            if (IsConnectionLost(exception) || (ex?.ErrorCode == MySqlErrorCode.None && IsConnectionLost(ex.InnerException))
                || ex?.ErrorCode == MySqlErrorCode.ServerShutdown || ex?.ErrorCode == MySqlErrorCode.ClientInteractionTimeout)
                return new SqlTransientException($"The connection to the MySql server is lost. {exception.Message}",
                    ex?.Number ?? 0, statement, exception, SqlErrorKind.ConnectionLost, TimeSpan.FromSeconds(10));

            if (null == ex) return null;

            var message = $"MySql server returned an exception: Code={ex.ErrorCode};"
                + $" Number={ex.Number}; SqlState={ex.SqlState}; Message='{ex.Message}'{Environment.NewLine}"
                + $"SQL statement/query that caused the exception:{Environment.NewLine}{statement}";

            switch (ex.ErrorCode)
            {
                case MySqlErrorCode.DuplicateKeyEntry:
                case MySqlErrorCode.DuplicateEntryWithKeyName:
                    return new SqlException(message, ex.Number, statement, ex, SqlErrorKind.DuplicateKey);
                case MySqlErrorCode.NoReferencedRow:
                case MySqlErrorCode.NoReferencedRow2:
                case MySqlErrorCode.RowIsReferenced:
                case MySqlErrorCode.RowIsReferenced2:
                    return new SqlException(message, ex.Number, statement, ex, SqlErrorKind.ForeignKey);
                case MySqlErrorCode.CommandTimeoutExpired:
                case MySqlErrorCode.QueryTimeout:   // the limit of the server, i.e. max_execution_time
                    return new SqlException(message, ex.Number, statement, ex, SqlErrorKind.Timeout);
                case MySqlErrorCode.LockDeadlock:
                    return new SqlTransientException(message, ex.Number, statement, ex,
                        SqlErrorKind.Deadlock, TimeSpan.FromMilliseconds(1000));
                case MySqlErrorCode.LockWaitTimeout:
                case (MySqlErrorCode)LockNoWaitErrorCode:
                    return new SqlTransientException(message, ex.Number, statement, ex,
                        SqlErrorKind.Locked, TimeSpan.FromSeconds(10));
                case MySqlErrorCode.ConnectionCountError:
                case MySqlErrorCode.TooManyUserConnections:
                // the limit of the account; the same code is used for its other limits, e.g. of queries per hour
                case MySqlErrorCode.UserLimitReached when ex.Message.Contains("connections"):
                    return new SqlTransientException(message, ex.Number, statement, ex,
                        SqlErrorKind.ConnectionFailed, TimeSpan.FromSeconds(30));
                case MySqlErrorCode.AccessDenied:
                case MySqlErrorCode.DatabaseAccessDenied:
                    return new SqlAuthenticationException($"Access denied. {ex.Message}", ex.Number, statement, ex);
                case MySqlErrorCode.UnableToConnectToHost:
                    return new SqlTransientException("Unable to connect to the MySql server. Server is down, host address"
                        + " is invalid, connection is blocked by a firewall or all the connections of the pool are in use."
                        + $" {ex.Message}", ex.Number, statement, ex, SqlErrorKind.ConnectionFailed, TimeSpan.FromSeconds(30));
                default:
                    return new SqlException(message, ex.Number, statement, ex);
            }
        }

        private static bool IsConnectionLost(Exception exception) => exception is IOException
            || exception is SocketException || exception is MySqlProtocolException;

        /// <inheritdoc />
        protected override bool IsTransactionAborted(SqlException exception)
            => exception.Kind == SqlErrorKind.Deadlock || exception.Kind == SqlErrorKind.ConnectionLost;

        /// <inheritdoc />
        protected override bool IsServerTrouble(Exception exception)
        {
            switch ((exception as MySqlException)?.ErrorCode)
            {
                case MySqlErrorCode.CommandTimeoutExpired:
                case MySqlErrorCode.QueryTimeout:
                case MySqlErrorCode.LockWaitTimeout:
                case MySqlErrorCode.LockDeadlock:
                case MySqlErrorCode.DiskFull:
                case MySqlErrorCode.ServerShutdown:
                    return true;
                default:
                    return false;   // duplicate key, syntax error, cancelled by the caller etc.
            }
        }

        #endregion

        #region Common ISqlAgent Methods

        /// <inheritdoc cref="ISqlAgent.DatabaseExistsAsync"/>
        public override async Task<bool> DatabaseExistsAsync(CancellationToken cancellationToken = default)
        {
            CheckDatabaseSet();

            // not SHOW DATABASES LIKE, because _ is a wildcard, i.e. my_db would also find my1db
            var table = await GetServerAgent().FetchTableRawAsync(
                "SELECT SCHEMA_NAME FROM INFORMATION_SCHEMA.SCHEMATA WHERE SCHEMA_NAME = ?CD",
                new[] { SqlParam.Create("CD", CurrentDatabase.Trim()) }, cancellationToken)
                .ConfigureAwait(false);

            return table.Rows.Count > 0;
        }

        /// <inheritdoc cref="ISqlAgent.DatabaseEmptyAsync"/>
        public override async Task<bool> DatabaseEmptyAsync(CancellationToken cancellationToken = default)
        {
            CheckDatabaseSet();

            var table = await GetServerAgent().FetchTableRawAsync(
                $"SHOW TABLES FROM `{CurrentDatabase.Trim()}`", null, cancellationToken)
                .ConfigureAwait(false);

            return table.Rows.Count < 1;
        }

        /// <inheritdoc cref="ISqlAgent.FetchDatabasesAsync"/>
        public override async Task<List<string>> FetchDatabasesAsync(string pattern = null,
            CancellationToken cancellationToken = default)
        {
            var table = await GetServerAgent().FetchTableRawAsync(
                "SELECT SCHEMA_NAME FROM INFORMATION_SCHEMA.SCHEMATA WHERE SCHEMA_NAME LIKE ?CD ORDER BY SCHEMA_NAME",
                new[] { SqlParam.Create("CD", string.IsNullOrWhiteSpace(pattern) ? "%" : pattern.Trim()) },
                cancellationToken)
                .ConfigureAwait(false);

            return table.Rows.Select(r => r.GetString(0)).ToList();
        }

        /// <inheritdoc cref="ISqlAgent.GetDefaultSchemaManager"/>
        public override ISchemaManager GetDefaultSchemaManager() => new MySqlSchemaManager(this);

        /// <inheritdoc cref="ISqlAgent.GetDefaultOrmService"/>
        public override IOrmService GetDefaultOrmService(Dictionary<Type, Type> customPocoMaps,
            ILookupResolver lookupResolver)
            => new MySqlOrmService(this, customPocoMaps, lookupResolver);

        /// <inheritdoc cref="ISqlAgent.GetCopy"/>
        public override SqlAgentBase GetCopy() => new MySqlAgent(this);

        /// <summary>
        /// Gets an agent that is connected to the server, but not to the database, e.g. because the database
        /// does not exist yet. It does not take part in a transaction of this agent.
        /// </summary>
        internal MySqlAgent GetServerAgent()
            => new MySqlAgent(BaseConnectionString, string.Empty, null) { QueryTimeOut = QueryTimeOut };

        /// <summary>
        /// Closes the idle connections to the database. Every database has its own pool, which would keep them for minutes.
        /// </summary>
        internal async Task ClearPoolAsync()
        {
            using (var connection = new MySqlConnection(_connectionString))
                await MySqlConnection.ClearPoolAsync(connection)
                    .ConfigureAwait(false);
        }

        /// <summary>
        /// Waits until no other instance of the app upgrades the database, and locks the upgrades until the result is disposed.
        /// </summary>
        internal async Task<IDisposable> LockUpgradesAsync(CancellationToken cancellationToken)
        {
            // the lock belongs to the connection, i.e. it is released even if the app crashes; a connection of the pool
            // would keep it after it is closed
            var result = new MySqlConnection(new MySqlConnectionStringBuilder(BaseConnectionString)
            { Database = CurrentDatabase.Trim(), Pooling = false }.ConnectionString);
            try
            {
                await result.OpenAsync(cancellationToken).ConfigureAwait(false);
                // waits for a day, because a change of a large table could take hours
                using (var command = new MySqlCommand("DO GET_LOCK(SHA1(CONCAT('upgrade ', DATABASE())), 86400)", result)
                { CommandTimeout = 0 })
                    await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
                return result;
            }
            catch (Exception ex)
            {
                await CloseAsync(result).ConfigureAwait(false);
                if (ex is MySqlException) throw ToSqlException(ex, "GET_LOCK");
                throw;
            }
        }

        private void CheckDatabaseSet()
        {
            if (string.IsNullOrWhiteSpace(CurrentDatabase)) throw new InvalidOperationException(
                "The Sql agent has no database specified.");
        }

        #endregion

        #region Health Check

        /// <inheritdoc cref="ISqlAgent.GetServerHealthAsync"/>
        public override async Task<HealthCheckResult> GetServerHealthAsync()
        {
            try
            {
                // without GLOBAL some of the values are only those of the current connection
                var status = await FetchTableRawAsync("SHOW GLOBAL STATUS", null).ConfigureAwait(false);
                var variables = await FetchTableRawAsync("SHOW GLOBAL VARIABLES", null).ConfigureAwait(false);

                var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (var row in status.Rows.Concat(variables.Rows))
                    values[row.GetString(0)] = row.GetStringOrDefault(1);

                return GetHealth(values);
            }
            catch (Exception ex)
            {
                return new HealthCheckResult(ex);
            }
        }

        private static HealthCheckResult GetHealth(Dictionary<string, string> values)
        {
            var isPoorPerformance = false;
            var details = new List<string> { $"MySql server v. {values.GetValueOrDefault("version", "unknown")}" };

            // null if the server does not have such a value; so is the result of a calculation with it
            decimal? Get(string name) => decimal.TryParse(values.GetValueOrDefault(name), NumberStyles.Number,
                CultureInfo.InvariantCulture, out var result) ? result : (decimal?)null;

            decimal? Percent(decimal? part, decimal? total) => total > 0 ? 100 * part / total : null;

            void Add(string name, decimal? value, string unit, bool isPoor, string criteria, params string[] sources)
            {
                var state = null == value ? "Unknown" : isPoor ? "Poor" : "Ok";
                var result = null == value ? "insufficient info" : FormattableString.Invariant($"{value:0.##} {unit}");
                details.Add($"{state}. {name} = {result} (ok criteria {criteria}; "
                    + $"{string.Join(", ", sources.Select(s => $"{s} = {values.GetValueOrDefault(s, "unknown")}"))})");
                if (isPoor) isPoorPerformance = true;
            }

            var value = 100 - Percent(Get("Threads_created"), Get("Connections"));
            Add("Thread Cache Hit Rate", value, "%", value < 50, ">=50", "Threads_created", "Connections");

            value = Percent(Get("Threads_cached"), Get("Threads_created"));
            Add("Thread Cache Ratio", value, "%", value <= 10, ">10", "Threads_cached", "Threads_created");

            value = 100 - Percent(Get("Innodb_buffer_pool_reads"), Get("Innodb_buffer_pool_read_requests"));
            Add("InnoDB Cache Hit Rate", value, "%", value < 90, ">=90",
                "Innodb_buffer_pool_reads", "Innodb_buffer_pool_read_requests");

            // the time it takes to fill the log; a log that is too large does not make the server slow
            value = Get("Innodb_os_log_written") > 0
                ? Get("Uptime") / 60 * Get("innodb_redo_log_capacity") / Get("Innodb_os_log_written") : null;
            Add("InnoDB Log File Size", value, "min.", value < 45, ">=45",
                "Uptime", "innodb_redo_log_capacity", "Innodb_os_log_written");

            value = Percent(Get("Table_open_cache_hits"), Get("Table_open_cache_hits") + Get("Table_open_cache_misses"));
            Add("Table Cache Hit Rate", value, "%", value < 90, ">=90", "Table_open_cache_hits", "Table_open_cache_misses");

            value = Percent(Get("Max_used_connections"), Get("max_connections"));
            Add("Database Connection Utilization", value, "%", value >= 75, "<75", "Max_used_connections", "max_connections");

            value = Percent(Get("Sort_merge_passes"), Get("Sort_scan") + Get("Sort_range"));
            Add("Sort Merge Passes Ratio", value, "%", value > 10, "<=10", "Sort_merge_passes", "Sort_scan", "Sort_range");

            value = Percent(Get("Created_tmp_disk_tables"), Get("Created_tmp_tables"));
            Add("Temporary Disk Data", value, "%", value > 25, "<=25", "Created_tmp_disk_tables", "Created_tmp_tables");

            value = Percent(Get("Innodb_log_waits"), Get("Innodb_log_writes"));
            Add("Flushing Logs", value, "%", value > 15, "<=15", "Innodb_log_waits", "Innodb_log_writes");

            value = Percent(Get("Table_locks_immediate"), Get("Table_locks_immediate") + Get("Table_locks_waited"));
            Add("Table Locking Efficiency", value, "%", value < 95, ">=95", "Table_locks_immediate", "Table_locks_waited");

            value = Percent(Get("Innodb_buffer_pool_pages_dirty"), Get("Innodb_buffer_pool_pages_total"));
            Add("InnoDB Dirty Pages Ratio", value, "%", value >= 75, "<75",
                "Innodb_buffer_pool_pages_dirty", "Innodb_buffer_pool_pages_total");

            return new HealthCheckResult(isPoorPerformance, string.Join("\r\n", details));
        }

        #endregion
    }
}
