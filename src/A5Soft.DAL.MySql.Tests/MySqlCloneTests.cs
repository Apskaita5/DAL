using A5Soft.DAL.MySql.Test.Entities;
using A5Soft.DAL.MySql.Test.Infrastructure;
using A5Soft.DAL.SQLite;
using FluentAssertions;
using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace A5Soft.DAL.MySql.Test
{
    /// <summary>
    /// Clones between the engines are tested here, because they also need a server.
    /// </summary>
    public class MySqlCloneTests
    {
        [DatabaseFact]
        public async Task Database_can_be_cloned_to_SQLite()
        {
            await using var source = TestDatabase.Describe();
            await using var target = DescribeSqlite();

            await CloneTests.ShouldCloneAsync(source, target);
        }

        [DatabaseFact]
        public async Task Database_can_be_cloned_from_SQLite()
        {
            await using var source = DescribeSqlite();
            await using var target = TestDatabase.Describe();

            await CloneTests.ShouldCloneAsync(source, target);
        }

        [DatabaseFact]
        public async Task Sqlite_does_not_know_the_decimals_of_its_fields()
        {
            await using var source = DescribeSqlite();
            await using var target = TestDatabase.Describe();
            await source.SchemaManager.CreateDatabaseAsync(TestDatabase.GetSchema());

            // would round the amounts to whole numbers
            await source.Invoking(s => CloneTests.CloneAsync(s, target, null)).Should().ThrowAsync<ArgumentNullException>();
            (await target.Agent.DatabaseExistsAsync()).Should().BeFalse();
        }

        [DatabaseFact]
        public async Task Clone_is_consistent_while_somebody_saves()
        {
            await using var source = await TestDatabase.CreateAsync();
            await using var target = TestDatabase.Describe();
            await source.Agent.ExecuteInTransactionAsync(async () =>
            {
                for (int i = 0; i < 1000; i++) await source.Orm.ExecuteInsertAsync(Invoice.Create(i.ToString(), "a"));
            });
            using var cancellation = new CancellationTokenSource();
            var saving = Task.Run(async () =>
            {
                for (int i = 1000; !cancellation.IsCancellationRequested; i++)
                    await source.Orm.ExecuteInsertAsync(Invoice.Create(i.ToString(), "a"));
            });

            await CloneTests.CloneAsync(source, target, TestDatabase.GetSchema());
            cancellation.Cancel();
            await saving;

            (await target.FetchNumberAsync("SELECT COUNT(*) FROM invoices")).Should()
                .Be(await target.FetchNumberAsync("SELECT COUNT(*) FROM invoice_lines"));
        }


        private static TestDatabase DescribeSqlite()
        {
            var file = Path.Combine(Path.GetTempPath(), "dal_test_" + Guid.NewGuid().ToString("N") + ".db");
            var queries = new TestSqlDictionary();
            return new TestDatabase(new SqliteAgent(string.Empty, file, queries), queries);
        }
    }
}
