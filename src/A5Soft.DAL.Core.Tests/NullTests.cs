using A5Soft.DAL.Core.MicroOrm;
using A5Soft.DAL.Core.MicroOrm.Core;
using FluentAssertions;
using System;
using System.Threading.Tasks;
using Xunit;

namespace A5Soft.DAL.Core.Test
{
    public class NullTests
    {
        [Fact]
        public void Details_of_the_health_are_never_null()
        {
            new HealthCheckResult().Details.Should().BeEmpty();
            new HealthCheckResult(HealthCheckState.Ok, null).Details.Should().BeEmpty();
            new HealthCheckResult(new InvalidOperationException("no server")).Details.Should().Be("no server");
        }

        [Fact]
        public async Task Lookup_needs_a_resolver()
        {
            var table = new LightDataTable();
            table.Columns.Add(nameof(Invoice.Client), typeof(Guid));
            table.Rows.Add(new object[] { Guid.NewGuid() });

            await new OrmEntityMap<Invoice>(null).Invoking(m => m.LoadInstanceAsync(table.Rows[0], null)).Should()
                .ThrowAsync<ArgumentNullException>();
        }

        [Fact]
        public void Null_in_a_getter_tells_the_property()
        {
            var map = new OrmEntityMap<Payment>(null);

            map.Invoking(m => m.GetParamsForInsert(new Payment())).Should().Throw<InvalidOperationException>()
                .WithMessage("Failed to get Payment.City from its map*");
            map.Invoking(m => m.GetParamsForInsert(new Payment { Address = new Address() })).Should()
                .Throw<InvalidOperationException>().WithMessage("Failed to get Payment.Client from its map*");
        }


        private class Invoice
        {
            private static readonly IdentityMapQueryResult<Invoice> _identityMap =
                new IdentityMapQueryResult<Invoice>(() => new Invoice(), "FetchInvoices");
            private static readonly LookupFieldMapGuid<Invoice, Client> _clientMap =
                new LookupFieldMapGuid<Invoice, Client>(nameof(Client), (x, v) => x.Client = v);

            public Client Client { get; set; }
        }

        private class Client
        {
            public Guid? Id { get; set; }
        }

        private class Address
        {
            public string City { get; set; }
        }

        private class Payment
        {
            private static readonly IdentityMapParentGuid<Payment> _identityMap =
                new IdentityMapParentGuid<Payment>("payments", "id", nameof(Id), () => new Payment(), x => x.Id,
                    (x, v) => x.Id = v);
            private static readonly FieldMapString<Payment> _cityMap =
                new FieldMapString<Payment>("city", "City", (x, v) => x.Address.City = v, x => x.Address.City,
                    FieldPersistenceType.CRUD);
            private static readonly LookupFieldMapGuid<Payment, Client> _clientMap =
                new LookupFieldMapGuid<Payment, Client>("client_id", nameof(Client), (x, v) => x.Client = v, x => x.Client.Id,
                    FieldPersistenceType.CRUD);

            public Guid? Id { get; set; }

            public Address Address { get; set; }

            public Client Client { get; set; }
        }
    }
}
