using A5Soft.DAL.Core.DbSchema.Fluent;
using A5Soft.DAL.Core.MicroOrm;
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace A5Soft.DAL.Core.DbSchema
{
    public abstract class SchemaManagerBase : ISchemaManager
    {
        private readonly ISqlAgent _agent;


        /// <summary>
        /// Gets an id of the concrete SQL implementation, e.g. MySQL, SQLite.
        /// The id is used to make sure that the OrmServiceBase implementation match SqlAgentBase implementation.
        /// </summary>
        public abstract string SqlImplementationId { get; }

        /// <summary>
        /// Gets an instance of an Sql agent to use for queries and statements.
        /// </summary>
        protected ISqlAgent Agent => _agent;


        /// <summary>
        /// Creates a new Orm service.
        /// </summary>
        /// <param name="agent">an instance of an Sql agent to use for queries and statements; its implementation
        /// type should match Orm service implementation type</param>
        protected SchemaManagerBase(ISqlAgent agent)
        {
            _agent = agent ?? throw new ArgumentNullException(nameof(agent));

            if (!_agent.SqlImplementationId.EqualsByConvention(SqlImplementationId))
                throw new ArgumentException($"Sql agent implemention id '{_agent.SqlImplementationId}'" +
                    $" does not match Orm service implementation id '{SqlImplementationId}'.", nameof(agent));

            if (_agent.CurrentDatabase.IsNullOrWhiteSpace()) throw new ArgumentException(
                "SqlAgent has no database assigned.", nameof(agent));
        }


        /// <inheritdoc cref="ISchemaManager.GetDbSchemaAsync"/>
        public abstract Task<Schema> GetDbSchemaAsync(CancellationToken cancellationToken = default);

        #region GetDbSchemaErrorsAsync Implementation

        /// <inheritdoc cref="ISchemaManager.GetDbSchemaErrorsAsync"/>
        public async Task<List<SchemaError>> GetDbSchemaErrorsAsync(Schema gaugeSchema,
            CancellationToken cancellationToken = default)
        {
            if (null == gaugeSchema) throw new ArgumentNullException(nameof(gaugeSchema));
            if (gaugeSchema.Tables.Count < 1) throw new ArgumentException(
                "Gauge database schema is empty.");

            var actualSchema = await GetDbSchemaAsync(cancellationToken)
                .ConfigureAwait(false);

            // repairing the "errors" would drop the version table and the tables of the other apps
            if (FindVersionTable(actualSchema) != null) throw new InvalidOperationException(
                $"Database {Agent.CurrentDatabase} is upgraded by code, use UpgradeDatabaseAsync.");

            return this.GetDbSchemaErrors(gaugeSchema, actualSchema);
        }

        /// <inheritdoc cref="ISchemaManager.GetDbSchemaErrors"/>
        public abstract List<SchemaError> GetDbSchemaErrors(Schema gaugeSchema, Schema actualSchema);

        /// <summary>
        /// Gets a new instance of the SqlSchemaError for a repairable field level error.
        /// </summary>
        /// <param name="errorType">a type of the error (inconsistency)</param>
        /// <param name="description">a description of the error (inconsistency) (must be specified)</param>
        /// <param name="table">the name of the database table which field is inconsistent  (must be specified)</param>
        /// <param name="field">the name of the database field that is inconsistent</param>
        /// <param name="sqlStatementsToRepair">a collection of the SQL statements 
        /// that should be issued to repair the error (must be specified)</param>
        /// <exception cref="ArgumentNullException">Error description is not specified.</exception>
        /// <exception cref="ArgumentNullException">Error table is not specified.</exception>
        /// <exception cref="ArgumentNullException">SQL statements to repair the error is not specified.</exception>
        /// <exception cref="ArgumentException">No SQL statement could be empty.</exception>
        protected SchemaError GetDbSchemaError(SchemaErrorType errorType, string description,
            string table, string field, string[] sqlStatementsToRepair)
        {
            return new SchemaError(errorType, description, table, field, sqlStatementsToRepair);
        }

        /// <summary>
        /// Gets a new instance of the SqlSchemaError for a repairable table level error.
        /// </summary>
        /// <param name="errorType">a type of the error (inconsistency)</param>
        /// <param name="description">a description of the error (inconsistency) (must be specified)</param>
        /// <param name="table">the name of the database table which schema is inconsistent  (must be specified)</param>
        /// <param name="sqlStatementsToRepair">a collection of the SQL statements 
        /// that should be issued to repair the error (must be specified)</param>
        /// <exception cref="ArgumentNullException">Error description is not specified.</exception>
        /// <exception cref="ArgumentNullException">Error table is not specified.</exception>
        /// <exception cref="ArgumentNullException">SQL statements to repair the error is not specified.</exception>
        /// <exception cref="ArgumentException">No SQL statement could be empty.</exception>
        protected SchemaError GetDbSchemaError(SchemaErrorType errorType, string description,
            string table, string[] sqlStatementsToRepair)
        {
            return new SchemaError(errorType, description, table, sqlStatementsToRepair);
        }

        /// <summary>
        /// Gets a new instance of the SqlSchemaError for a repairable database level error.
        /// </summary>
        /// <param name="errorType">a type of the error (inconsistency)</param>
        /// <param name="description">a description of the error (inconsistency) (must be specified)</param>
        /// <param name="sqlStatementsToRepair">a collection of the SQL statements 
        /// that should be issued to repair the error (must be specified)</param>
        /// <exception cref="ArgumentNullException">Error description is not specified.</exception>
        /// <exception cref="ArgumentNullException">Error table is not specified.</exception>
        /// <exception cref="ArgumentNullException">SQL statements to repair the error is not specified.</exception>
        /// <exception cref="ArgumentException">No SQL statement could be empty.</exception>
        protected SchemaError GetDbSchemaError(SchemaErrorType errorType, string description,
            string[] sqlStatementsToRepair)
        {
            return new SchemaError(errorType, description, sqlStatementsToRepair);
        }

        /// <summary>
        /// Gets a new instance of the SqlSchemaError for an unrepairable error.
        /// </summary>
        /// <param name="errorType">a type of the error (inconsistency)</param>
        /// <param name="description">a description of the error (inconsistency) (must be specified)</param>
        /// <param name="table">the name of the database table which field is inconsistent</param>
        /// <param name="field">the name of the database field that is inconsistent</param>
        /// <exception cref="ArgumentNullException">Error description is not specified.</exception>
        protected SchemaError GetUnrepairableDbSchemaError(SchemaErrorType errorType,
            string description, string table, string field)
        {
            return new SchemaError(errorType, description, table, field);
        }

        #endregion

        /// <inheritdoc cref="ISchemaManager.GetCreateDatabaseSql"/>
        public abstract string GetCreateDatabaseSql(Schema schema);

        /// <inheritdoc cref="ISchemaManager.CreateDatabaseAsync"/>
        public abstract Task CreateDatabaseAsync(Schema schema);

        /// <inheritdoc cref="ISchemaManager.InitDatabaseAsync"/>
        public abstract Task InitDatabaseAsync(Schema schema);

        /// <inheritdoc cref="ISchemaManager.DropDatabaseAsync"/>
        public abstract Task DropDatabaseAsync();

        #region Upgrades By Code

        /// <summary>
        /// A name of the reserved table that contains the version of every app (and plugin) that uses the database.
        /// </summary>
        public const string VersionTableName = "db_versions";


        /// <inheritdoc cref="ISchemaManager.GetDatabaseVersionAsync"/>
        public async Task<int?> GetDatabaseVersionAsync(string app, CancellationToken cancellationToken = default)
        {
            CheckApp(app);

            if (!await Agent.DatabaseExistsAsync(cancellationToken).ConfigureAwait(false)
                || await Agent.DatabaseEmptyAsync(cancellationToken).ConfigureAwait(false)) return null;

            try
            {
                var table = await Agent.FetchTableRawAsync(GetSelectVersionStatement(app),
                    null, cancellationToken)
                    .ConfigureAwait(false);

                return table.Rows.Count < 1 ? (int?)null : table.Rows[0].GetInt32(0);
            }
            catch (SqlException ex)
            {
                var schema = await GetDbSchemaAsync(cancellationToken).ConfigureAwait(false);
                if (FindVersionTable(schema) != null) throw;

                throw new InvalidOperationException($"Database {Agent.CurrentDatabase} has tables, but no versions."
                    + " Only a database that was created by UpgradeDatabaseAsync can be upgraded by code.", ex);
            }
        }

        /// <inheritdoc cref="ISchemaManager.UpgradeDatabaseAsync"/>
        public async Task UpgradeDatabaseAsync(string app, IEnumerable<DbUpgrade> upgrades,
            Schema newDatabaseSchema = null, CancellationToken cancellationToken = default)
        {
            CheckApp(app);
            var allUpgrades = GetUpgradesInOrder(upgrades);
            if (allUpgrades.Count < 1 && null == newDatabaseSchema) throw new ArgumentException(
                "There are neither upgrades nor a schema for a new database.", nameof(upgrades));
            if (Agent.IsTransactionInProgress) throw new InvalidOperationException(
                "Cannot upgrade a database while a transaction is in progress.");

            var versionTable = GetVersionTable();
            // first, because an engine that does not support upgrades throws here, i.e. before anything is changed
            var createVersionTable = GetCreateTableStatements(versionTable);

            if (!await Agent.DatabaseExistsAsync(cancellationToken).ConfigureAwait(false))
                await CreateDatabaseAsync(new Schema { Tables = { versionTable } }).ConfigureAwait(false);
            else if (await Agent.DatabaseEmptyAsync(cancellationToken).ConfigureAwait(false))
                await ExecuteUpgradeAsync(createVersionTable.ToArray()).ConfigureAwait(false);

            var version = await GetDatabaseVersionAsync(app, cancellationToken).ConfigureAwait(false);

            if (version > allUpgrades.Count) throw new InvalidOperationException(
                $"The database of {app} has version {version}, but this app only knows version {allUpgrades.Count}.");

            if (null == version && null != newDatabaseSchema)
            {
                await CreateTablesAsync(app, newDatabaseSchema, allUpgrades.Count, cancellationToken)
                    .ConfigureAwait(false);
                return;
            }

            // all of them are described before the first one is executed, so that a mistake is found before any change
            var pending = allUpgrades.Where(u => u.Version > (version ?? 0))
                .Select(u => (u.Version, Changes: new UpgradeBuilder(u.Upgrade)))
                .ToList();

            foreach (var (newVersion, changes) in pending)
            {
                await ExecuteChangesAsync(app, changes, version, newVersion, cancellationToken)
                    .ConfigureAwait(false);
                version = newVersion;
            }
        }

        /// <inheritdoc cref="ISchemaManager.DowngradeDatabaseAsync"/>
        public async Task DowngradeDatabaseAsync(string app, IEnumerable<DbUpgrade> upgrades, int toVersion,
            CancellationToken cancellationToken = default)
        {
            CheckApp(app);
            var allUpgrades = GetUpgradesInOrder(upgrades);
            if (toVersion < 0) throw new ArgumentOutOfRangeException(nameof(toVersion));
            if (Agent.IsTransactionInProgress) throw new InvalidOperationException(
                "Cannot downgrade a database while a transaction is in progress.");

            var version = await GetDatabaseVersionAsync(app, cancellationToken)
                .ConfigureAwait(false)
                ?? throw new InvalidOperationException($"The database does not have a version of {app}.");

            if (version > allUpgrades.Count) throw new InvalidOperationException(
                $"The database of {app} has version {version}, but this app only knows version {allUpgrades.Count}.");
            if (version < toVersion) throw new InvalidOperationException(
                $"The database of {app} has version {version}, which is lower than {toVersion}.");

            // all of them are described before the first one is executed, so that a mistake is found before any change
            var pending = allUpgrades.Where(u => u.Version > toVersion && u.Version <= version)
                .OrderByDescending(u => u.Version)
                .Select(u => (u.Version, Changes: new UpgradeBuilder(u.Downgrade)))
                .ToList();

            foreach (var (oldVersion, changes) in pending)
            {
                await ExecuteChangesAsync(app, changes, oldVersion, oldVersion - 1, cancellationToken)
                    .ConfigureAwait(false);
            }
        }

        private async Task CreateTablesAsync(string app, Schema schema, int version, CancellationToken ct)
        {
            var errors = schema.GetDataErrorsString();
            if (!errors.IsNullOrWhiteSpace()) throw new ArgumentException(errors, nameof(schema));

            // includes the version table and the tables of the other apps
            var actualSchema = await GetDbSchemaAsync(ct)
                .ConfigureAwait(false);
            var existing = schema.Tables.FirstOrDefault(n => actualSchema.Tables.Any(a => a.Name.EqualsByConvention(n.Name)));
            if (null != existing) throw new InvalidOperationException($"Table {existing.Name} of {app} already exists.");

            var statements = schema.GetTablesInCreateOrder()
                .SelectMany(GetCreateTableStatements)
                .ToList();
            statements.Add(GetVersionStatement(app, null, version));

            await ExecuteUpgradeAsync(statements.ToArray())
                .ConfigureAwait(false);
        }

        private async Task ExecuteChangesAsync(string app, UpgradeBuilder changes, int? version, int newVersion,
            CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();

            // read again for every version, because the previous one could have changed the structure by an SQL statement
            var schema = await GetDbSchemaAsync(ct)
                .ConfigureAwait(false);
            schema.Tables.Remove(FindVersionTable(schema));

            List<string> statements;
            try
            {
                statements = changes.GetStatements(this, schema);
            }
            catch (InvalidOperationException ex)
            {
                throw new InvalidOperationException(
                    $"Cannot change the database of {app} to version {newVersion}: {ex.Message}", ex);
            }
            statements.Add(GetVersionStatement(app, version, newVersion));

            await ExecuteUpgradeAsync(statements.ToArray())
                .ConfigureAwait(false);
        }

        /// <summary>
        /// Gets the text of a statement from the SQL dictionary of the agent.
        /// </summary>
        /// <param name="token">a token of the statement</param>
        internal string GetSqlStatement(string token)
        {
            return Agent.GetSqlQuery(token);
        }

        private static List<DbUpgrade> GetUpgradesInOrder(IEnumerable<DbUpgrade> upgrades)
        {
            if (null == upgrades || upgrades.Contains(null)) throw new ArgumentNullException(nameof(upgrades));

            var result = upgrades.OrderBy(u => u.Version).ToList();

            for (int i = 0; i < result.Count; i++)
            {
                if (result[i].Version != i + 1) throw new ArgumentException(
                    $"The versions have to be 1, 2, 3 etc., but {result[i].GetType().Name} has version"
                    + $" {result[i].Version} instead of {i + 1}.", nameof(upgrades));
            }

            return result;
        }

        private static TableSchema GetVersionTable()
        {
            return SchemaFactory.Table(VersionTableName)
                .Field("app").VarChar(100).PrimaryKey()
                .Field("version").Integer()
                .Table;
        }

        private static TableSchema FindVersionTable(Schema schema)
        {
            return schema.Tables.FirstOrDefault(t => t.Name.EqualsByConvention(VersionTableName));
        }

        /// <summary>
        /// The id is written into the statements, therefore only harmless characters are allowed.
        /// </summary>
        private static void CheckApp(string app)
        {
            if (app.IsNullOrWhiteSpace()) throw new ArgumentNullException(nameof(app));
            if (app.Length > 100 || app.Any(c => !char.IsLetterOrDigit(c) && c != '.' && c != '_' && c != '-'))
                throw new ArgumentException($"{app} is not a valid app id: only letters, digits, '.', '_' and '-'"
                    + " are allowed, and at most 100 characters.", nameof(app));
        }

        #endregion

        #region Statements Of The Engine

        // Not abstract, so that an engine without support for upgrades by code still works.

        private NotSupportedException UpgradesNotSupported() => new NotSupportedException(
            $"{GetType().Name} does not support upgrades by code.");

        /// <summary>
        /// Gets a query that returns the version of an app, i.e. one column and no rows if the app does not have a version yet.
        /// </summary>
        /// <param name="app">an id of the app; it only contains letters, digits, '.', '_' and '-'</param>
        protected virtual string GetSelectVersionStatement(string app)
            => $"SELECT version FROM {VersionTableName} WHERE app = '{app}';";

        /// <summary>
        /// Gets a statement that writes the version of an app.
        /// </summary>
        /// <param name="app">an id of the app; it only contains letters, digits, '.', '_' and '-'</param>
        /// <param name="version">a current version; null if the app does not have a version yet</param>
        /// <param name="newVersion">a version to write</param>
        protected virtual string GetVersionStatement(string app, int? version, int newVersion)
            => null == version
                ? $"INSERT INTO {VersionTableName}(app, version) VALUES('{app}', {newVersion});"
                : $"UPDATE {VersionTableName} SET version = {newVersion} WHERE app = '{app}';";

        /// <summary>
        /// Executes the statements of one version, incl. the one that writes the version. Should be overridden if the database
        /// can execute them in one transaction.
        /// </summary>
        /// <param name="statements">statements to execute</param>
        protected virtual Task ExecuteUpgradeAsync(string[] statements) => Agent.ExecuteCommandBatchAsync(statements);

        /// <summary>
        /// Gets statements that create a table with its indexes.
        /// </summary>
        /// <param name="table">a new table</param>
        protected internal virtual List<string> GetCreateTableStatements(TableSchema table)
            => throw UpgradesNotSupported();

        /// <summary>
        /// Gets statements that drop a table.
        /// </summary>
        /// <param name="table">the table as it is before the change</param>
        protected internal virtual List<string> GetDropTableStatements(TableSchema table)
            => throw UpgradesNotSupported();

        /// <summary>
        /// Gets statements that rename a table.
        /// </summary>
        /// <param name="table">the table as it is before the change</param>
        /// <param name="newName">a new name of the table</param>
        protected internal virtual List<string> GetRenameTableStatements(TableSchema table, string newName)
            => throw UpgradesNotSupported();

        /// <summary>
        /// Gets statements that add a field with its index.
        /// </summary>
        /// <param name="table">the table as it is before the change</param>
        /// <param name="newField">a new field</param>
        protected internal virtual List<string> GetAddFieldStatements(TableSchema table, FieldSchema newField)
            => throw UpgradesNotSupported();

        /// <summary>
        /// Gets statements that change the definition of a field; its name and its index stay the same.
        /// </summary>
        /// <param name="table">the table as it is before the change</param>
        /// <param name="field">the field as it is before the change</param>
        /// <param name="newField">the field as it should be after the change</param>
        protected internal virtual List<string> GetAlterFieldStatements(TableSchema table, FieldSchema field, FieldSchema newField)
            => throw UpgradesNotSupported();

        /// <summary>
        /// Gets statements that drop a field with its index.
        /// </summary>
        /// <param name="table">the table as it is before the change</param>
        /// <param name="field">the field as it is before the change</param>
        protected internal virtual List<string> GetDropFieldStatements(TableSchema table, FieldSchema field)
            => throw UpgradesNotSupported();

        /// <summary>
        /// Gets statements that rename a field.
        /// </summary>
        /// <param name="table">the table as it is before the change</param>
        /// <param name="field">the field as it is before the change</param>
        /// <param name="newName">a new name of the field</param>
        protected internal virtual List<string> GetRenameFieldStatements(TableSchema table, FieldSchema field, string newName)
            => throw UpgradesNotSupported();

        /// <summary>
        /// Gets statements that add an index or a foreign key to a field.
        /// </summary>
        /// <param name="table">the table as it is before the change</param>
        /// <param name="newField">the field with its new index</param>
        protected internal virtual List<string> GetAddIndexStatements(TableSchema table, FieldSchema newField)
            => throw UpgradesNotSupported();

        /// <summary>
        /// Gets statements that drop the index or the foreign key of a field.
        /// </summary>
        /// <param name="table">the table as it is before the change</param>
        /// <param name="field">the field as it is before the change</param>
        protected internal virtual List<string> GetDropIndexStatements(TableSchema table, FieldSchema field)
            => throw UpgradesNotSupported();

        #endregion

        #region Database Cloning Methods

        /// <inheritdoc cref="ISchemaManager.CloneDatabaseAsync"/>
        public async Task CloneDatabaseAsync(SchemaManagerBase cloneManager, Schema schemaToUse,
            IProgress<CloneProgressArgs> progress = null, CancellationToken ct = default)
        {
            if (null == cloneManager) throw new ArgumentNullException(nameof(cloneManager));
            if (null == schemaToUse && !IsActualSchemaComplete
                && !SqlImplementationId.EqualsByConvention(cloneManager.SqlImplementationId))
                throw new ArgumentNullException(nameof(schemaToUse), $"{Agent.Name} does not store the whole structure, e.g."
                    + " the number of decimals, i.e. the amounts would be rounded to whole numbers. Use the schema of the app.");

            progress?.Report(new CloneProgressArgs(CloneProgressArgs.Stage.FetchingSchema, 
                string.Empty, 0));

            if (null == schemaToUse)
                schemaToUse = await GetDbSchemaAsync(ct).ConfigureAwait(false);

            if (CloneCanceled(progress, ct)) ct.ThrowIfCancellationRequested();

            progress?.Report(new CloneProgressArgs(CloneProgressArgs.Stage.CreatingSchema, 
                string.Empty, 0));

            await cloneManager.CreateDatabaseAsync(schemaToUse).ConfigureAwait(false);

            if (CloneCanceled(progress, ct)) ct.ThrowIfCancellationRequested();

            await cloneManager.Agent.ExecuteInTransactionAsync(async () =>
            {
                await cloneManager.DisableForeignKeysForCurrentTransactionAsync()
                    .ConfigureAwait(false);
                await CopyData(schemaToUse, cloneManager, progress, ct)
                    .ConfigureAwait(false);
                // otherwise the rows that are copied already would be committed as if they were a complete copy
                ct.ThrowIfCancellationRequested();
            }, ct).ConfigureAwait(false);

            progress?.Report(new CloneProgressArgs(CloneProgressArgs.Stage.Completed, string.Empty, 100));
        }

        /// <summary>
        /// Gets a value indicating whether <see cref="GetDbSchemaAsync"/> returns everything that is needed to create
        /// the same tables in a database of another engine. By default true.
        /// </summary>
        protected virtual bool IsActualSchemaComplete => true;

        protected static bool CloneCanceled(IProgress<CloneProgressArgs> progress, CancellationToken ct)
        {
            if (ct.IsCancellationRequested)
            {
                progress?.Report(new CloneProgressArgs(CloneProgressArgs.Stage.Canceled, 
                    string.Empty, 100));
                return true;
            }
            return false;
        }

        /// <summary>
        /// Copies table data from the current SqlAgent instance to the target SqlAgent instance.
        /// </summary>
        /// <param name="schema">a schema of the database to copy the data</param>
        /// <param name="targetManager">the target Sql schema manager to copy the data to</param>
        /// <remarks>Required for <see cref="CloneDatabaseAsync">CloneDatabaseAsync</see> infrastructure.
        /// Basically iterates tables, selects data, creates an ILightDataReader for the table and passes it to the
        /// <see cref="InsertTableDataAsync">InsertTableData</see> method of the target SqlAgent.</remarks>
        protected virtual async Task CopyData(Schema schema, SchemaManagerBase targetManager,
            IProgress<CloneProgressArgs> progress, CancellationToken ct)
        {
            if (null == schema) throw new ArgumentNullException(nameof(schema));
            if (null == targetManager) throw new ArgumentNullException(nameof(targetManager));

            // reading a large table could take longer than any other query
            var agent = Agent.GetCopy();
            agent.QueryTimeOut = 0;

            // referenced tables first, because not all the databases can switch off foreign keys
            var tables = schema.GetTablesInCreateOrder();

            // all the tables are read as they were at the same moment, otherwise e.g. the lines of a document
            // that is saved in the meantime would be copied without the document
            await agent.ExecuteInTransactionAsync(async () =>
            {
                progress?.Report(new CloneProgressArgs(CloneProgressArgs.Stage.FetchingRowCount, string.Empty, 0));

                long totalRowCount = 0;
                foreach (var table in tables)
                {
                    var count = await agent.FetchTableRawAsync(GetSelectRowCountStatement(table), null, ct)
                        .ConfigureAwait(false);
                    totalRowCount += count.Rows[0].GetInt64(0);
                    if (CloneCanceled(progress, ct)) return;
                }

                long currentRow = 0;
                foreach (var table in tables)
                {
                    var currentProgress = totalRowCount > 0 ? (int)(100 * currentRow / totalRowCount) : 0;

                    var reader = await agent.GetReaderRawAsync(GetSelectRowsStatement(table), null, ct)
                        .ConfigureAwait(false);
                    try
                    {
                        currentRow = await CallInsertTableDataAsync(targetManager, table, reader, totalRowCount,
                            currentRow, currentProgress, progress, ct)
                            .ConfigureAwait(false);
                    }
                    finally
                    {
                        await reader.CloseAsync().ConfigureAwait(false);
                    }

                    if (currentRow < 0) return;
                }
            }, ct).ConfigureAwait(false);
        }

        /// <summary>
        /// Disables foreign key checks for the current transaction.
        /// </summary>
        /// <remarks>Required for <see cref="CloneDatabaseAsync">CloneDatabaseAsync</see> infrastructure.</remarks>
        protected abstract Task DisableForeignKeysForCurrentTransactionAsync();

        /// <summary>
        /// Invokes protected <see cref="InsertTableDataAsync">InsertTableDataAsync</see>
        /// method on target SqlAgent. Used to bypass cross instance protected method
        /// access limitation.
        /// </summary>
        /// <param name="target">the SqlAgent to invoke the <see cref="InsertTableDataAsync">InsertTableDataAsync</see>
        /// method on</param>
        /// <param name="table">a schema of the table to insert the data to</param>
        /// <param name="reader">a reader to read the table data from</param>
        /// <remarks>Required for <see cref="CloneDatabaseAsync">CloneDatabaseAsync</see> infrastructure.
        /// The insert is performed using a transaction that is already initiated by the 
        /// <see cref="CloneDatabaseAsync">CloneDatabaseAsync</see>.</remarks>
        protected static Task<long> CallInsertTableDataAsync(SchemaManagerBase target, TableSchema table,
            ILightDataReader reader, long totalRowCount, long currentRow, int currentProgress,
            IProgress<CloneProgressArgs> progress, CancellationToken ct)
        {
            return target.InsertTableDataAsync(table, reader, totalRowCount, currentRow, currentProgress, progress, ct);
        }

        /// <summary>
        /// Inserts table data from the reader to the current SqlAgent instance,
        /// </summary>
        /// <param name="table">a schema of the table to insert the data to</param>
        /// <param name="reader">a reader to read the table data from.</param>
        /// <remarks>Required for <see cref="CloneDatabaseAsync">CloneDatabaseAsync</see> infrastructure.
        /// The insert is performed using a transaction that is already initiated by the 
        /// <see cref="CloneDatabaseAsync">CloneDatabaseAsync</see>.</remarks>
        protected virtual async Task<long> InsertTableDataAsync(TableSchema table, ILightDataReader reader,
            long totalRowCount, long currentRow, int currentProgress, IProgress<CloneProgressArgs> progress,
            CancellationToken ct)
        {
            if (null == table) throw new ArgumentNullException(nameof(table));
            if (null == reader) throw new ArgumentNullException(nameof(reader));

            var values = new List<object>(); // of all the rows that are not inserted yet
            var rowCount = 0;
            var size = 0L;
            string[] names = null;
            string statement = null;

            async Task InsertAsync()
            {
                // the same for all the inserts, except for the last one or those with large values
                if (names?.Length != values.Count)
                {
                    names = Enumerable.Range(0, values.Count).Select(i => $"P{i}").ToArray();
                    statement = GetInsertRowsStatement(table, names.Select(n => Agent.ParameterPrefix + n).ToArray());
                }

                await Agent.ExecuteCommandRawAsync(statement, values.Select((v, i) => SqlParam.Create(names[i], v)).ToArray())
                    .ConfigureAwait(false);

                currentRow += rowCount;
                values.Clear();
                rowCount = 0;
                size = 0;

                var newProgress = totalRowCount > 0 ? (int)(100 * currentRow / totalRowCount) : 0;
                if (newProgress > currentProgress)
                {
                    currentProgress = newProgress;
                    progress?.Report(new CloneProgressArgs(CloneProgressArgs.Stage.CopyingData, table.Name, currentProgress));
                }
            }

            while (await reader.ReadAsync().ConfigureAwait(false))
            {
                var row = new object[table.Fields.Count];
                var rowSize = 0L;
                for (int i = 0; i < row.Length; i++)
                {
                    row[i] = reader.GetValue(i);
                    // a field of type Time; as a TimeSpan it would be saved as ticks
                    if (row[i] is TimeSpan time) row[i] =
                        $"{(time < TimeSpan.Zero ? "-" : "")}{Math.Floor(Math.Abs(time.TotalHours))}:{time:mm\\:ss}";
                    rowSize += (row[i] as string)?.Length ?? (row[i] as byte[])?.Length ?? 0;
                }

                // a row with a large value goes alone, because databases limit the size of a statement
                if (rowCount > 0 && (rowCount >= RowsPerInsert || size + rowSize > MaxInsertSize))
                {
                    await InsertAsync().ConfigureAwait(false);
                    if (CloneCanceled(progress, ct)) return -1;
                }

                values.AddRange(row);
                rowCount += 1;
                size += rowSize;
            }

            if (rowCount > 0) await InsertAsync().ConfigureAwait(false);
            if (CloneCanceled(progress, ct)) return -1;

            return currentRow;
        }

        /// <summary>
        /// Total length of the texts and the binary data in a single insert statement, unless a single row is larger.
        /// </summary>
        private const int MaxInsertSize = 500000;

        /// <summary>
        /// Gets a number of rows to insert by a single statement when cloning a database. Override it, if the database
        /// supports more than one, which is a lot faster.
        /// </summary>
        protected virtual int RowsPerInsert => 1;

        /// <summary>
        /// Gets a query for the number of rows in the table. Used to clone a database.
        /// </summary>
        /// <param name="table">a schema of the table</param>
        protected virtual string GetSelectRowCountStatement(TableSchema table)
            => $"SELECT COUNT(*) FROM {Agent.QuoteName(table.Name)}";

        /// <summary>
        /// Gets a query for all the rows of the table. Used to clone a database.
        /// </summary>
        /// <param name="table">a schema of the table; the fields should be selected in the same order</param>
        protected virtual string GetSelectRowsStatement(TableSchema table)
            => $"SELECT {string.Join(", ", table.Fields.Select(f => Agent.QuoteName(f.Name)))} FROM {Agent.QuoteName(table.Name)}";

        /// <summary>
        /// Gets a statement that inserts one or more rows, see <see cref="RowsPerInsert"/>. Used to clone a database.
        /// </summary>
        /// <param name="table">a schema of the table</param>
        /// <param name="parameters">parameters (including the prefix) for all the fields of the first row,
        /// then for those of the second one etc.</param>
        protected virtual string GetInsertRowsStatement(TableSchema table, string[] parameters)
        {
            var fieldCount = table.Fields.Count;
            var rows = Enumerable.Range(0, parameters.Length / fieldCount)
                .Select(r => $"({string.Join(", ", parameters, r * fieldCount, fieldCount)})");

            return $"INSERT INTO {Agent.QuoteName(table.Name)}({string.Join(", ", table.Fields.Select(f => Agent.QuoteName(f.Name)))})"
                + $" VALUES{string.Join(", ", rows)}";
        }

        private static readonly string[] ParamLetters = new string[]{"A", "B", "C", "D", "E",
            "F", "G", "H", "I", "J", "K", "L", "M", "N", "O", "Q", "P", "R", "S", "T", "U", "V", "Z", "W"};
        private static List<string> _paramDictionary = null;

        /// <summary>
        /// Gets a parameter name for a parameter at the index (position) specified.
        /// </summary>
        /// <param name="index">the zero based index (position) of the parameter</param>
        /// <remarks>Infrastructure for insert statement generation.</remarks>
        protected static string GetParameterName(int index)
        {
            if (index < 0 || index + 1 > 400)
                throw new IndexOutOfRangeException();

            if (null == _paramDictionary)
            {
                // assigned when it is complete, because other threads could already be reading it
                var names = new List<string>();
                for (int i = 1; i <= 400; i++)
                {
                    names.Add(ParamLetters[(int)Math.Ceiling((i / 24.0) - 1)]
                        + ParamLetters[i - (int)(Math.Ceiling((i / 24.0) - 1) * 24 + 1)]);
                }
                names.Remove("AS");
                names.Remove("BY");
                names.Remove("IF");
                names.Remove("IN");
                names.Remove("IS");
                names.Remove("ON");
                names.Remove("OR");
                names.Remove("TO");

                _paramDictionary = names;
            }

            return _paramDictionary[index];
        }

        #endregion
    }
}
