using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using A5Soft.DAL.Core.DbSchema;
using A5Soft.DAL.Core.DbSchema.Fluent;

namespace A5Soft.DAL.Core
{
    /// <summary>
    /// an abstraction for database schema manager for DI
    /// </summary>
    public interface ISchemaManager
    {
        /// <summary>
        /// Gets a <see cref="Schema">Schema</see> instance (a canonical database description) 
        /// for the current database.
        /// </summary>
        /// <param name="cancellationToken">a cancellation token (if any)</param>
        Task<Schema> GetDbSchemaAsync(CancellationToken cancellationToken = default);

        /// <summary>
        /// Compares the current database definition to the gauge definition
        /// and returns a list of DbSchema errors, i.e. inconsistencies found 
        /// and SQL statements to repair them.
        /// </summary>
        /// <param name="gaugeSchema">the gauge database schema to test for the errors against</param>
        /// <param name="cancellationToken">a cancellation token (if any)</param>
        /// <exception cref="ArgumentNullException">gauge database schema is not specified</exception>
        Task<List<SchemaError>> GetDbSchemaErrorsAsync(Schema gaugeSchema,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Compares the actualSchema definition to the gaugeSchema definition and returns
        /// a list of DbSchema errors, i.e. inconsistencies found and SQL statements to repair them.
        /// </summary>
        /// <param name="gaugeSchema">the gauge schema definition to compare the actualSchema against</param>
        /// <param name="actualSchema">the schema to check for inconsistencies (and repair)</param>
        List<SchemaError> GetDbSchemaErrors(Schema gaugeSchema, Schema actualSchema);

        /// <summary>
        /// Gets an SQL script to create a database for the dbSchema specified.
        /// </summary>
        /// <param name="dbSchema">the database schema to get the create database script for</param>
        string GetCreateDatabaseSql(Schema dbSchema);

        /// <summary>
        /// Creates a new database using DbSchema.
        /// </summary>
        /// <param name="dbSchema">a DbSchema to use for the new database</param>
        /// <exception cref="Exception">The <see cref="ISqlAgent.CurrentDatabase"/> already exists.</exception>
        Task CreateDatabaseAsync(Schema dbSchema);

        /// <summary>
        /// Initializes a database using DbSchema, i.e.:
        /// - creates a database if it does not exist;
        /// - creates tables if it is empty;
        /// - checks and fixed schema errors otherwise.
        /// </summary>
        /// <param name="dbSchema">a DbSchema to use for the database initialization</param>
        /// <remarks>Everything that the schema does not describe is dropped together with its data, i.e. the schema should
        /// contain the tables of all the plugins, the database should not contain any tables of other apps, and an older
        /// version of the app should not use a newer database. Otherwise use <see cref="UpgradeDatabaseAsync"/>.</remarks>
        Task InitDatabaseAsync(Schema dbSchema);

        /// <summary>
        /// Drops (deletes) the current database.
        /// </summary>
        Task DropDatabaseAsync();

        /// <summary>
        /// Gets the version of the database for an app (or a plugin), see <see cref="UpgradeDatabaseAsync"/>.
        /// </summary>
        /// <param name="app">an id of the app (or the plugin)</param>
        /// <param name="cancellationToken">a cancellation token (if any)</param>
        /// <returns>null if the database does not exist, is empty or is not used by the app yet</returns>
        /// <exception cref="InvalidOperationException">The database was not created by UpgradeDatabaseAsync.</exception>
        Task<int?> GetDatabaseVersionAsync(string app, CancellationToken cancellationToken = default);

        /// <summary>
        /// Creates a database or upgrades it to the latest version by code.
        /// </summary>
        /// <param name="app">an id of the app; if there are plugins, call the method for the app first
        /// and then for every plugin with the id, the upgrades and the schema of the plugin</param>
        /// <param name="upgrades">all the upgrades, i.e. the versions 1, 2, 3 etc.</param>
        /// <param name="newDatabaseSchema">the current structure, see the remarks</param>
        /// <param name="cancellationToken">a cancellation token (if any)</param>
        /// <remarks>
        /// <para>There are two ways to create the tables. They are mutually exclusive: choose one of them for the first version
        /// of the app (or the plugin) and never change it.</para>
        /// <para>1. Without newDatabaseSchema: all the upgrades are executed, i.e. version 1 creates the first tables.</para>
        /// <para>2. With newDatabaseSchema: a new database is created from it and gets the latest version. The upgrades are only
        /// executed for the existing databases, i.e. version 1 is the first change after the first release, and a database
        /// without any upgrades has version 0. Every change has to be made in both places.</para>
        /// <para>A database that is upgraded by code cannot be upgraded by <see cref="InitDatabaseAsync"/>, and vice versa.</para>
        /// <para>Not all the databases can roll back changes of the structure (e.g. MySql cannot). If an upgrade fails there,
        /// a part of it remains. Therefore make a backup and keep the upgrades small.</para>
        /// <para>If several instances of the app start at the same time, only one of them upgrades the database. The others wait
        /// for it (MySql) or get an exception and do not change anything, i.e. have to be started again (SQLite).</para>
        /// </remarks>
        /// <exception cref="InvalidOperationException">The database is newer than the app, or it was not created by this
        /// method, or an upgrade does not match the actual structure.</exception>
        /// <exception cref="NotSupportedException">The engine does not support upgrades by code.</exception>
        Task UpgradeDatabaseAsync(string app, IEnumerable<DbUpgrade> upgrades, Schema newDatabaseSchema = null,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Downgrades a database that was created by <see cref="UpgradeDatabaseAsync"/>. It has to be done by the newer app,
        /// because the older one does not know the changes.
        /// </summary>
        /// <param name="app">an id of the app (or the plugin)</param>
        /// <param name="upgrades">all the upgrades, i.e. the versions 1, 2, 3 etc.</param>
        /// <param name="toVersion">a version to downgrade to</param>
        /// <param name="cancellationToken">a cancellation token (if any)</param>
        /// <exception cref="NotSupportedException">One of the versions cannot be downgraded; nothing is changed.</exception>
        Task DowngradeDatabaseAsync(string app, IEnumerable<DbUpgrade> upgrades, int toVersion,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Creates a clone of the database using another SqlAgent.
        /// </summary>
        /// <param name="cloneManager">an SQL schema manager to use when creating clone database</param>
        /// <param name="schemaToUse">a database schema to use (enforce), if null the schema is read from the database cloned;
        /// required when an SQLite database is cloned to another engine, because SQLite does not store e.g. the decimals</param>
        /// <param name="ct">a cancellation token (if any)</param>
        /// <param name="progress">a progress callback (if any)</param>
        /// <exception cref="OperationCanceledException">The clone is cancelled. The new database stays, but without any
        /// rows.</exception>
        /// <remarks>All the tables are read in one transaction, i.e. as they were at the same moment. An SQLite database can be
        /// read by the others in the meantime, but not changed.</remarks>
        Task CloneDatabaseAsync(SchemaManagerBase cloneManager, Schema schemaToUse,
            IProgress<CloneProgressArgs> progress = null, CancellationToken ct = default);
    }
}
