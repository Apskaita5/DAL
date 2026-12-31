using A5Soft.DAL.SQLite.Test.Entities;
using A5Soft.DAL.SQLite.Test.Infrastructure;
using FluentAssertions;
using System;
using System.Linq;
using System.Threading.Tasks;
using Xunit;

namespace A5Soft.DAL.SQLite.Test
{
    public class OrmChildTests
    {
        private const string LinesQuery = "SELECT description FROM invoice_lines ORDER BY description";


        [Fact]
        public async Task Children_are_inserted_and_loaded_with_the_parent()
        {
            await using var db = await TestDatabase.CreateAsync();
            var invoice = Invoice.Create("1", "a", "b");
            invoice.Note = new InvoiceNote { Text = "note" };

            await db.Orm.ExecuteInsertAsync(invoice);

            invoice.Lines.Should().OnlyContain(l => l.Id > 0);
            var actual = await db.Orm.FetchEntityAsync<Invoice>(invoice.Id);
            actual.Lines.Should().BeEquivalentTo(invoice.Lines);
            actual.Note.Should().BeEquivalentTo(invoice.Note);
        }

        [Fact]
        public async Task Update_inserts_updates_and_deletes_children()
        {
            await using var db = await TestDatabase.CreateAsync();
            var invoice = Invoice.Create("1", "stays", "changes", "goes");
            await db.Orm.ExecuteInsertAsync(invoice);

            invoice.Lines[1].Description = "changed";
            invoice.Lines[1].IsDirty = true;
            invoice.DeletedLines.Add(invoice.Lines[2]);
            invoice.Lines.RemoveAt(2);
            invoice.Lines.Add(new InvoiceLine { Description = "new" });
            await db.Orm.ExecuteUpdateAsync(invoice);

            (await db.FetchRowsAsync(LinesQuery)).Should().Equal("changed", "new", "stays");
            invoice.DeletedLines.Should().BeEmpty();
        }

        [Fact]
        public async Task Child_that_is_not_dirty_is_not_saved()
        {
            await using var db = await TestDatabase.CreateAsync();
            var invoice = Invoice.Create("1", "a");
            await db.Orm.ExecuteInsertAsync(invoice);

            invoice.Lines[0].Description = "changed";
            await db.Orm.ExecuteUpdateAsync(invoice);

            (await db.FetchRowsAsync(LinesQuery)).Should().Equal("a");
        }

        [Fact]
        public async Task Nothing_is_saved_if_a_child_fails()
        {
            await using var db = await TestDatabase.CreateAsync();
            var invoice = Invoice.Create("1", "a", null);

            await db.Orm.Invoking(o => o.ExecuteInsertAsync(invoice)).Should()
                .ThrowAsync<InvalidOperationException>("the description is required");

            (await db.FetchNumberAsync("SELECT COUNT(*) FROM invoices")).Should().Be(0);
            (await db.FetchNumberAsync("SELECT COUNT(*) FROM invoice_lines")).Should().Be(0);
        }

        [Fact]
        public async Task Children_are_loaded_for_all_the_parents()
        {
            await using var db = await TestDatabase.CreateAsync();
            foreach (var number in new[] { "1", "2", "3" })
                await db.Orm.ExecuteInsertAsync(Invoice.Create(number, number + "a", number + "b"));

            var actual = await db.Orm.FetchAllEntitiesAsync<Invoice>();

            actual.Should().HaveCount(3);
            actual.Should().OnlyContain(i => i.Lines.Count == 2 && i.Lines.All(l => l.Description.StartsWith(i.Number)));
        }

        [Fact]
        public async Task Children_are_fetched_by_the_parent_id()
        {
            await using var db = await TestDatabase.CreateAsync();
            var invoice = Invoice.Create("1", "a", "b");
            await db.Orm.ExecuteInsertAsync(invoice);
            await db.Orm.ExecuteInsertAsync(Invoice.Create("2", "c"));

            (await db.Orm.FetchChildEntitiesAsync<InvoiceLine>(invoice.Id)).Select(l => l.Description)
                .Should().BeEquivalentTo("a", "b");
        }
    }
}
