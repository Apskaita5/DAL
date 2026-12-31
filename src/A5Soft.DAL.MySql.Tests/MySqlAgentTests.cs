using A5Soft.DAL.Core;
using A5Soft.DAL.MySql.Test.Entities;
using A5Soft.DAL.MySql.Test.Infrastructure;
using FluentAssertions;
using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace A5Soft.DAL.MySql.Test
{
    /// <summary>
    /// What only MySql does. The tests that close a connection need the right to KILL own connections.
    /// </summary>
    public class MySqlAgentTests
    {
        [DatabaseFact]
        public async Task Deadlock_is_temporary()
        {
            await using var db = await TestDatabase.CreateAsync();
            await db.Orm.ExecuteInsertAsync(Invoice.Create("1"));
            await db.Orm.ExecuteInsertAsync(Invoice.Create("2"));
            using var bothHaveTheFirst = new Barrier(2);

            Task UpdateAsync(string first, string second) => Task.Run(() => db.Agent.ExecuteInTransactionAsync(async () =>
            {
                await db.ExecuteAsync($"UPDATE invoices SET client_id = NULL, number = '{first}x' WHERE number = '{first}'");
                bothHaveTheFirst.SignalAndWait(TimeSpan.FromSeconds(10));
                await db.ExecuteAsync($"UPDATE invoices SET client_id = NULL, number = '{second}y' WHERE number = '{second}'");
            }));

            var error = (await FluentActions.Invoking(() => Task.WhenAll(UpdateAsync("1", "2"), UpdateAsync("2", "1")))
                .Should().ThrowAsync<SqlTransientException>()).Which;

            error.Kind.Should().Be(SqlErrorKind.Deadlock);
            error.RetryAfter.Should().BePositive();
        }

        [DatabaseFact]
        public async Task Query_that_takes_too_long_is_not_temporary()
        {
            await using var db = await TestDatabase.CreateAsync();
            db.Agent.QueryTimeOut = 1000;

            (await db.Agent.Invoking(a => a.FetchTableRawAsync(
                    "SELECT COUNT(*) FROM information_schema.COLUMNS a, information_schema.COLUMNS b, information_schema.COLUMNS c "
                    + "WHERE a.COLUMN_NAME < b.COLUMN_NAME AND b.COLUMN_NAME < c.COLUMN_NAME", null))
                .Should().ThrowExactlyAsync<SqlException>()).Which.Kind.Should().Be(SqlErrorKind.Timeout);
        }

        [DatabaseFact]
        public async Task Lost_connection_is_temporary()
        {
            await using var db = await TestDatabase.CreateAsync();

            var error = (await db.Agent.Invoking(a => a.ExecuteInTransactionAsync(async () =>
            {
                await CloseConnectionAsync(db);
                await db.Orm.ExecuteInsertAsync(Invoice.Create("1"));
            })).Should().ThrowAsync<SqlTransientException>()).Which;

            error.Kind.Should().Be(SqlErrorKind.ConnectionLost);
            await db.Orm.ExecuteInsertAsync(Invoice.Create("1"));
        }

        [DatabaseFact]
        public async Task Connection_lost_at_the_commit_is_not_temporary()
        {
            await using var db = await TestDatabase.CreateAsync();

            // nobody knows whether the changes were saved, i.e. a retry could save them twice
            (await db.Agent.Invoking(a => a.ExecuteInTransactionAsync(async () =>
            {
                await db.Orm.ExecuteInsertAsync(Invoice.Create("1"));
                await CloseConnectionAsync(db);
            })).Should().ThrowExactlyAsync<SqlException>()).Which.Kind.Should().Be(SqlErrorKind.ConnectionLost);
        }

        [Fact]
        public async Task Server_that_does_not_answer_is_temporary()
        {
            // nobody listens on port 1
            var agent = new MySqlAgent("Server=127.0.0.1;Port=1;User ID=a;Password=b;Connection Timeout=3", "a", null);

            var error = (await agent.Invoking(a => a.FetchTableRawAsync("SELECT 1", null)).Should()
                .ThrowAsync<SqlTransientException>()).Which;

            error.Kind.Should().Be(SqlErrorKind.ConnectionFailed);
            error.InnerException.Should().NotBeNull();
        }

        [DatabaseFact]
        public async Task Texts_can_have_any_character()
        {
            await using var db = await TestDatabase.CreateAsync();

            var charsets = await db.FetchRowsAsync(
                "SELECT DISTINCT TABLE_COLLATION FROM information_schema.TABLES WHERE TABLE_SCHEMA = DATABASE()");

            charsets.Should().OnlyContain(c => c.StartsWith("utf8mb4"));
        }


        /// <summary>
        /// Closes the connection of the current transaction on the server.
        /// </summary>
        private static async Task CloseConnectionAsync(TestDatabase db)
        {
            var id = (await db.FetchRowsAsync("SELECT CONNECTION_ID()")).Single();
            await db.Agent.FetchOutsideTransactionAsync(() => db.ExecuteAsync("KILL " + id));
            await Task.Delay(300);
        }
    }
}
