using A5Soft.DAL.Core.MicroOrm;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace A5Soft.DAL.Core
{
    /// <summary>
    /// Provides an abstraction over a concrete SQL implementation, e.g. MySql, SQLite, etc.
    /// </summary>
    /// <remarks>The engines differ, e.g. SQLite has neither a decimal type nor a round function that is suitable for
    /// accounting. See the remarks of SqliteAgent before you calculate or compare amounts in SQL.</remarks>
    public interface ISqlAgent : IDisposable
    {
        #region Properties

        /// <summary>
        /// Gets a name of the SQL implementation, e.g. MySql, SQLite, etc.
        /// </summary>
        string Name { get; }

        /// <summary>
        /// Gets an id of the concrete SQL implementation, e.g. MySQL, SQLite.
        /// The id is used to select an appropriate SQL token dictionary.
        /// </summary>
        string SqlImplementationId { get; }

        /// <summary>
        /// Gets a value indicating whether the SQL engine is file based (e.g. SQLite),
        /// otherwise - server based (e.g. MySQL).
        /// </summary>
        bool IsFileBased { get; }

        /// <summary>
        /// Gets a name of the root user as defined in the SQL implementation behind the SqlAgent,
        /// e.g. root, sa, etc.
        /// </summary>
        string RootName { get; }

        /// <summary>
        /// Gets a symbol used as a wildcard for the SQL implementation, e.g. %, *, etc.
        /// </summary>
        string Wildcart { get; }

        /// <summary>
        /// Gets a prefix of a parameter in an SQL statement, e.g. ? for MySql, $ for SQLite.
        /// </summary>
        string ParameterPrefix { get; }

        /// <summary>
        /// Gets a connection string that does NOT include database parameter. 
        /// </summary>
        /// <remarks>Should be initialized when creating an SqlAgent instance.</remarks>
        string BaseConnectionString { get; }

        /// <summary>
        /// Gets the current database name (string.Empty for no database).
        /// </summary>
        string CurrentDatabase { get; }

        /// <summary>
        /// Gets a value indicating whether an SQL transaction is in progress.
        /// </summary>
        bool IsTransactionInProgress { get; }

        /// <summary>
        /// Gets or sets a query timeout in ms, zero for no limit. By default one minute.
        /// </summary>
        /// <remarks>The value applies to everybody who shares the agent. To set it for a single long report, use a copy of
        /// the agent (see <see cref="GetCopy"/>) and an ORM service of the copy.</remarks>
        int QueryTimeOut { get; set; }

        /// <summary>
        /// Gets or sets whether a boolean type is stored as TinyInt, i.e. param values needs
        /// to be replaced: true = 1; false = 0.
        /// </summary>
        bool BooleanStoredAsTinyInt { get; set; }

        /// <summary>
        /// Gets or sets whether a Guid type is stored as Blob (Binary(16) on mysql), see <see cref="DbSchema.DbDataType.BlobGuid"/>.
        /// Otherwise, Guid is stored as CHAR(32).
        /// </summary>
        bool GuidStoredAsBlob { get; set; }

        /// <summary>
        /// Gets a value indicating whether the sql engine supports encrypted databases.
        /// </summary>
        bool SupportsEncryptedDatabases { get; }

        /// <summary>
        /// Gets or sets whether the Guid primary keys that are created by the micro ORM increase in time.
        /// Such keys are inserted into large tables faster, because they are added to the end of the index.
        /// However, a key reveals the time when it was created. By default the keys are random.
        /// </summary>
        /// <exception cref="NotSupportedException">The agent does not support time ordered keys.</exception>
        bool TimeOrderedGuidKeys { get; set; }

        /// <summary>
        /// Gets or sets whether all schema names (tables, fields, indexes etc) are lower case only.
        /// </summary>
        bool AllSchemaNamesLowerCased { get; set; }

        #endregion

        /// <summary>
        /// Tries to open connection. If fails, throws an exception
        /// (incl. if the <see cref="CurrentDatabase"/> does not exist).
        /// </summary>
        Task TestConnectionAsync();

        /// <summary>
        /// Checks if the <see cref="CurrentDatabase"/> exists.
        /// </summary> 
        /// <param name="cancellationToken">a cancellation token (if any)</param>
        /// <returns>True if the database exists.</returns>
        Task<bool> DatabaseExistsAsync(CancellationToken cancellationToken = default);

        /// <summary>
        /// Checks if the <see cref="CurrentDatabase"/> is empty, i.e. contains no tables.
        /// </summary>
        /// <param name="cancellationToken">a cancellation token (if any)</param>
        /// <returns>True if the database does not contain any tables.</returns>
        Task<bool> DatabaseEmptyAsync(CancellationToken cancellationToken = default);

        /// <summary>
        /// Checks if the <see cref="CurrentDatabase"/> is encrypted, i.e. cannot be opened without a password.
        /// Does not need the password. Always false for the servers, where the access is controlled by the user account.
        /// </summary>
        /// <param name="cancellationToken">a cancellation token (if any)</param>
        /// <returns>True if the database exists and is encrypted.</returns>
        /// <remarks>SQLite: also true for a file with a cipher that the library cannot open,
        /// i.e. any other than ChaCha20-Poly1305, see <see cref="AddPasswordAsync"/>.</remarks>
        Task<bool> DatabaseEncryptedAsync(CancellationToken cancellationToken = default);

        /// <summary>
        /// Encrypts the <see cref="CurrentDatabase"/>, which is not encrypted yet. This agent uses the password
        /// from then on, any other agent has to be created again with the new <see cref="BaseConnectionString"/>.
        /// The database should not be used by anybody else at the time.
        /// </summary>
        /// <param name="password">a password to encrypt the database with</param>
        /// <exception cref="NotSupportedException">The database does not support encryption.</exception>
        /// <exception cref="InvalidOperationException">The database is encrypted already, does not exist or
        /// a transaction is in progress.</exception>
        /// <remarks>SQLite: the cipher is always ChaCha20-Poly1305, the default one of SQLite3 Multiple Ciphers.
        /// There is no setting for another one.</remarks>
        Task AddPasswordAsync(string password);

        /// <summary>
        /// Changes the password of the <see cref="CurrentDatabase"/>, see <see cref="AddPasswordAsync"/>.
        /// The current password is the one in the <see cref="BaseConnectionString"/>.
        /// </summary>
        /// <param name="newPassword">a new password</param>
        /// <exception cref="NotSupportedException">The database does not support encryption.</exception>
        /// <exception cref="InvalidOperationException">The database is not encrypted or a transaction
        /// is in progress.</exception>
        Task ChangePasswordAsync(string newPassword);

        /// <summary>
        /// Decrypts the <see cref="CurrentDatabase"/>, see <see cref="AddPasswordAsync"/>.
        /// The current password is the one in the <see cref="BaseConnectionString"/>.
        /// </summary>
        /// <exception cref="NotSupportedException">The database does not support encryption.</exception>
        /// <exception cref="InvalidOperationException">The database is not encrypted or a transaction
        /// is in progress.</exception>
        Task DropPasswordAsync();

        /// <summary>
        /// Fetches a list of databases available.
        /// </summary>
        /// <param name="cancellationToken">a cancellation token (if any)</param>
        /// <param name="pattern">database name pattern to match (if any)</param>
        /// <returns>a list of databases available</returns>
        Task<List<string>> FetchDatabasesAsync(string pattern = null, CancellationToken cancellationToken = default);

        /// <summary>
        /// Gets a clean copy (i.e. only connection and configuration data, not connection itself)
        /// of the ISqlAgent instance in order to reuse instance data.
        /// </summary>
        ISqlAgent GetCopy();

        /// <summary>
        /// Gets a default database schema manager (to create or drop database schema, extract schema,
        /// check for schema errors against gauge schema)
        /// </summary>
        ISchemaManager GetDefaultSchemaManager();

        /// <summary>
        /// Gets a default micro ORM service.
        /// </summary>
        /// <param name="customPocoMaps">custom (type) maps for POCO business classes
        /// that are defined in a different class (if any)</param>
        IOrmService GetDefaultOrmService(Dictionary<Type, Type> customPocoMaps,
            ILookupResolver lookupResolver);

        /// <summary>
        /// Gets an sql server health status.
        /// </summary>
        /// <returns>an sql server health status</returns>
        Task<HealthCheckResult> GetServerHealthAsync();

        /// <summary>
        /// Gets an SQL query or statement of the SQL dictionary for this engine.
        /// </summary>
        /// <param name="token">a token of the query</param>
        /// <exception cref="InvalidOperationException">The agent does not have an SQL dictionary.</exception>
        string GetSqlQuery(string token);

        /// <summary>
        /// Gets a name of a table or a field as it is written in an SQL statement of this engine, i.e. by the naming
        /// convention (<see cref="AllSchemaNamesLowerCased"/>) and quoted, because it could be a reserved word, e.g. order.
        /// </summary>
        /// <param name="name">a name of the table or the field</param>
        string QuoteName(string name);

        #region Transactions

        /// <summary>
        /// Executes given <paramref name="method">method</paramref> within an SQL transaction.
        /// Invokes Commit if the method execution is successful and the transaction was initiated
        /// by the invoker.
        /// </summary>
        /// <param name="method">a method to execute within an SQL transaction</param>
        /// <param name="cancellationToken">a cancellation token (if any) that is used to cancel
        /// at the initiation (e.g. if connection is opening too long)</param>
        /// <remarks>
        /// <para>Do not catch exceptions of the database within the method, catch them around the whole transaction. A call within
        /// another transaction joins it, i.e. if its exception is caught, the commit of the whole transaction is an exception, and
        /// nothing is saved. The same goes for a deadlock, because MySql has already rolled back everything.</para>
        /// <para>Await everything within the method, one after another, because a connection executes one statement at a time.
        /// Only the calls of this agent belong to the transaction, not those of its copies (<see cref="GetCopy"/>).</para>
        /// <para>Do not change the structure of the database within the method, incl. TRUNCATE TABLE: MySql commits everything
        /// at once, i.e. it cannot be rolled back any more.</para>
        /// <para>Never save the same instance of a business object again after a failed save, see <see cref="IOrmService"/>.
        /// To retry, e.g. after a deadlock, make a copy before the first attempt and pass the copy to the next one.</para>
        /// <para>Never block a UI thread by Wait() or Result: the method continues on the thread of the caller, i.e. both would
        /// wait forever. The same goes for everything that uses a transaction, e.g. saving an object with children.</para>
        /// </remarks>
        Task ExecuteInTransactionAsync(Func<Task> method, CancellationToken cancellationToken = default);

        /// <summary>
        /// Executes given <paramref name="method">method</paramref> within an SQL transaction
        /// and returns the result of the method.
        /// Invokes Commit if the method execution is successful and the transaction was initiated
        /// by the invoker.
        /// </summary>
        /// <param name="method">a method to execute within an SQL transaction</param>
        /// <param name="cancellationToken">a cancellation token (if any) that is used to cancel
        /// at the initiation (e.g. if connection is opening too long)</param>
        /// <remarks>See the remarks of <see cref="ExecuteInTransactionAsync"/>.</remarks>
        Task<TResult> FetchInTransactionAsync<TResult>(Func<Task<TResult>> method,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Executes given <paramref name="method">method</paramref> outside of the current transaction (if any),
        /// i.e. its queries use another connection and only see committed data. The transaction continues afterwards.
        /// If there is no transaction, simply executes the method.
        /// </summary>
        /// <param name="method">a method to execute; should only fetch data, because its changes would stay after a rollback
        /// and could wait for the locks of the transaction</param>
        /// <remarks>The ORM service fetches the lookups this way, see <see cref="ILookupResolver"/>.</remarks>
        Task<TResult> FetchOutsideTransactionAsync<TResult>(Func<Task<TResult>> method);

        #endregion

        #region CRUD Methods

        /// <summary>
        /// Fetches a single int value using SQL query token in the SQL repository.
        /// </summary>
        /// <param name="token">a token of the SQL query in the SQL repository</param>
        /// <param name="parameters">a collection of the SQL query parameters (if any)</param>
        /// <param name="cancellationToken">a cancellation token (if any)</param>
        /// <returns>first value returned by the SQL query (or null)</returns>
        Task<int?> FetchScalarAsync(string token, SqlParam[] parameters = null,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Fetches data using SQL query token in the SQL repository.
        /// </summary>
        /// <param name="token">a token of the SQL query in the SQL repository</param>
        /// <param name="parameters">a collection of the SQL query parameters 
        /// (null or empty array for none)</param>
        /// <param name="cancellationToken">a cancellation token (if any)</param>
        /// <returns>a <see cref="LightDataTable">LightDataTable</see> that contains
        /// data returned by the SQL query.</returns>
        Task<LightDataTable> FetchTableAsync(string token, SqlParam[] parameters, 
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Gets a data reader for SQL query using token in the SQL repository.
        /// </summary>
        /// <param name="token">a token of the SQL query in the SQL repository</param>
        /// <param name="parameters">a collection of the SQL query parameters 
        /// (null or empty array for none)</param>
        /// <param name="cancellationToken">a cancellation token (if any)</param>
        /// <returns>a <see cref="ILightDataReader"/> that can be used to read result data set</returns>
        /// <remarks>Always close the reader, i.e. use "await using var reader = ...", because it keeps the connection.</remarks>
        Task<ILightDataReader> GetReaderAsync(string token, SqlParam[] parameters,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Fetches multiple data tables using SQL query tokens in the SQL repository.
        /// </summary>
        /// <param name="queries">an array of queries defined by tokens in the SQL repository
        /// and collections of SQL query parameters (null or empty array for none).</param>
        /// <param name="cancellationToken">a cancellation token (if any)</param>
        /// <returns>an array of <see cref="LightDataTable">LightDataTables</see> that contain
        /// data returned by the SQL queries.</returns>
        Task<LightDataTable[]> FetchTablesAsync((string Token, SqlParam[] Parameters)[] queries,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Fetches data using raw SQL query (i.e. without using an SQL dictionary tokens).
        /// </summary>
        /// <param name="sqlQuery">an SQL query to execute</param>
        /// <param name="parameters">a collection of the SQL query parameters (null or empty array for none)</param>   
        /// <param name="cancellationToken">a cancellation token (if any)</param>
        /// <returns>a <see cref="LightDataTable">LightDataTable</see> that contains
        /// data returned by the SQL query.</returns>
        Task<LightDataTable> FetchTableRawAsync(string sqlQuery, SqlParam[] parameters,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Gets a data reader for SQL query using raw SQL query (i.e. without using an SQL dictionary tokens).
        /// </summary>
        /// <param name="token">an SQL query to execute (not a token in spite of the name)</param>
        /// <param name="parameters">a collection of the SQL query parameters
        /// (null or empty array for none)</param>
        /// <param name="cancellationToken">a cancellation token (if any)</param>
        /// <returns>a <see cref="ILightDataReader"/> that can be used to read result data set</returns>
        /// <remarks>Always close the reader, i.e. use "await using var reader = ...", because it keeps the connection.</remarks>
        Task<ILightDataReader> GetReaderRawAsync(string token, SqlParam[] parameters,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Fetches the specified fields from the specified database table.
        /// </summary>
        /// <param name="table">the name of the table to fetch the fields for</param>
        /// <param name="fields">a collection of the names of the fields to fetch</param> 
        /// <param name="cancellationToken">a cancellation token (if any)</param>
        /// <returns>a <see cref="LightDataTable">LightDataTable</see> that contains
        /// specified fields data in the specified table.</returns>
        Task<LightDataTable> FetchTableFieldsAsync(string table, string[] fields, 
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Executes an SQL statement, that inserts a new row, using an SQL token 
        /// in the SQL repository and returns last insert id.
        /// </summary>
        /// <param name="insertStatementToken">a token of the SQL statement in the SQL repository</param>
        /// <param name="parameters">a collection of the SQL statement parameters (null or empty array for none)</param>
        /// <returns>last insert id</returns>
        Task<Int64> ExecuteInsertAsync(string insertStatementToken, SqlParam[] parameters);

        /// <summary>
        /// Executes a raw SQL statement, that inserts a new row, and returns last insert id.
        /// </summary>
        /// <param name="insertStatement">an SQL statement to execute</param>
        /// <param name="parameters">a collection of the SQL statement parameters (null or empty array for none)</param>
        /// <returns>last insert id</returns>
        Task<Int64> ExecuteInsertRawAsync(string insertStatement, SqlParam[] parameters);

        /// <summary>
        /// Executes an SQL statement using SQL query token in the SQL repository 
        /// and returns affected rows count.
        /// </summary>
        /// <param name="statementToken">a token of the SQL statement in the SQL repository</param>
        /// <param name="parameters">a collection of the SQL query parameters (null or empty array for none)</param>
        /// <returns>affected rows count</returns>
        Task<int> ExecuteCommandAsync(string statementToken, SqlParam[] parameters);

        /// <summary>
        /// Executes a raw SQL statement and returns affected rows count.
        /// </summary>
        /// <param name="statement">an SQL statement to execute</param>
        /// <param name="parameters">a collection of the SQL statement parameters (null or empty array for none)</param>
        /// <returns>affected rows count</returns>
        Task<int> ExecuteCommandRawAsync(string statement, SqlParam[] parameters);

        /// <summary>
        /// Executes multiple SQL statements using one database connection but without a transaction.
        /// </summary>
        /// <param name="statements">a collection of the SQL statements to execute in batch</param>
        /// <remarks>Used when modifying databases and in other cases when transactions are not supported
        /// in order to reuse a connection. If a statement fails, the previous ones stay saved, i.e. it is only
        /// a <see cref="SqlTransientException"/> if nothing was saved yet.</remarks>
        Task ExecuteCommandBatchAsync(string[] statements);

        #endregion
    }
}
