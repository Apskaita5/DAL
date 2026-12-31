using A5Soft.DAL.Core.DbSchema;
using A5Soft.DAL.Core.DbSchema.Fluent;

namespace A5Soft.DAL.SQLite.Test.Entities
{
    [DbSchemaContainer]
    internal static class TestTables
    {
        private static readonly TableBuilder _clients = SchemaFactory.Table("clients", "All the clients")
            .Field("id").Char(32).PrimaryKey()
            .Field("name").VarChar(100).UniqueIndex()
            .Field("email").VarChar(100).Nullable()
            .Field("balance").Decimal(2)
            .Field("inserted_at").DateTime()
            .Field("inserted_by").VarChar(50)
            .Field("updated_at").DateTime()
            .Field("updated_by").VarChar(50);

        private static readonly TableBuilder _addresses = SchemaFactory.Table("addresses")
            .Field("id").Char(32).PrimaryKey()
            .Field("client_id").Char(32).ForeignKey("clients", "id", ForeignKeyActionType.Cascade)
            .Field("city").VarChar(100);

        private static readonly TableBuilder _invoices = SchemaFactory.Table("invoices")
            .Field("id").Char(32).PrimaryKey()
            .Field("number").VarChar(20).UniqueIndex()
            .Field("client_id").Char(32).Nullable().ForeignKey("clients", "id");

        private static readonly TableBuilder _lines = SchemaFactory.Table("invoice_lines")
            .Field("id").Integer().AutoIncrement().PrimaryKey()
            .Field("invoice_id").Char(32).ForeignKey("invoices", "id", ForeignKeyActionType.Cascade)
            .Field("description").VarChar(100)
            .Field("amount").Decimal(2);

        private static readonly TableBuilder _notes = SchemaFactory.Table("invoice_notes")
            .Field("id").Integer().AutoIncrement().PrimaryKey()
            .Field("invoice_id").Char(32).ForeignKey("invoices", "id", ForeignKeyActionType.Cascade)
            .Field("note").Text();

        // reserved words on purpose
        private static readonly TableBuilder _values = SchemaFactory.Table("order")
            .Field("key").IntegerBig().AutoIncrement().PrimaryKey()
            .Field("group").VarChar(100).Nullable()
            .Field("yes_no").IntegerTiny()
            .Field("small").IntegerSmall()
            .Field("number").Integer()
            .Field("big").IntegerBig()
            .Field("real_number").Double()
            .Field("amount").Decimal(4)
            .Field("day").Date()
            .Field("moment").DateTime()
            .Field("guid").Char(32)
            .Field("bytes").Blob().Nullable()
            .Field("state").IntegerTiny()
            .Field("number_or_null").Integer().Nullable()
            .Field("amount_or_null").Decimal(4).Nullable()
            .Field("moment_or_null").DateTime().Nullable()
            .Field("guid_or_null").Char(32).Nullable()
            .Field("state_or_null").IntegerTiny().Nullable()
            .Field("duration").IntegerBig();
    }
}
