using A5Soft.DAL.Core;
using A5Soft.DAL.MySql.Test.Entities;
using A5Soft.DAL.MySql.Test.Infrastructure;
using FluentAssertions;
using System;
using System.Linq;
using System.Threading.Tasks;
using Xunit;

namespace A5Soft.DAL.MySql.Test
{
    /// <summary>
    /// Errors that used to tell something wrong. The tests that close a connection need the right to KILL own connections.
    /// </summary>
    public class MySqlErrorTests
    {
        [DatabaseFact]
        public async Task Batch_that_is_partly_saved_is_not_temporary()
        {
            await using var db = await TestDatabase.CreateAsync();
            await db.Orm.ExecuteInsertAsync(Invoice.Create("1"));

            await db.Agent.ExecuteInTransactionAsync(async () =>
            {
                await db.ExecuteAsync("UPDATE invoices SET number = '2'");

                var error = (await db.Agent.GetCopy().Invoking(a => a.ExecuteCommandBatchAsync(new[]
                {
                    "SET SESSION innodb_lock_wait_timeout = 1",
                    "INSERT INTO clients(id, name) SELECT 'a', 'a' FROM DUAL WHERE 1 = 0",
                    "UPDATE invoices SET number = '3'"
                })).Should().ThrowExactlyAsync<SqlException>()).Which;

                error.Kind.Should().Be(SqlErrorKind.Locked);
                error.Message.Should().StartWith("The batch has failed after 2 statement(s)");
            });
        }

        [DatabaseFact]
        public async Task Own_exception_is_not_replaced_if_the_connection_is_lost()
        {
            await using var db = await TestDatabase.CreateAsync();

            await db.Agent.Invoking(a => a.ExecuteInTransactionAsync(async () =>
            {
                await db.Orm.ExecuteInsertAsync(Invoice.Create("1"));
                await CloseConnectionAsync(db);
                throw new ArgumentException("my own");
            })).Should().ThrowAsync<ArgumentException>().WithMessage("my own");

            (await db.FetchNumberAsync("SELECT COUNT(*) FROM invoices")).Should().Be(0);
        }

        [DatabaseFact]
        public async Task Transaction_cannot_continue_after_a_lost_connection()
        {
            await using var db = await TestDatabase.CreateAsync();

            await db.Agent.Invoking(a => a.ExecuteInTransactionAsync(async () =>
            {
                await CloseConnectionAsync(db);
                try { await db.FetchNumberAsync("SELECT 1"); }
                catch (SqlTransientException) { }
                await db.FetchNumberAsync("SELECT 1");
            })).Should().ThrowAsync<InvalidOperationException>().WithMessage("The transaction is already completed or aborted*");
        }

        [DatabaseFact]
        public async Task Idle_connection_that_the_server_has_closed_is_lost()
        {
            await using var db = await TestDatabase.CreateAsync();

            (await db.Agent.Invoking(a => a.ExecuteInTransactionAsync(async () =>
            {
                await db.ExecuteAsync("SET SESSION wait_timeout = 1");
                await Task.Delay(2500);
                await db.FetchNumberAsync("SELECT 1");
            })).Should().ThrowAsync<SqlTransientException>()).Which.Kind.Should().Be(SqlErrorKind.ConnectionLost);
        }

        [DatabaseFact]
        public async Task Limit_of_the_server_is_a_timeout()
        {
            await using var db = await TestDatabase.CreateAsync();

            (await db.Agent.Invoking(a => a.FetchTableRawAsync("SELECT /*+ MAX_EXECUTION_TIME(200) */ COUNT(*)"
                    + " FROM information_schema.COLUMNS a, information_schema.COLUMNS b, information_schema.COLUMNS c"
                    + " WHERE a.COLUMN_NAME < b.COLUMN_NAME AND b.COLUMN_NAME < c.COLUMN_NAME", null))
                .Should().ThrowExactlyAsync<SqlException>()).Which.Kind.Should().Be(SqlErrorKind.Timeout);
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
