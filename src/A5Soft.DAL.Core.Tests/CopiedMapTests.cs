using A5Soft.DAL.Core.MicroOrm;
using A5Soft.DAL.Core.MicroOrm.Core;
using A5Soft.DAL.Core.MicroOrm.Fluent;
using FluentAssertions;
using System;
using Xunit;

namespace A5Soft.DAL.Core.Test
{
    /// <summary>
    /// The most common mistake in the maps is a copied line with the name of the wrong property.
    /// </summary>
    public class CopiedMapTests
    {
        [Fact]
        public void Column_of_a_query_that_is_loaded_into_two_properties()
            => FluentActions.Invoking(() => new OrmEntityMap<CreditNote>(null)).Should().Throw<InvalidOperationException>()
                .WithMessage("*Serial is mapped 2 times*");

        [Fact]
        public void Query_field_of_an_entity_that_is_loaded_into_another_property()
            => FluentActions.Invoking(() => new OrmEntityMap<Invoice>(null)).Should().Throw<InvalidOperationException>()
                .WithMessage("*Serial is mapped 2 times*");

        [Fact]
        public void Key_can_also_be_mapped_as_a_field()
            => FluentActions.Invoking(() => new OrmEntityMap<Client>(null)).Should().NotThrow();

        [Fact]
        public void Two_properties_can_have_the_same_alias_on_purpose()
            => FluentActions.Invoking(() => new OrmEntityMap<Period>(typeof(PeriodMap))).Should().NotThrow();


        private class CreditNote
        {
            private static readonly IdentityMapQueryResult<CreditNote> _identityMap =
                new IdentityMapQueryResult<CreditNote>(() => new CreditNote(), "FetchCreditNotes");
            private static readonly FieldMapString<CreditNote> _serialMap =
                new FieldMapString<CreditNote>(nameof(Serial), (x, v) => x.Serial = v);
            private static readonly FieldMapString<CreditNote> _invoiceSerialMap =
                new FieldMapString<CreditNote>(nameof(Serial), (x, v) => x.InvoiceSerial = v);

            public string Serial { get; set; }

            public string InvoiceSerial { get; set; }
        }

        private class Invoice
        {
            private static readonly IdentityMapParentGuid<Invoice> _identityMap =
                new IdentityMapParentGuid<Invoice>("invoices", "id", nameof(Id), () => new Invoice(), x => x.Id,
                    (x, v) => x.Id = v);
            private static readonly FieldMapString<Invoice> _serialMap =
                new FieldMapString<Invoice>("serial", nameof(Serial), (x, v) => x.Serial = v, x => x.Serial,
                    FieldPersistenceType.CRUD);
            private static readonly FieldMapString<Invoice> _clientNameMap =
                new FieldMapString<Invoice>(nameof(Serial), (x, v) => x.ClientName = v);

            public Guid? Id { get; set; }

            public string Serial { get; set; }

            public string ClientName { get; set; }
        }

        private class Client
        {
            private static readonly IdentityMapParentGuid<Client> _identityMap =
                new IdentityMapParentGuid<Client>("clients", "id", nameof(Id), () => new Client(), x => x.Id,
                    (x, v) => x.Id = v);
            private static readonly FieldMapNullableGuid<Client> _idMap =
                new FieldMapNullableGuid<Client>(nameof(Id), (x, v) => x.Id = v);

            public Guid? Id { get; set; }
        }

        private class Period
        {
            public DateTime Start { get; set; }

            public DateTime End { get; set; }
        }

        private static class PeriodMap
        {
            private static readonly EntityMapBuilder<Period> _map = MapFactory.ForQuery<Period>("FetchPeriods")
                .Field(x => x.Start).WithAlias("Day")
                .Field(x => x.End).WithAlias("Day");
        }
    }
}
