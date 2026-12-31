using A5Soft.DAL.MySql.Test.Entities;
using A5Soft.DAL.MySql.Test.Infrastructure;
using FluentAssertions;
using System.Linq;
using System.Threading.Tasks;
using Xunit;

namespace A5Soft.DAL.MySql.Test
{
    public class OrmLookupTests
    {
        [DatabaseFact]
        public async Task Lookup_is_saved_by_its_id_and_loaded_as_an_object()
        {
            await using var db = await TestDatabase.CreateAsync();
            var invoice = await InsertInvoiceAsync(db);

            var actual = await db.Orm.FetchEntityAsync<Invoice>(invoice.Id);

            actual.Client.Id.Should().Be(invoice.Client.Id);
            actual.Client.Name.Should().Be("a");
        }

        [DatabaseFact]
        public async Task Lookup_can_be_empty()
        {
            await using var db = await TestDatabase.CreateAsync();
            var invoice = await InsertInvoiceAsync(db);
            invoice.Client = null;
            await db.Orm.ExecuteUpdateAsync(invoice);

            (await db.Orm.FetchEntityAsync<Invoice>(invoice.Id)).Client.Should().BeNull();
        }

        [DatabaseFact]
        public async Task Lookups_are_fetched_within_a_transaction()
        {
            await using var db = await TestDatabase.CreateAsync();
            var invoice = await InsertInvoiceAsync(db);

            // the reader of the invoice is still open when its lookup is fetched, i.e. they need two connections
            var actual = await db.Agent.FetchInTransactionAsync(() => db.Orm.FetchEntityAsync<Invoice>(invoice.Id));

            actual.Client.Name.Should().Be("a");
        }

        [DatabaseFact]
        public async Task Lookups_are_fetched_for_many_queries_at_once()
        {
            await using var db = await TestDatabase.CreateAsync();
            var invoice = await InsertInvoiceAsync(db);

            var actual = await Task.WhenAll(Enumerable.Range(0, 20)
                .Select(_ => Task.Run(() => db.Orm.FetchEntityAsync<Invoice>(invoice.Id))));

            actual.Should().OnlyContain(i => i.Client.Name == "a");
        }


        private static async Task<Invoice> InsertInvoiceAsync(TestDatabase db)
        {
            var client = new Client { Name = "a" };
            await db.Orm.ExecuteInsertAsync(client, "jonas");

            var result = Invoice.Create("1");
            result.Client = await db.Orm.FetchEntityAsync<ClientLookup>(client.Id);
            await db.Orm.ExecuteInsertAsync(result);

            return result;
        }
    }
}
