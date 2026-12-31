using A5Soft.DAL.Core;
using A5Soft.DAL.Core.DbSchema;
using A5Soft.DAL.Core.DbSchema.Fluent;
using A5Soft.DAL.Core.MicroOrm;
using A5Soft.DAL.SQLite.Test.Entities;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace A5Soft.DAL.SQLite.Test.Infrastructure
{
    /// <summary>
    /// A database with a unique name that is dropped after the test.
    /// </summary>
    public sealed class TestDatabase : IAsyncDisposable
    {
        private static readonly Dictionary<Type, Type> _maps = GetMaps();


        public TestDatabase(ISqlAgent agent, TestSqlDictionary queries)
        {
            Agent = agent;
            Queries = queries;
            SchemaManager = agent.GetDefaultSchemaManager();
            Orm = agent.GetDefaultOrmService(_maps, new ClientLookupResolver());
        }


        public TestSqlDictionary Queries { get; }

        public ISqlAgent Agent { get; }

        public ISchemaManager SchemaManager { get; }

        public IOrmService Orm { get; }


        /// <summary>
        /// Gets a database that does not exist yet.
        /// </summary>
        public static TestDatabase Describe()
        {
            var queries = new TestSqlDictionary();
            var file = Path.Combine(Path.GetTempPath(), "dal_test_" + Guid.NewGuid().ToString("N") + ".db");
            return new TestDatabase(new SqliteAgent(string.Empty, file, queries), queries);
        }

        /// <summary>
        /// Creates a database with the tables of <see cref="TestTables"/>.
        /// </summary>
        public static async Task<TestDatabase> CreateAsync()
        {
            var result = Describe();
            await result.SchemaManager.CreateDatabaseAsync(GetSchema());
            return result;
        }

        public static Schema GetSchema() => SchemaFactory.FindSchema(typeof(TestTables).Assembly);

        /// <summary>
        /// Upgrades the database to the last one of the versions.
        /// </summary>
        public Task UpgradeAsync(params Action<UpgradeBuilder>[] versions)
        {
            return SchemaManager.UpgradeDatabaseAsync("app",
                versions.Select((upgrade, i) => new TestUpgrade(i + 1, upgrade)));
        }

        /// <summary>
        /// Executes a statement. Write parameters as ?Name, they are changed to the prefix of the engine.
        /// </summary>
        public Task<int> ExecuteAsync(string sql, params SqlParam[] parameters)
        {
            return Agent.ExecuteCommandRawAsync(sql.Replace("?", Agent.ParameterPrefix), parameters);
        }

        /// <summary>
        /// Gets the rows as texts, e.g. "1,a", "2,null".
        /// </summary>
        public async Task<List<string>> FetchRowsAsync(string sql)
        {
            var table = await Agent.FetchTableRawAsync(sql, null);

            return table.Rows.Select(row => string.Join(",", Enumerable.Range(0, table.Columns.Count)
                .Select(i => row.IsNull(i) ? "null" : Convert.ToString(row.GetValue(i), CultureInfo.InvariantCulture))))
                .ToList();
        }

        /// <summary>
        /// Gets a number, e.g. of a COUNT.
        /// </summary>
        public async Task<int> FetchNumberAsync(string sql)
        {
            return (await Agent.FetchTableRawAsync(sql, null)).Rows[0].GetInt32(0);
        }

        public async ValueTask DisposeAsync()
        {
            if (await Agent.DatabaseExistsAsync()) await SchemaManager.DropDatabaseAsync();
        }


        private static Dictionary<Type, Type> GetMaps()
        {
            var result = MapFactory.FindMaps(typeof(TestDatabase).Assembly);
            result.Add(typeof(ClassicClient), typeof(ClassicClientMap));
            result.Add(typeof(ClassicAddress), typeof(ClassicAddressMap));
            return result;
        }
    }
}
