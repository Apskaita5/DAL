using A5Soft.DAL.Core;
using A5Soft.DAL.Core.DbSchema.Fluent;
using A5Soft.DAL.SQLite.Test.Entities;
using A5Soft.DAL.SQLite.Test.Infrastructure;
using FluentAssertions;
using System;
using System.Diagnostics;
using System.Threading.Tasks;
using Xunit;

namespace A5Soft.DAL.SQLite.Test
{
    /// <summary>
    /// What only SQLite does.
    /// </summary>
    public class SqliteAgentTests
    {
        private const string OtherObjectsQuery =
            "SELECT name FROM sqlite_master WHERE type IN ('index', 'trigger') AND sql IS NOT NULL ORDER BY name";


        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task Password_can_be_added_changed_and_dropped(bool useWal)
        {
            await using var db = await TestDatabase.CreateAsync();
            if (useWal) await db.Agent.FetchTableRawAsync("PRAGMA journal_mode = WAL", null);
            await db.Orm.ExecuteInsertAsync(Invoice.Create("1"));

            await db.Agent.AddPasswordAsync("first");
            await ShouldOpenAsync(db, "first");
            (await db.Agent.DatabaseEncryptedAsync()).Should().BeTrue();

            await db.Agent.ChangePasswordAsync("sec'ond");
            await ShouldOpenAsync(db, "sec'ond");
            (await GetAgent(db, "first").Invoking(a => a.FetchTableRawAsync("SELECT * FROM invoices", null)).Should()
                .ThrowAsync<SqlException>()).Which.Kind.Should().Be(SqlErrorKind.AccessDenied);

            await db.Agent.DropPasswordAsync();
            await ShouldOpenAsync(db, null);
            (await db.Agent.DatabaseEncryptedAsync()).Should().BeFalse();
        }

        [Fact]
        public async Task Password_is_not_changed_while_somebody_reads()
        {
            await using var db = await TestDatabase.CreateAsync();
            await db.Agent.FetchTableRawAsync("PRAGMA journal_mode = WAL", null);
            await db.Orm.ExecuteInsertAsync(Invoice.Create("1"));
            db.Agent.QueryTimeOut = 1000;

            await using (var reader = await GetAgent(db, null).GetReaderRawAsync("SELECT * FROM invoices", null))
            {
                await reader.ReadAsync();
                (await db.Agent.Invoking(a => a.AddPasswordAsync("first")).Should()
                    .ThrowAsync<SqlTransientException>()).Which.Kind.Should().Be(SqlErrorKind.Locked);
            }

            await ShouldOpenAsync(db, null);
        }

        [Fact]
        public async Task Locked_database_is_a_temporary_error_after_the_timeout()
        {
            await using var db = await TestDatabase.CreateAsync();
            var other = GetAgent(db, null);
            other.QueryTimeOut = 1000;
            var elapsed = new Stopwatch();

            await db.Agent.ExecuteInTransactionAsync(async () =>
            {
                await db.Orm.ExecuteInsertAsync(Invoice.Create("1"));
                elapsed.Start();
                var error = (await other.Invoking(a => a.ExecuteInTransactionAsync(() => a.ExecuteCommandRawAsync(
                        "DELETE FROM invoices", null))).Should().ThrowAsync<SqlTransientException>()).Which;
                elapsed.Stop();
                error.Kind.Should().Be(SqlErrorKind.Locked);
                error.RetryAfter.Should().BePositive();
            });

            // the default of the provider is 30 s
            elapsed.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(10));
        }

        [Fact]
        public async Task Changed_table_keeps_what_the_schema_cannot_describe()
        {
            await using var db = TestDatabase.Describe();
            db.Queries["Index"] = "CREATE UNIQUE INDEX two_fields ON invoices(series, number)";
            db.Queries["PartIndex"] = "CREATE INDEX a_part ON invoices(number) WHERE number > 5";
            db.Queries["IgnoreCase"] = "CREATE UNIQUE INDEX ignore_case ON invoices(series COLLATE NOCASE)";
            db.Queries["Trigger"] = "CREATE TRIGGER on_insert AFTER INSERT ON invoices BEGIN SELECT 1; END";
            Action<UpgradeBuilder> version1 = d => d.CreateTable("invoices", t => t
                    .Field("id").Integer().PrimaryKey().Field("series").VarChar(5).Field("number").Integer())
                .ExecuteSql("Index").ExecuteSql("PartIndex").ExecuteSql("IgnoreCase").ExecuteSql("Trigger");
            await db.UpgradeAsync(version1);
            var expected = await db.FetchRowsAsync(OtherObjectsQuery);
            expected.Should().HaveCount(4);

            // SQLite cannot change a field, i.e. the table is replaced by a new one
            await db.UpgradeAsync(version1, d => d.AlterField("invoices", "series", f => f.VarChar(9).Nullable()));

            (await db.FetchRowsAsync(OtherObjectsQuery)).Should().Equal(expected);
        }

        [Fact]
        public async Task Failed_upgrade_does_not_change_anything()
        {
            await using var db = TestDatabase.Describe();
            Action<UpgradeBuilder> version1 = d => d
                .CreateTable("parents", t => t.Field("id").Integer().PrimaryKey().Field("name").VarChar(5).Nullable())
                .CreateTable("children", t => t.Field("id").Integer().PrimaryKey()
                    .Field("parent_id").Integer().ForeignKey("parents", "id"));
            await db.UpgradeAsync(version1);
            await db.ExecuteAsync("INSERT INTO parents(id) VALUES(1)");
            var expected = await db.FetchRowsAsync("SELECT sql FROM sqlite_master ORDER BY name");

            // the name of the row is null, i.e. it cannot be copied to the new table
            await db.Invoking(d => d.UpgradeAsync(version1, b => b.AlterField("parents", "name", f => f.VarChar(5))))
                .Should().ThrowAsync<SqlException>();
            (await db.FetchRowsAsync("SELECT sql FROM sqlite_master ORDER BY name")).Should().Equal(expected);

            // the connection of the failed upgrade had other settings, a rename would not change the foreign key
            await db.UpgradeAsync(version1, d => d.RenameTable("parents", "others"));
            await db.ExecuteAsync("INSERT INTO children(id, parent_id) VALUES(1, 1)");
        }

        [Fact]
        public void Database_in_memory_is_refused()
        {
            FluentActions.Invoking(() => new SqliteAgent(string.Empty, ":memory:", null)).Should()
                .Throw<NotSupportedException>();
        }

        [Fact]
        public async Task Decimal_parameter_is_compared_as_a_number()
        {
            await using var db = await TestDatabase.CreateAsync();
            await db.Orm.ExecuteInsertAsync(Invoice.Create("1", "a", "b"));

            // the provider sends decimals as texts, and any text is greater than any number
            var actual = await db.Agent.FetchTableRawAsync(
                "SELECT SUM(amount) FROM invoice_lines HAVING SUM(amount) > $Limit", new[] { SqlParam.Create("Limit", 2.5m) });

            actual.Rows.Should().HaveCount(1);
        }

        [Theory]
        [InlineData(0, false)]
        [InlineData(32, true)]
        public async Task Cache_size_is_what_a_transaction_can_change_without_locking_the_file(int cacheSize, bool isReadable)
        {
            await using var db = await TestDatabase.CreateAsync();
            var agent = new SqliteAgent(string.Empty, db.Agent.CurrentDatabase, null)
            {
                CacheSize = cacheSize,
                QueryTimeOut = 1000
            };
            var error = SqlErrorKind.Other;

            await agent.ExecuteInTransactionAsync(async () =>
            {
                // about 5 MB
                for (int i = 0; i < 1000; i++)
                    await agent.ExecuteCommandRawAsync($"INSERT INTO invoices(id, number) VALUES('{i}', $Number)",
                        new[] { SqlParam.Create("Number", i + new string('x', 2500)) });
                try
                {
                    await agent.FetchOutsideTransactionAsync(() => agent.FetchTableRawAsync("SELECT * FROM clients", null));
                }
                catch (SqlTransientException ex)
                {
                    error = ex.Kind;
                }
            });

            error.Should().Be(isReadable ? SqlErrorKind.Other : SqlErrorKind.Locked);
        }

        [Fact]
        public async Task Health_tells_how_many_pages_were_found_in_the_cache_since_the_last_check()
        {
            await using var db = await TestDatabase.CreateAsync();
            await db.Agent.GetServerHealthAsync();
            for (int i = 0; i < 100; i++) await db.FetchRowsAsync("SELECT * FROM invoices");

            var actual = await db.Agent.GetServerHealthAsync();

            actual.HealthStatus.Should().Be(HealthCheckState.Ok);
            actual.Details.Should().Match("SQLite v. *. File 0.* MB, WAL 0.0 MB. Memory *. Pages read *, found in the cache *");
            var pages = int.Parse(actual.Details.Split("Pages read ")[1].Split(',')[0]);
            pages.Should().BeInRange(100, 1000);
        }

        [Fact]
        public void Copy_has_the_same_cache_size()
        {
            var agent = new SqliteAgent(string.Empty, "not_used.db", null) { CacheSize = 5 };

            ((SqliteAgent)agent.GetCopy()).CacheSize.Should().Be(5);
        }


        private static SqliteAgent GetAgent(TestDatabase db, string password)
        {
            var connectionString = null == password ? string.Empty
                : new System.Data.Common.DbConnectionStringBuilder { ["Password"] = password }.ConnectionString;
            return new SqliteAgent(connectionString, db.Agent.CurrentDatabase, null);
        }

        private static async Task ShouldOpenAsync(TestDatabase db, string password)
        {
            var table = await GetAgent(db, password).FetchTableRawAsync("SELECT COUNT(*) FROM invoices", null);
            table.Rows[0].GetInt32(0).Should().Be(1);
        }
    }
}
