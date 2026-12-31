using A5Soft.DAL.Core.MicroOrm;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace A5Soft.DAL.Core
{
    /// <summary>
    /// Represents a base class for a concrete SQL implementation, e.g. MySql, SQLite, etc.
    /// </summary>
    /// <remarks>On ASP .NET core should be used:
    /// - as a singleton if only one database is used;
    /// - inside a scoped wrapper that would have IHttpContextAccessor dependency in constructor and
    /// initialize the encapsulated SQL agent using request info.
    /// On standalone application should use (static?) dictionary per database </remarks>
    public abstract class SqlAgentBase : ISqlAgent, IDisposable
    {
        #region Fields

        private readonly ISqlDictionary _sqlDictionary;
        private readonly Action<HealthCheckResult> _healthChangeHandler;

        #endregion

        #region Properties         

        /// <inheritdoc cref="ISqlAgent.Name"/>
        public abstract string Name { get; }

        /// <inheritdoc cref="ISqlAgent.SqlImplementationId"/>
        public abstract string SqlImplementationId { get; }

        /// <inheritdoc cref="ISqlAgent.IsFileBased"/>
        public abstract bool IsFileBased { get; }

        /// <inheritdoc cref="ISqlAgent.RootName"/>
        public abstract string RootName { get; }

        /// <inheritdoc cref="ISqlAgent.Wildcart"/>
        public abstract string Wildcart { get; }

        /// <inheritdoc cref="ISqlAgent.ParameterPrefix"/>
        public abstract string ParameterPrefix { get; }

        /// <inheritdoc cref="ISqlAgent.BaseConnectionString"/>
        public string BaseConnectionString { get; protected set; }

        /// <inheritdoc cref="ISqlAgent.CurrentDatabase"/>
        public string CurrentDatabase { get; }

        /// <inheritdoc cref="ISqlAgent.IsTransactionInProgress"/>
        public abstract bool IsTransactionInProgress { get; }


        /// <inheritdoc cref="ISqlAgent.QueryTimeOut"/>
        public virtual int QueryTimeOut { get; set; } = 10000;

        /// <inheritdoc cref="ISqlAgent.BooleanStoredAsTinyInt"/>
        public bool BooleanStoredAsTinyInt { get; set; } = true;

        /// <inheritdoc cref="ISqlAgent.GuidStoredAsBlob"/>
        public bool GuidStoredAsBlob { get; set; } = false;

        /// <inheritdoc cref="ISqlAgent.TimeOrderedGuidKeys"/>
        public bool TimeOrderedGuidKeys { get; set; } = false;

        /// <inheritdoc cref="ISqlAgent.AllSchemaNamesLowerCased"/>
        public bool AllSchemaNamesLowerCased { get; set; } = true;

        /// <inheritdoc cref="ISqlAgent.SupportsEncryptedDatabases"/>
        public virtual bool SupportsEncryptedDatabases { get; } = false;

        #endregion

        #region Constructors

        /// <summary>
        /// Initializes a new SqlAgent instance.
        /// </summary>
        /// <param name="baseConnectionString">a connection string to use to connect to
        /// a database (should not include database parameter that is added by the
        /// SqlAgent implementation depending on the database chosen, should include password
        /// (if any), password replacement (if needed) should be handled by the user class)</param>
        /// <param name="allowEmptyConnString">whether the SqlAgent implementation can handle
        /// empty connection string (e.g. when the database parameter is the only parameter)</param>
        /// <param name="databaseName">a name of the database to use (if any)</param>
        /// <param name="sqlDictionary">an implementation of SQL dictionary to use (if any)</param>
        /// <param name="healthChangeHandler">a method to invoke once when the health of the server drops and
        /// once when it recovers (if any). It is invoked on a thread of the thread pool, outside of any transaction,
        /// i.e. it can use the same agent and does not hold up a query. Its exceptions are ignored.</param>
        protected SqlAgentBase(string baseConnectionString, bool allowEmptyConnString,
            string databaseName, ISqlDictionary sqlDictionary, Action<HealthCheckResult> healthChangeHandler)
        {
            if (baseConnectionString.IsNullOrWhiteSpace() && !allowEmptyConnString)
                throw new ArgumentNullException(nameof(baseConnectionString));

            _sqlDictionary = sqlDictionary;
            _healthChangeHandler = healthChangeHandler;
            BaseConnectionString = baseConnectionString?.Trim() ?? string.Empty;
            CurrentDatabase = databaseName ?? string.Empty;
        }

        /// <summary>
        /// Creates an SqlAgent clone.
        /// </summary>
        /// <param name="agentToClone">an SqlAgent to clone</param>
        protected SqlAgentBase(SqlAgentBase agentToClone)
        {
            if (null == agentToClone) throw new ArgumentNullException(nameof(agentToClone));

            BaseConnectionString = agentToClone.BaseConnectionString;
            CurrentDatabase = agentToClone.CurrentDatabase;
            BooleanStoredAsTinyInt = agentToClone.BooleanStoredAsTinyInt;
            AllSchemaNamesLowerCased = agentToClone.AllSchemaNamesLowerCased;
            GuidStoredAsBlob = agentToClone.GuidStoredAsBlob;
            TimeOrderedGuidKeys = agentToClone.TimeOrderedGuidKeys;
            QueryTimeOut = agentToClone.QueryTimeOut;
            _healthChangeHandler = agentToClone._healthChangeHandler;
            _sqlDictionary = agentToClone._sqlDictionary;
        }

        #endregion

        #region Common ISqlAgent Methods

        /// <inheritdoc cref="ISqlAgent.TestConnectionAsync"/>
        public abstract Task TestConnectionAsync();

        /// <inheritdoc cref="ISqlAgent.DatabaseExistsAsync"/>
        public abstract Task<bool> DatabaseExistsAsync(CancellationToken cancellationToken = default);

        /// <inheritdoc cref="ISqlAgent.DatabaseEmptyAsync"/>
        public abstract Task<bool> DatabaseEmptyAsync(CancellationToken cancellationToken = default);

        /// <inheritdoc cref="ISqlAgent.DatabaseEncryptedAsync"/>
        public virtual Task<bool> DatabaseEncryptedAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(false);

        /// <inheritdoc cref="ISqlAgent.AddPasswordAsync"/>
        public virtual Task AddPasswordAsync(string password) => throw EncryptionNotSupported();

        /// <inheritdoc cref="ISqlAgent.ChangePasswordAsync"/>
        public virtual Task ChangePasswordAsync(string newPassword) => throw EncryptionNotSupported();

        /// <inheritdoc cref="ISqlAgent.DropPasswordAsync"/>
        public virtual Task DropPasswordAsync() => throw EncryptionNotSupported();

        /// <inheritdoc cref="ISqlAgent.QuoteName"/>
        public abstract string QuoteName(string name);

        /// <inheritdoc cref="ISqlAgent.FetchDatabasesAsync"/>
        public abstract Task<List<string>> FetchDatabasesAsync(string pattern = null,
            CancellationToken cancellationToken = default);

        /// <inheritdoc cref="ISqlAgent.GetDefaultSchemaManager"/>
        public abstract ISchemaManager GetDefaultSchemaManager();

        /// <inheritdoc cref="ISqlAgent.GetDefaultOrmService"/>
        public abstract IOrmService GetDefaultOrmService(Dictionary<Type, Type> customPocoMaps,
            ILookupResolver lookupResolver);

        /// <summary>
        /// Gets a clean copy (i.e. only connection data, not connection itself) of the SqlAgent instance
        /// in order to reuse instance data.
        /// </summary>
        public abstract SqlAgentBase GetCopy();

        /// <inheritdoc cref="ISqlAgent.GetCopy"/>
        ISqlAgent ISqlAgent.GetCopy()
        {
            return GetCopy();
        }

        public abstract Task<HealthCheckResult> GetServerHealthAsync();

        /// <summary>
        /// Tells the application that the health of the server has changed. An SQL implementation that
        /// monitors the health should invoke it once when the health gets worse and once when it recovers,
        /// not for every query.
        /// </summary>
        /// <param name="health">current health state, the reason and the exception (if any)</param>
        protected void ReportHealthChange(HealthCheckResult health)
        {
            if (null == _healthChangeHandler) return;

            // on another thread and without the context of the query that noticed the change, because the query could be a part
            // of a transaction, and a log entry that is saved by the same agent would be rolled back with it
            ThreadPool.UnsafeQueueUserWorkItem(_ =>
            {
                try
                {
                    _healthChangeHandler(health);
                }
                catch (Exception ex)
                {
                    Trace.WriteLine($"Health change handler failed: {ex}");   // would stop the app
                }
            }, null);
        }

        #endregion

        #region Transactions        

        /// <inheritdoc cref="ISqlAgent.ExecuteInTransactionAsync"/>
        public async Task ExecuteInTransactionAsync(Func<Task> method,
            CancellationToken cancellationToken = default)
        {
            if (null == method) throw new ArgumentNullException(nameof(method));

            _ = await FetchInTransactionAsync(async () =>
            {
                await method().ConfigureAwait(false);
                return true;
            }, cancellationToken)
                .ConfigureAwait(false);
        }

        /// <inheritdoc cref="ISqlAgent.FetchInTransactionAsync{TResult}"/>
        public async Task<TResult> FetchInTransactionAsync<TResult>(Func<Task<TResult>> method,
            CancellationToken cancellationToken = default)
        {
            if (null == method) throw new ArgumentNullException(nameof(method));

            // true, because the method should run in the context of the caller, e.g. on the UI thread
            var transaction = await CaptureOrInitTransaction(cancellationToken)
                .ConfigureAwait(true);

            // joined a transaction in progress, it is committed by its owner
            if (null == transaction)
            {
                try
                {
                    return await method().ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    TransactionPartFailed(ex);
                    throw;
                }
            }

            // transaction shall be registered within async context of this method
            RegisterTransaction(transaction);

            try
            {
                var result = await method()
                    .ConfigureAwait(false);
                await TransactionCommitAsync()
                    .ConfigureAwait(false);
                return result;
            }
            catch (Exception ex)
            {
                var rollbackEx = IsTransactionInProgress
                    ? await TransactionRollbackAsync(ex).ConfigureAwait(false) : null;

                // engines return the same exception if the rollback succeeds,
                // throwing it as a variable would reset its stack trace
                if (null != rollbackEx && !ReferenceEquals(rollbackEx, ex)) throw rollbackEx;

                throw;
            }
            finally
            {
                UnRegisterTransaction();
            }
        }

        /// <inheritdoc cref="ISqlAgent.FetchOutsideTransactionAsync{TResult}"/>
        public abstract Task<TResult> FetchOutsideTransactionAsync<TResult>(Func<Task<TResult>> method);


        private async Task<object> CaptureOrInitTransaction(CancellationToken ct)
        {
            if (IsTransactionInProgress) return null;
            return await TransactionBeginAsync(ct).ConfigureAwait(false);
        }

        /// <summary>
        /// Begins a transaction.
        /// </summary>
        protected abstract Task<object> TransactionBeginAsync(CancellationToken cancellationToken);

        /// <summary>
        /// As the TransactionBeginAsync method is Async, AsyncLocal value is lost outside of it's context
        /// and needs to be set in the context of the invoking method.
        /// </summary>
        /// <param name="transaction">a transaction that has been initiated by the TransactionBeginAsync method</param>
        protected abstract void RegisterTransaction(object transaction);

        /// <summary>
        /// As the TransactionCommitAsync and TransactionRollbackAsync methods are Async,
        /// AsyncLocal value is lost outside of it's context and needs to be set (to null)
        /// in the context of the invoking method.
        /// </summary>
        protected abstract void UnRegisterTransaction();

        /// <summary>
        /// Remembers that a method that joined the current transaction has failed, i.e. that a part of the changes is missing
        /// and the transaction should not be committed, even if the exception is caught within it.
        /// </summary>
        /// <param name="exception">an exception of the method</param>
        protected virtual void TransactionPartFailed(Exception exception) { }

        /// <summary>
        /// Commits the current transaction.
        /// </summary>
        /// <exception cref="InvalidOperationException">if no transaction in progress</exception>
        protected abstract Task TransactionCommitAsync();

        /// <summary>
        /// Rollbacks the current transaction.
        /// </summary>
        /// <param name="ex">an exception that caused the rollback</param>
        /// <returns>rollback exception that wraps original exception if rollback failed; otherwise null</returns>
        protected abstract Task<Exception> TransactionRollbackAsync(Exception ex);

        #endregion

        #region CRUD Methods

        /// <inheritdoc cref="ISqlAgent.FetchScalarAsync"/>
        public abstract Task<int?> FetchScalarAsync(string token, SqlParam[] parameters = null,
            CancellationToken cancellationToken = default);

        /// <inheritdoc cref="ISqlAgent.FetchTableAsync"/>
        public abstract Task<LightDataTable> FetchTableAsync(string token, SqlParam[] parameters,
            CancellationToken cancellationToken = default);

        /// <inheritdoc cref="ISqlAgent.GetReaderAsync"/>
        public abstract Task<ILightDataReader> GetReaderAsync(string token, SqlParam[] parameters,
            CancellationToken cancellationToken = default);

        /// <inheritdoc cref="ISqlAgent.FetchTablesAsync"/>
        public abstract Task<LightDataTable[]> FetchTablesAsync((string Token, SqlParam[] Parameters)[] queries,
            CancellationToken cancellationToken = default);

        /// <inheritdoc cref="ISqlAgent.FetchTableRawAsync"/>
        public abstract Task<LightDataTable> FetchTableRawAsync(string sqlQuery, SqlParam[] parameters,
            CancellationToken cancellationToken = default);

        /// <inheritdoc cref="ISqlAgent.GetReaderRawAsync"/>
        public abstract Task<ILightDataReader> GetReaderRawAsync(string token, SqlParam[] parameters,
            CancellationToken cancellationToken = default);

        /// <inheritdoc cref="ISqlAgent.FetchTableFieldsAsync"/>
        public abstract Task<LightDataTable> FetchTableFieldsAsync(string table, string[] fields,
            CancellationToken cancellationToken = default);

        /// <inheritdoc cref="ISqlAgent.ExecuteInsertAsync"/>
        public abstract Task<Int64> ExecuteInsertAsync(string insertStatementToken, SqlParam[] parameters);

        /// <inheritdoc cref="ISqlAgent.ExecuteInsertRawAsync"/>
        public abstract Task<Int64> ExecuteInsertRawAsync(string insertStatement, SqlParam[] parameters);

        /// <inheritdoc cref="ISqlAgent.ExecuteCommandAsync"/>
        public abstract Task<int> ExecuteCommandAsync(string statementToken, SqlParam[] parameters);

        /// <inheritdoc cref="ISqlAgent.ExecuteCommandRawAsync"/>
        public abstract Task<int> ExecuteCommandRawAsync(string statement, SqlParam[] parameters);

        /// <inheritdoc cref="ISqlAgent.ExecuteCommandBatchAsync"/>
        public abstract Task ExecuteCommandBatchAsync(string[] statements);

        #endregion

        /// <summary>
        /// Gets an SQL query identified by the token for the specific SQL implementation sqlAgent.
        /// </summary>
        /// <param name="token">a token (code) that identifies an SQL query in SQL repository</param>
        /// <exception cref="ArgumentNullException">Parameter token is not specified.</exception>
        /// <exception cref="ArgumentNullException">Parameter sqlAgent is not specified.</exception>
        /// <exception cref="InvalidOperationException">SQL repository path is not initialized.</exception>
        /// <exception cref="InvalidOperationException">Global cache provider ir not initialized.</exception>
        /// <exception cref="ArgumentException">SQL agent does not implement repository file prefix.</exception>
        /// <exception cref="FileNotFoundException">No repository files found or they contain no data
        /// for the SQL agent type specified.</exception>
        /// <exception cref="Exception">Failed to load file due to missing query tokens.</exception>
        /// <exception cref="Exception">Failed to load file due to duplicate query token.</exception>
        /// <exception cref="InvalidOperationException">SQL dictionary failed to initialize for unknown reason.</exception>
        /// <exception cref="InvalidOperationException">SQL query token is unknown.</exception>
        public string GetSqlQuery(string token)
        {
            if (token.IsNullOrWhiteSpace()) throw new ArgumentNullException(nameof(token));
            if (null == _sqlDictionary)
                throw new InvalidOperationException("SQL dictionary is not configured.");
            return _sqlDictionary.GetSqlQuery(token, this);
        }

        /// <summary>
        /// Replaces the names of the parameters that are marked as <see cref="SqlParam.ReplaceInQuery"/> by their values.
        /// </summary>
        /// <param name="sqlQuery">an SQL query to replace the names in</param>
        /// <param name="parameters">all the parameters of the query (if any)</param>
        protected string ReplaceInQuery(string sqlQuery, SqlParam[] parameters)
        {
            if (true != parameters?.Any(p => p.ReplaceInQuery)) return sqlQuery;

            var values = new Dictionary<string, string>();
            foreach (var p in parameters)
            {
                // the other parameters are not changed, but could contain a name of the replaced one, e.g. P10 and P1
                var name = p.Name.Trim();
                values.TryAdd(name, p.ReplaceInQuery ? p.GetQueryText(this) : name);
            }

            // longer names first; a single pass, because a value could contain a name of another parameter
            var names = values.Keys.OrderByDescending(n => n.Length).Select(Regex.Escape);
            return Regex.Replace(sqlQuery, string.Join("|", names), match => values[match.Value]);
        }

        #region IDisposable Support

        private bool disposedValue = false; // To detect redundant calls

        private void Dispose(bool disposing)
        {
            if (!disposedValue)
            {
                if (disposing)
                {
                    // TODO: dispose managed state (managed objects).
                    DisposeManagedState();
                }

                // TODO: free unmanaged resources (unmanaged objects) and override a finalizer below.
                // TODO: set large fields to null.

                disposedValue = true;
            }
        }

        // This code added to correctly implement the disposable pattern.
        public void Dispose()
        {
            // Do not change this code. Put cleanup code in Dispose(bool disposing) above.
            Dispose(true);
            // TODO: uncomment the following line if the finalizer is overridden above.
            // GC.SuppressFinalize(this);
        }

        protected abstract void DisposeManagedState();

        #endregion

        private NotSupportedException EncryptionNotSupported() => new NotSupportedException(
            $"{Name} does not support encryption of a database.");
    }
}