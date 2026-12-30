using A5Soft.DAL.Core;
using A5Soft.DAL.Core.MicroOrm;
using Microsoft.Data.Sqlite;
using System;
using System.Collections.Generic;
using System.Data.Common;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace A5Soft.DAL.SQLite
{
    /// <summary>
    /// Represents an abstraction over the native SQLite data access and schema methods.
    /// </summary>
    /// <remarks>
    /// <para>File. Closed connections are kept in a pool for a few minutes, i.e. the database file stays open.
    /// Dispose the agent before moving or replacing the file. A query creates an empty file if it does not exist,
    /// i.e. a wrong path looks like missing tables; use <see cref="DatabaseExistsAsync"/> or
    /// <see cref="TestConnectionAsync"/> first.</para>
    /// <para>Encryption. The password is a part of the connection string, i.e. Password=... The cipher is always the
    /// default one of SQLite3 Multiple Ciphers, ChaCha20-Poly1305, there is no setting for another one. A file with any
    /// other cipher, e.g. AES or SQLCipher, cannot be opened even with the right password:
    /// <see cref="DatabaseEncryptedAsync"/> returns true, but the queries throw the same
    /// <see cref="SqlAuthenticationException"/> as for a wrong password.</para>
    /// <para>Amounts. SQLite does not have a decimal type, the values are stored as floating point numbers. An amount of
    /// up to 15 digits (all of them, i.e. before and after the decimal point) is always read exactly as it was saved.
    /// Most of the larger ones are not; save them as a text or in cents (long) by a converter. The number of decimals
    /// of a field is not enforced: 1.005 stays 1.005 in a DECIMAL(12, 2) field, while MySql rounds it to 1.01.
    /// Therefore round an amount before you save it.</para>
    /// <para>Calculations in SQL are not exact, e.g. SUM(debit - credit) of a balanced account is usually something like
    /// 0.00000000001 instead of zero. Therefore round before you compare, e.g.
    /// HAVING ROUND(SUM(debit - credit), 2) &lt;&gt; 0. ROUND(SUM(amount), 2) is right, if the amounts have 2 decimals.</para>
    /// <para>ROUND is not suitable for accounting if there is something to round, because it rounds the binary value:
    /// ROUND(2.675, 2) is 2.67, i.e. half a cent is rounded down in about a half of the cases. Round in C# by
    /// Math.Round(amount * rate, 2, MidpointRounding.AwayFromZero); without the last parameter 2.665 is 2.66.
    /// In SQL use ROUND(amount * rate * 1.000000000000001, 2); it is the same as ROUND(amount * rate, 2) of MySql,
    /// if the result has up to 14 digits before it is rounded.</para>
    /// <para>Dates and texts. Dates are stored as texts that include the time. Compare them with parameters, because
    /// '2026-12-31' is less than '2026-12-31 00:00:00'. Texts are case sensitive (unlike in MySql), and LIKE only ignores
    /// the case of the letters a-z. The length of a text and the range of a number are not checked, i.e. SQLite saves
    /// values that MySql refuses.</para>
    /// <para>Connections. The pool is not limited, but a transaction that has changed more than about 2 MB locks the whole file
    /// for the other connections, incl. the one that fetches the lookups that are not cached within the transaction, i.e.
    /// "database is locked" after the timeout. For such transactions switch the file to the WAL mode once by
    /// PRAGMA journal_mode=WAL (not for a file on a network drive).</para>
    /// </remarks>
    public class SqliteAgent : AdoNetAgentBase
    {
        internal const string ImplementationId = "sqlite";

        // SQLITE_CANTOPEN, SQLITE_CONSTRAINT and SQLITE_NOTADB, the provider does not have constants for them
        private const int CannotOpenErrorCode = 14;
        private const int ConstraintErrorCode = 19;
        private const int NotDatabaseErrorCode = 26;

        // the first 16 bytes of every SQLite database that is not encrypted
        private static readonly byte[] FileHeader = Encoding.ASCII.GetBytes("SQLite format 3\0");

        private string _connectionString;


        /// <summary>
        /// Initializes a new SqliteAgent instance.
        /// </summary>
        /// <param name="baseConnectionString">a connection string to use to connect to
        /// a database (should not include database parameter that is added by the
        /// SqlAgent implementation depending on the database chosen, should include password
        /// (if any), password replacement (if needed) should be handled by the user class)</param>
        /// <param name="databaseName">a path to the database file</param>
        /// <param name="sqlDictionary">an implementation of SQL dictionary to use (if any)</param>
        public SqliteAgent(string baseConnectionString, string databaseName, ISqlDictionary sqlDictionary)
            : base(baseConnectionString, true, databaseName, sqlDictionary, null)
        {
            if (string.IsNullOrWhiteSpace(databaseName)) throw new ArgumentNullException(nameof(databaseName));
            if (databaseName.Trim().Equals(":memory:", StringComparison.OrdinalIgnoreCase))
                throw new NotSupportedException("A database in memory is lost when"
                + " its connection is closed, i.e. after every statement. Use a temporary file.");
        }

        /// <summary>
        /// Clones an SqliteAgent instance.
        /// </summary>
        /// <param name="agentToClone">an SqliteAgent instance to clone</param>
        private SqliteAgent(SqliteAgent agentToClone) : base(agentToClone) { }


        #region Properties

        /// <summary>
        /// Gets a name of the SQL implementation behind the SqlAgent, i. e. SQLite connector.
        /// </summary>
        public override string Name => "SQLite connector";

        /// <summary>
        /// Gets an id of the concrete SQL implementation, i.e. sqlite.
        /// The id is used to select an appropriate SQL token dictionary.
        /// </summary>
        public override string SqlImplementationId => ImplementationId;

        /// <summary>
        /// Gets a value indicating whether the SQL engine is file based, i.e. true.
        /// </summary>
        public override bool IsFileBased => true;

        /// <summary>
        /// Gets a name of the root user as defined in the SQL implementation behind the SqlAgent, i.e. none.
        /// </summary>
        public override string RootName => string.Empty;

        /// <summary>
        /// Gets a symbol used as a wildcard for the SQL implementation behind the SqlAgent, i.e. %.
        /// </summary>
        public override string Wildcart => "%";

        /// <summary>
        /// Gets a value indicating whether the sql engine supports encrypted databases, i.e. true.
        /// </summary>
        public override bool SupportsEncryptedDatabases => true;

        private string FilePath => CurrentDatabase.Trim();

        #endregion

        #region AdoNetAgentBase Implementation

        /// <inheritdoc />
        public override string ParameterPrefix => "$";

        /// <inheritdoc />
        public override string QuoteName(string name) => $"`{name.ToConventional(this)}`";

        /// <inheritdoc />
        protected override async Task<DbConnection> OpenConnectionAsync(CancellationToken cancellationToken = default)
        {
            _connectionString ??= GetConnectionString();

            var result = new SqliteConnection(_connectionString);
            try
            {
                await result.OpenAsync(cancellationToken).ConfigureAwait(false);
                return result;
            }
            catch (Exception ex)
            {
                await CloseAsync(result).ConfigureAwait(false);
                if (ex is SqliteException) throw ToSqlException(ex, string.Empty);
                throw;
            }
        }

        private string GetConnectionString()
        {
            var result = new SqliteConnectionStringBuilder(BaseConnectionString) { DataSource = FilePath };
            // switched off by default in SQLite
            result.ForeignKeys ??= true;
            return result.ConnectionString;
        }

        /// <inheritdoc />
        protected override void AddParameter(DbCommand command, SqlParam parameter)
        {
            base.AddParameter(command, parameter);

            // the provider sends decimals as a text, and SQLite considers any text greater than any number,
            // e.g. in HAVING SUM(amount) > $limit; a decimal field contains a double anyway
            var result = command.Parameters[command.Parameters.Count - 1];
            if (result.Value is decimal value) result.Value = (double)value;
        }

        /// <inheritdoc />
        protected override async Task<long> ExecuteInsertCommandAsync(DbCommand command)
        {
            await command.ExecuteNonQueryAsync().ConfigureAwait(false);

            // the same as SELECT last_insert_rowid(), but without another statement
            // Performance. An insert with an autoincrement key is about 31 % faster (5.9 instead of 8.6 µs).
            return SQLitePCL.raw.sqlite3_last_insert_rowid(((SqliteConnection)command.Connection).Handle);
        }

        /// <inheritdoc />
        protected override SqlException ToSqlException(Exception exception, string statement)
        {
            // e.g. a parameter is missing or has a type that is not supported
            if (exception is InvalidOperationException && exception.Source == "Microsoft.Data.Sqlite")
                return new SqlException($"{exception.Message}{Environment.NewLine}SQL statement/query that caused"
                    + $" the exception:{Environment.NewLine}{statement}", 0, statement, exception);

            if (!(exception is SqliteException ex)) return null;

            switch (ex.SqliteErrorCode)
            {
                case NotDatabaseErrorCode:
                    return new SqlAuthenticationException($"The password of the database {FilePath} is missing or wrong,"
                        + $" the database is not encrypted or it is not an SQLite database. {ex.Message}",
                        ex.SqliteErrorCode, statement, ex);
                case CannotOpenErrorCode:
                    return new SqlException($"Cannot open the database file {FilePath}. {ex.Message}",
                        ex.SqliteErrorCode, statement, ex);
                default:
                    return new SqlException($"SQLite returned an exception: Code={ex.SqliteErrorCode};"
                        + $" ExtendedCode={ex.SqliteExtendedErrorCode}; Message='{ex.Message}'{Environment.NewLine}"
                        + $"SQL statement/query that caused the exception:{Environment.NewLine}{statement}",
                        ex.SqliteErrorCode, statement, ex);
            }
        }

        #endregion

        #region Common ISqlAgent Methods

        /// <inheritdoc cref="ISqlAgent.TestConnectionAsync"/>
        public override async Task TestConnectionAsync()
        {
            // SQLite would create an empty file, and later it would look as if the tables were missing
            if (!File.Exists(FilePath)) throw new SqlException(
                $"Cannot open the database file {FilePath}, because it does not exist.",
                CannotOpenErrorCode, string.Empty, null);

            // SQLite does not read the file until the first query, i.e. does not notice that a password is missing
            await FetchTableRawAsync("SELECT COUNT(*) FROM sqlite_master", null).ConfigureAwait(false);
        }

        /// <inheritdoc cref="ISqlAgent.DatabaseExistsAsync"/>
        public override Task<bool> DatabaseExistsAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(File.Exists(FilePath));

        /// <inheritdoc cref="ISqlAgent.DatabaseEmptyAsync"/>
        public override async Task<bool> DatabaseEmptyAsync(CancellationToken cancellationToken = default)
        {
            var table = await FetchTableRawAsync(
                "SELECT name FROM sqlite_master WHERE type = 'table' AND name NOT GLOB 'sqlite_*' LIMIT 1",
                null, cancellationToken)
                .ConfigureAwait(false);

            return table.Rows.Count < 1;
        }

        /// <summary>
        /// Not supported, because the databases are files.
        /// </summary>
        public override Task<List<string>> FetchDatabasesAsync(string pattern = null,
            CancellationToken cancellationToken = default)
            => throw new NotSupportedException("SQLite does not have a list of databases.");

        /// <inheritdoc cref="ISqlAgent.GetDefaultSchemaManager"/>
        public override ISchemaManager GetDefaultSchemaManager() => new SqliteSchemaManager(this);

        /// <inheritdoc cref="ISqlAgent.GetDefaultOrmService"/>
        public override IOrmService GetDefaultOrmService(Dictionary<Type, Type> customPocoMaps,
            ILookupResolver lookupResolver)
            => new SqliteOrmService(this, customPocoMaps, lookupResolver);

        /// <inheritdoc cref="ISqlAgent.GetCopy"/>
        public override SqlAgentBase GetCopy() => new SqliteAgent(this);

        /// <inheritdoc cref="ISqlAgent.GetServerHealthAsync"/>
        public override async Task<HealthCheckResult> GetServerHealthAsync()
        {
            try
            {
                await TestConnectionAsync().ConfigureAwait(false);
                var version = await FetchTableRawAsync("SELECT sqlite_version()", null).ConfigureAwait(false);
                return new HealthCheckResult(false, $"SQLite v. {version.Rows[0].GetString(0)}.");
            }
            catch (Exception ex)
            {
                return new HealthCheckResult(ex);
            }
        }

        /// <summary>
        /// Closes the idle connections, so that the database file could be moved or replaced.
        /// </summary>
        protected override void DisposeManagedState()
        {
            if (null == _connectionString) return;
            using (var connection = new SqliteConnection(_connectionString)) SqliteConnection.ClearPool(connection);
        }

        #endregion

        #region Encryption

        /// <summary>
        /// Checks if the database is encrypted, i.e. if the file does not start as an SQLite database.
        /// A file that is not an SQLite database at all is also considered encrypted,
        /// because it is not possible to tell the difference without the password.
        /// </summary>
        public override async Task<bool> DatabaseEncryptedAsync(CancellationToken cancellationToken = default)
        {
            if (!File.Exists(FilePath)) return false;

            var header = new byte[FileHeader.Length];
            // the database could be in use
            using (var file = new FileStream(FilePath, FileMode.Open, FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete))
            {
                // an empty file is a new database
                if (file.Length < 1) return false;
                await file.ReadAsync(header, 0, header.Length, cancellationToken).ConfigureAwait(false);
            }

            return !header.SequenceEqual(FileHeader);
        }

        /// <inheritdoc cref="ISqlAgent.AddPasswordAsync"/>
        public override async Task AddPasswordAsync(string password)
        {
            if (string.IsNullOrEmpty(password)) throw new ArgumentNullException(nameof(password));
            if (!File.Exists(FilePath)) throw new InvalidOperationException(
                $"The database {FilePath} does not exist. To create an encrypted one, set the password in the connection string.");
            if (await DatabaseEncryptedAsync().ConfigureAwait(false)) throw new InvalidOperationException(
                $"The database {FilePath} is encrypted already.");

            await SetPasswordAsync(password).ConfigureAwait(false);
        }

        /// <inheritdoc cref="ISqlAgent.ChangePasswordAsync"/>
        public override async Task ChangePasswordAsync(string newPassword)
        {
            if (string.IsNullOrEmpty(newPassword)) throw new ArgumentNullException(nameof(newPassword));
            if (!await DatabaseEncryptedAsync().ConfigureAwait(false)) throw new InvalidOperationException(
                $"The database {FilePath} is not encrypted.");

            await SetPasswordAsync(newPassword).ConfigureAwait(false);
        }

        /// <inheritdoc cref="ISqlAgent.DropPasswordAsync"/>
        public override async Task DropPasswordAsync()
        {
            if (!await DatabaseEncryptedAsync().ConfigureAwait(false)) throw new InvalidOperationException(
                $"The database {FilePath} is not encrypted.");

            await SetPasswordAsync(string.Empty).ConfigureAwait(false);
        }

        private async Task SetPasswordAsync(string password)
        {
            if (IsTransactionInProgress) throw new InvalidOperationException(
                "Cannot change a password while a transaction is in progress.");

            // the idle connections of all the agents use the old password
            SqliteConnection.ClearAllPools();

            var connection = await OpenConnectionAsync().ConfigureAwait(false);
            try
            {
                using (var command = connection.CreateCommand())
                {
                    command.CommandText = $"PRAGMA rekey = '{password.Replace("'", "''")}'";
                    await command.ExecuteNonQueryAsync().ConfigureAwait(false);
                    // in the WAL mode the database file is not changed until a checkpoint
                    command.CommandText = "PRAGMA wal_checkpoint(TRUNCATE)";
                    await command.ExecuteNonQueryAsync().ConfigureAwait(false);
                }
            }
            catch (SqliteException ex)
            {
                // without the password in the statement
                throw ToSqlException(ex, "PRAGMA rekey");
            }
            finally
            {
                await CloseAsync(connection).ConfigureAwait(false);
                SqliteConnection.ClearAllPools();
            }

            var newConnectionString = new SqliteConnectionStringBuilder(BaseConnectionString);
            if (password.Length < 1) newConnectionString.Remove("Password");
            else newConnectionString.Password = password;

            BaseConnectionString = newConnectionString.ConnectionString;
            _connectionString = null;
        }

        #endregion

        /// <summary>
        /// Executes statements that change the structure of the database in a single transaction.
        /// </summary>
        /// <remarks>Foreign keys are switched off, because a table is changed by replacing it with a new one,
        /// and dropping the old one would delete the rows that reference it. They are checked at the end.</remarks>
        internal async Task ExecuteStructureChangeAsync(string[] statements)
        {
            if (IsTransactionInProgress) throw new InvalidOperationException(
                "Cannot change the structure of the database while a transaction is in progress.");

            var connection = await OpenConnectionAsync().ConfigureAwait(false);
            // foreign keys cannot be switched off within a transaction; they are on again when the connection is reopened
            var currentStatement = "PRAGMA foreign_keys = OFF";
            try
            {
                using (var command = CreateCommand(connection, null, currentStatement, null))
                    await command.ExecuteNonQueryAsync().ConfigureAwait(false);

                // rolled back when disposed without a commit
                using (var transaction = await connection.BeginTransactionAsync().ConfigureAwait(false))
                {
                    foreach (var statement in statements)
                    {
                        currentStatement = statement;
                        using (var command = CreateCommand(connection, transaction, statement, null))
                            await command.ExecuteNonQueryAsync().ConfigureAwait(false);
                    }

                    currentStatement = "PRAGMA foreign_key_check";
                    using (var command = CreateCommand(connection, transaction, currentStatement, null))
                    using (var reader = await command.ExecuteReaderAsync().ConfigureAwait(false))
                    {
                        if (await reader.ReadAsync().ConfigureAwait(false)) throw new SqlException(
                            $"The structure of the database is not changed, because table {reader.GetString(0)} would"
                            + $" reference rows of {reader.GetString(2)} that do not exist.", ConstraintErrorCode,
                            string.Join(Environment.NewLine, statements), null);
                    }

                    currentStatement = "COMMIT";
                    await transaction.CommitAsync().ConfigureAwait(false);
                }
            }
            catch (SqliteException ex)
            {
                throw ToSqlException(ex, currentStatement);
            }
            finally
            {
                await CloseAsync(connection).ConfigureAwait(false);
            }
        }
    }
}
