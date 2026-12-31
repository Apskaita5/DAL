using A5Soft.DAL.Core.MicroOrm;
using A5Soft.DAL.Core.MicroOrm.Fluent;
using System;

namespace A5Soft.DAL.SQLite.Test.Entities
{
    [DbMapContainer]
    internal static class TestMaps
    {
        private static readonly EntityMapBuilder<AllValues> _values = MapFactory.ForTable<AllValues>("order")
            .Key(x => x.Id).ForDatabaseColumn("key").AutoIncrement()
            .Field(x => x.Text).ForDatabaseColumn("group")
            .Field(x => x.YesNo).ForDatabaseColumn("yes_no")
            .Field(x => x.Small).ForDatabaseColumn("small")
            .Field(x => x.Number).ForDatabaseColumn("number")
            .Field(x => x.Big).ForDatabaseColumn("big")
            .Field(x => x.RealNumber).ForDatabaseColumn("real_number")
            .Field(x => x.Amount).ForDatabaseColumn("amount")
            .Field(x => x.Day).ForDatabaseColumn("day")
            .Field(x => x.Moment).ForDatabaseColumn("moment")
            .Field(x => x.Guid).ForDatabaseColumn("guid")
            .Field(x => x.Bytes).ForDatabaseColumn("bytes")
            .Field(x => x.State).ForDatabaseColumn("state")
            .Field(x => x.NumberOrNull).ForDatabaseColumn("number_or_null")
            .Field(x => x.AmountOrNull).ForDatabaseColumn("amount_or_null")
            .Field(x => x.MomentOrNull).ForDatabaseColumn("moment_or_null")
            .Field(x => x.GuidOrNull).ForDatabaseColumn("guid_or_null")
            .Field(x => x.StateOrNull).ForDatabaseColumn("state_or_null")
            .Field(x => x.Duration).ForDatabaseColumn("duration").WithConverter(v => v.Ticks, v => TimeSpan.FromTicks(v));

        private static readonly EntityMapBuilder<Client> _clients = MapFactory.ForTable<Client>("clients")
            .Key(x => x.Id)
            .Field(x => x.Name).ForDatabaseColumn("name").Required()
            .Field(x => x.Email).ForDatabaseColumn("email").InUpdateScope((int)ClientUpdateScope.Contacts)
            .Field(x => x.Balance).ForDatabaseColumn("balance").InUpdateScope((int)ClientUpdateScope.Money)
            .InsertedAt(x => x.InsertedAt).ForDatabaseColumn("inserted_at")
            .InsertedBy(x => x.InsertedBy).ForDatabaseColumn("inserted_by")
            .UpdatedAt(x => x.UpdatedAt).ForDatabaseColumn("updated_at")
            .UpdatedBy(x => x.UpdatedBy).ForDatabaseColumn("updated_by");

        private static readonly EntityMapBuilder<ClientLookup> _clientLookups = MapFactory.ForTable<ClientLookup>("clients")
            .Key(x => x.Id)
            .Field(x => x.Name).ForDatabaseColumn("name").WithPersistence(FieldPersistenceType.Read);

        private static readonly EntityMapBuilder<EncapsulatedClient> _encapsulatedClients = MapFactory
            .ForTable<EncapsulatedClient>("clients")
            .Key(x => x.Id)
            .Field(x => x.Name).ForDatabaseColumn("name").WithPersistence(FieldPersistenceType.Read)
            .Field(x => x.Email).ForDatabaseColumn("email").WithPersistence(FieldPersistenceType.Read)
            .Field(x => x.Balance).ForDatabaseColumn("balance").WithPersistence(FieldPersistenceType.Read)
            .Ignore(x => x.Title)
            .AfterLoad(x => x.SetTitle());

        private static readonly EntityMapBuilder<Invoice> _invoices = MapFactory.ForTable<Invoice>("invoices")
            .Key(x => x.Id)
            .Field(x => x.Number).ForDatabaseColumn("number")
            .Lookup(x => x.Client).WithId(x => x.Client?.Id).ForDatabaseColumn("client_id")
            .Child(x => x.Note).SavedWithParent(x => null == x.Id)
            .Children(x => x.Lines).DeletedIn(x => x.DeletedLines).SavedWithParent(x => null == x.Id, x => x.IsDirty);

        private static readonly EntityMapBuilder<InvoiceLine> _lines = MapFactory
            .ForChildTable<InvoiceLine>("invoice_lines", "invoice_id")
            .Key(x => x.Id).AutoIncrement()
            .Field(x => x.Description).ForDatabaseColumn("description").Required()
            .Field(x => x.Amount).ForDatabaseColumn("amount")
            .Ignore(x => x.IsDirty);

        private static readonly EntityMapBuilder<InvoiceNote> _notes = MapFactory
            .ForChildTable<InvoiceNote>("invoice_notes", "invoice_id")
            .Key(x => x.Id).AutoIncrement()
            .Field(x => x.Text).ForDatabaseColumn("note");

        private static readonly EntityMapBuilder<InvoiceListItem> _invoiceList = MapFactory
            .ForQuery<InvoiceListItem>("Invoices")
            .Field(x => x.Id)
            .Field(x => x.Number)
            .Children(x => x.Lines).WithParentKey("InvoiceId", x => x.Id).FromQuery("InvoicesLines");

        private static readonly EntityMapBuilder<InvoiceLineListItem> _lineList = MapFactory
            .ForQuery<InvoiceLineListItem>()
            .Field(x => x.Description);
    }
}
