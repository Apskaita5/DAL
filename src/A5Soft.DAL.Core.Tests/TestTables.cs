using A5Soft.DAL.Core.DbSchema.Fluent;

namespace A5Soft.DAL.Core.Test
{
    [DbSchemaContainer]
    internal static class TestTables
    {
        // the referenced tables are the last ones on purpose
        private static readonly TableBuilder _lines = SchemaFactory.Table("invoice_lines")
            .Field("id").Integer().AutoIncrement().PrimaryKey()
            .Field("invoice_id").Char(32).ForeignKey("invoices", "id")
            .Field("amount").Decimal(2);

        private static readonly TableBuilder _invoices = SchemaFactory.Table("invoices")
            .Field("id").Char(32).PrimaryKey()
            .Field("client_id").Char(32).Nullable().ForeignKey("clients", "id");

        private static readonly TableBuilder _clients = SchemaFactory.Table("clients", "All the clients")
            .Field("id").Char(32).PrimaryKey()
            .Field("name").VarChar(100).UniqueIndex();
    }
}
