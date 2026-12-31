using A5Soft.DAL.Core.DbSchema;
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
    public class CloneTests
    {
        [DatabaseFact]
        public async Task Clone_has_the_same_data()
        {
            await using var source = TestDatabase.Describe();
            await using var target = TestDatabase.Describe();

            await ShouldCloneAsync(source, target);
        }

        [DatabaseFact]
        public async Task Cancelled_clone_is_an_exception_and_leaves_no_rows()
        {
            await using var source = await TestDatabase.CreateAsync();
            await using var target = TestDatabase.Describe();
            await source.Agent.ExecuteInTransactionAsync(async () =>
            {
                for (int i = 0; i < 500; i++) await source.Orm.ExecuteInsertAsync(Invoice.Create(i.ToString()));
            });
            using var cancellation = new CancellationTokenSource();

            await source.Invoking(s => CloneAsync(s, target, TestDatabase.GetSchema(),
                    new DirectProgress(p => { if (p.RowProgress > 10) cancellation.Cancel(); }), cancellation.Token))
                .Should().ThrowAsync<OperationCanceledException>();

            (await target.FetchNumberAsync("SELECT COUNT(*) FROM invoices")).Should().Be(0);
        }


        internal static async Task ShouldCloneAsync(TestDatabase source, TestDatabase target)
        {
            await source.SchemaManager.CreateDatabaseAsync(TestDatabase.GetSchema());
            var client = new Client { Name = "Ąžuolas 😀", Balance = -12.34m };
            await source.Orm.ExecuteInsertAsync(client, "jonas");
            var values = new AllValues
            {
                Text = "it's",
                Bytes = new byte[] { 0, 1, 255 },
                Amount = 0.0001m,
                Big = long.MaxValue,
                Day = new DateTime(2026, 12, 30),
                Moment = new DateTime(2026, 12, 30, 23, 59, 58),
                Guid = Guid.NewGuid()
            };
            await source.Orm.ExecuteInsertAsync(values);
            var invoice = Invoice.Create("1", "a", "b");
            await source.Orm.ExecuteInsertAsync(invoice);

            await CloneAsync(source, target, TestDatabase.GetSchema());

            (await target.Orm.FetchEntityAsync<Client>(client.Id)).Should()
                .BeEquivalentTo(await source.Orm.FetchEntityAsync<Client>(client.Id));
            (await target.Orm.FetchEntityAsync<AllValues>(values.Id)).Should().BeEquivalentTo(values);
            (await target.Orm.FetchEntityAsync<Invoice>(invoice.Id)).Lines.Select(l => l.Description)
                .Should().BeEquivalentTo("a", "b");
            (await target.SchemaManager.GetDbSchemaErrorsAsync(TestDatabase.GetSchema())).Should().BeEmpty();
        }

        internal static Task CloneAsync(TestDatabase source, TestDatabase target, Schema schema,
            IProgress<CloneProgressArgs> progress = null, CancellationToken ct = default)
        {
            return source.SchemaManager.CloneDatabaseAsync((SchemaManagerBase)target.SchemaManager, schema, progress, ct);
        }
    }
}
