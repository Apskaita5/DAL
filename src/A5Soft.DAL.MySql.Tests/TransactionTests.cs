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
    public class TransactionTests
    {
        private const string InvoicesQuery = "SELECT number FROM invoices ORDER BY number";


        [DatabaseFact]
        public async Task Everything_is_saved_together()
        {
            await using var db = await TestDatabase.CreateAsync();

            await db.Agent.ExecuteInTransactionAsync(async () =>
            {
                await db.Orm.ExecuteInsertAsync(Invoice.Create("1", "a"));
                await db.Orm.ExecuteInsertAsync(Invoice.Create("2", "b"));
                db.Agent.IsTransactionInProgress.Should().BeTrue();
            });

            db.Agent.IsTransactionInProgress.Should().BeFalse();
            (await db.FetchRowsAsync(InvoicesQuery)).Should().Equal("1", "2");
        }

        [DatabaseFact]
        public async Task Exception_rolls_everything_back()
        {
            await using var db = await TestDatabase.CreateAsync();

            await db.Agent.Invoking(a => a.ExecuteInTransactionAsync(async () =>
            {
                await db.Orm.ExecuteInsertAsync(Invoice.Create("1", "a"));
                throw new ApplicationException("stop");
            })).Should().ThrowExactlyAsync<ApplicationException>().WithMessage("stop");

            (await db.FetchRowsAsync(InvoicesQuery)).Should().BeEmpty();
        }

        [DatabaseFact]
        public async Task Agent_works_after_many_rollbacks()
        {
            await using var db = await TestDatabase.CreateAsync();
            var invoice = Invoice.Create("1");
            await db.Orm.ExecuteInsertAsync(invoice);

            // more than the connections of the pool, i.e. every connection has to be returned
            for (int i = 0; i < 200; i++)
            {
                try
                {
                    await db.Agent.ExecuteInTransactionAsync(async () =>
                    {
                        invoice.Number = "changed";
                        await db.Orm.ExecuteUpdateAsync(invoice);
                        throw new ApplicationException();
                    });
                }
                catch (ApplicationException) { }
            }

            (await db.FetchRowsAsync(InvoicesQuery)).Should().Equal("1");
        }

        [DatabaseFact]
        public async Task Inner_transaction_joins_the_outer_one()
        {
            await using var db = await TestDatabase.CreateAsync();

            await db.Agent.Invoking(a => a.ExecuteInTransactionAsync(async () =>
            {
                await a.ExecuteInTransactionAsync(() => db.Orm.ExecuteInsertAsync(Invoice.Create("1")));
                throw new ApplicationException();
            })).Should().ThrowAsync<ApplicationException>();

            (await db.FetchRowsAsync(InvoicesQuery)).Should().BeEmpty();
        }

        [DatabaseFact]
        public async Task Nothing_is_saved_if_the_exception_of_an_inner_transaction_is_caught()
        {
            await using var db = await TestDatabase.CreateAsync();

            await db.Agent.Invoking(a => a.ExecuteInTransactionAsync(async () =>
            {
                await db.Orm.ExecuteInsertAsync(Invoice.Create("1"));
                try
                {
                    await a.ExecuteInTransactionAsync(() => throw new ApplicationException());
                }
                catch (ApplicationException) { }
            })).Should().ThrowAsync<Exception>();

            (await db.FetchRowsAsync(InvoicesQuery)).Should().BeEmpty();
        }

        [DatabaseFact]
        public async Task Transaction_belongs_to_its_own_flow()
        {
            await using var db = await TestDatabase.CreateAsync();

            await Task.WhenAll(Enumerable.Range(0, 10).Select(i => Task.Run(async () =>
            {
                try
                {
                    await db.Agent.ExecuteInTransactionAsync(async () =>
                    {
                        await db.Orm.ExecuteInsertAsync(Invoice.Create(i.ToString()));
                        if (i % 2 == 0) throw new ApplicationException();
                    });
                }
                catch (ApplicationException) { }
            })));

            (await db.FetchRowsAsync(InvoicesQuery)).Should().Equal("1", "3", "5", "7", "9");
        }

        [DatabaseFact]
        public async Task Transaction_returns_a_value()
        {
            await using var db = await TestDatabase.CreateAsync();

            (await db.Agent.FetchInTransactionAsync(() => db.FetchNumberAsync("SELECT COUNT(*) FROM invoices")))
                .Should().Be(0);
        }

        [DatabaseFact]
        public async Task Batch_is_refused_within_a_transaction()
        {
            await using var db = await TestDatabase.CreateAsync();

            await db.Agent.Invoking(a => a.ExecuteInTransactionAsync(() => a.ExecuteCommandBatchAsync(new[]
            {
                "INSERT INTO invoices(id, number) VALUES('1', '1')"
            }))).Should().ThrowAsync<InvalidOperationException>();

            (await db.FetchRowsAsync(InvoicesQuery)).Should().BeEmpty();
        }
    }
}
