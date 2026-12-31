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
    public class SqlErrorTests
    {
        [DatabaseFact]
        public async Task Duplicate_key()
        {
            await using var db = await TestDatabase.CreateAsync();
            await db.ExecuteAsync("INSERT INTO invoices(id, number) VALUES('1', 'a')");

            await ShouldFailAsync(db, "INSERT INTO invoices(id, number) VALUES('1', 'b')", SqlErrorKind.DuplicateKey);
            await ShouldFailAsync(db, "INSERT INTO invoices(id, number) VALUES('2', 'a')", SqlErrorKind.DuplicateKey);
        }

        [DatabaseFact]
        public async Task Foreign_key()
        {
            await using var db = await TestDatabase.CreateAsync();
            await db.Orm.ExecuteInsertAsync(new Client { Name = "a" }, "jonas");
            await db.ExecuteAsync("INSERT INTO invoices(id, number, client_id) SELECT '1', '1', id FROM clients");

            await ShouldFailAsync(db, "DELETE FROM clients", SqlErrorKind.ForeignKey);
            await ShouldFailAsync(db, "INSERT INTO invoices(id, number, client_id) VALUES('2', '2', 'x')",
                SqlErrorKind.ForeignKey);
        }

        [DatabaseFact]
        public async Task Other_error_has_the_statement_and_the_original_exception()
        {
            await using var db = await TestDatabase.CreateAsync();

            var actual = await ShouldFailAsync(db, "INSERT INTO nothing VALUES(1)", SqlErrorKind.Other);

            actual.Statement.Should().Contain("INSERT INTO nothing");
            actual.InnerException.Should().NotBeNull();
            actual.Code.Should().NotBe(0);
        }

        [DatabaseFact]
        public async Task Retry_of_a_transaction_with_a_copy_saves_everything_once()
        {
            await using var db = await TestDatabase.CreateAsync();
            var attempts = 0;

            async Task SaveAsync()
            {
                // a new object for every attempt, because a failed save has already set the ids
                var invoice = Invoice.Create("1", "a", "b");
                await db.Orm.ExecuteInsertAsync(invoice);
                if (++attempts < 3) throw new SqlTransientException("test", 0, string.Empty, null,
                    SqlErrorKind.Locked, TimeSpan.FromMilliseconds(1));
            }

            while (true)
            {
                try
                {
                    await db.Agent.ExecuteInTransactionAsync(SaveAsync);
                    break;
                }
                catch (SqlTransientException ex)
                {
                    await Task.Delay(ex.RetryAfter);
                }
            }

            attempts.Should().Be(3);
            (await db.FetchRowsAsync("SELECT description FROM invoice_lines")).Should().BeEquivalentTo("a", "b");
        }


        private static async Task<SqlException> ShouldFailAsync(TestDatabase db, string sql, SqlErrorKind kind)
        {
            var result = (await db.Invoking(d => d.ExecuteAsync(sql)).Should().ThrowExactlyAsync<SqlException>()).Which;
            result.Kind.Should().Be(kind);
            return result;
        }
    }
}
