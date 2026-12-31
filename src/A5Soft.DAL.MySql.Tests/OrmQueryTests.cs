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
    public class OrmQueryTests
    {
        [DatabaseFact]
        public async Task Child_lists_are_assigned_to_their_parents()
        {
            await using var db = await CreateInvoicesAsync();

            var actual = await db.Orm.QueryAsync<InvoiceListItem>(new[] { SqlParam.Create("From", "2") });

            actual.Select(i => i.Number + ":" + string.Join("+", i.Lines.Select(l => l.Description)))
                .Should().Equal("2:a+b", "3:");
        }

        [DatabaseFact]
        public async Task Children_can_be_fetched_as_a_dictionary()
        {
            await using var db = await CreateInvoicesAsync();

            var actual = await db.Orm.QueryChildrenAsync<InvoiceLineListItem, Guid>("InvoicesLines", "InvoiceId",
                new[] { SqlParam.Create("From", "1") });

            actual.Values.Select(l => l.Count).Should().BeEquivalentTo(new[] { 1, 2 });
        }

        [DatabaseFact]
        public async Task Wrong_name_of_the_parent_key_is_an_error()
        {
            await using var db = await CreateInvoicesAsync();

            await db.Orm.Invoking(o => o.QueryChildrenAsync<InvoiceLineListItem, Guid>("InvoicesLines", "InvoiceKey",
                    new[] { SqlParam.Create("From", "1") }))
                .Should().ThrowAsync<ArgumentException>().WithMessage("*InvoiceKey*");
        }

        [DatabaseFact]
        public async Task Custom_query_has_to_say_which_query_returns_the_children()
        {
            await using var db = await CreateInvoicesAsync();
            db.Queries["Other"] = "SELECT id AS Id, number AS Number FROM invoices";

            await db.Orm.Invoking(o => o.CustomQueryAsync<InvoiceListItem>("Other", null))
                .Should().ThrowAsync<InvalidOperationException>().WithMessage("*Other*");
        }

        [DatabaseFact]
        public async Task Parameter_can_be_a_part_of_the_query()
        {
            await using var db = await CreateInvoicesAsync();
            db.Queries["Count"] = "SELECT COUNT(*) FROM TABLE_NAME";

            var table = await db.Agent.FetchTableAsync("Count",
                new[] { SqlParam.Create("TABLE_NAME", "invoices", true) });

            table.Rows[0].GetInt32(0).Should().Be(3);
        }


        private static async Task<TestDatabase> CreateInvoicesAsync()
        {
            var result = await TestDatabase.CreateAsync();
            result.Queries["Invoices"] =
                "SELECT id AS Id, number AS Number FROM invoices WHERE number >= ?From ORDER BY number";
            result.Queries["InvoicesLines"] =
                @"SELECT l.invoice_id AS InvoiceId, l.description AS Description FROM invoice_lines l
                JOIN invoices i ON i.id = l.invoice_id WHERE i.number >= ?From ORDER BY l.description";

            await result.Orm.ExecuteInsertAsync(Invoice.Create("1", "x"));
            await result.Orm.ExecuteInsertAsync(Invoice.Create("2", "a", "b"));
            await result.Orm.ExecuteInsertAsync(Invoice.Create("3"));

            return result;
        }
    }
}
