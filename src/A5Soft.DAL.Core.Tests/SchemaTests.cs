using A5Soft.DAL.Core.DbSchema;
using A5Soft.DAL.Core.DbSchema.Fluent;
using A5Soft.DAL.Core.Serialization;
using FluentAssertions;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Xunit;
using Serializer = A5Soft.DAL.Core.Serialization.Extensions;

namespace A5Soft.DAL.Core.Test
{
    public class SchemaTests
    {
        [Fact]
        public void Same_index_name_in_two_tables_is_found_and_can_be_changed()
        {
            var schema = Combine(Table("a", Number("x", "same")), Table("b", Number("x", "Same")));
            schema.AllIndexesUnique().Should().BeFalse();
            schema.GetDuplicateIndexNames().Should().ContainSingle();

            schema.SetSafeIndexNames();

            schema.AllIndexesUnique().Should().BeTrue();
        }

        [Fact]
        public void Index_name_that_is_too_long_is_an_error()
        {
            var schema = Combine(Table("a", Number("x", new string('i', FieldSchema.MaxIndexNameLength + 1))));

            schema.GetDataErrorsString().Should().Contain("iii");
        }

        [Fact]
        public void Index_gets_a_name_by_default()
        {
            var fields = GetSchema().Tables.Single(t => t.Name == "clients")
                .Fields;

            fields.Single(f => f.Name == "name").IndexName.Should().Be("clients_name_idx");
        }

        [Fact]
        public void Tables_are_created_after_the_tables_that_they_reference()
        {
            var names = GetSchema().GetTablesInCreateOrder().Select(t => t.Name).ToList();

            names.IndexOf("clients").Should().BeLessThan(names.IndexOf("invoices"));
            names.IndexOf("invoices").Should().BeLessThan(names.IndexOf("invoice_lines"));
        }

        [Fact]
        public void Tables_can_be_ordered_for_several_databases_at_once()
        {
            // the schemas share the descriptions of the tables
            var count = GetSchema().Tables.Count;

            Parallel.For(0, 5000, i => GetSchema().GetTablesInCreateOrder()
                .Should().HaveCount(count));
        }

        [Fact]
        public void Description_mistakes_are_errors()
        {
            FluentActions.Invoking(() => SchemaFactory.Table("a").Field("x").Integer().Field("X")).Should()
                .Throw<InvalidOperationException>();
            FluentActions.Invoking(() => SchemaFactory.Table("a").Field("x").Integer().Index().ForeignKey("b", "id"))
                .Should().Throw<InvalidOperationException>();
        }

        [Fact]
        public void Schema_can_be_saved_to_a_file()
        {
            var file = Path.GetTempFileName();
            try
            {
                var expected = GetSchema();

                expected.SaveToXmlFile(file);

                Serializer.ReadDbSchemaFromXmlFile(file).Should().BeEquivalentTo(expected);
            }
            finally
            {
                File.Delete(file);
            }
        }


        private static Schema GetSchema() => SchemaFactory.FindSchema(typeof(TestTables).Assembly);

        private static Schema Combine(params TableSchema[] tables) => new Schema { Tables = tables.ToList() };

        private static TableSchema Table(string name, params FieldSchema[] fields)
        {
            var result = new TableSchema { Name = name };
            result.Fields.Add(new FieldSchema
            {
                Name = "id",
                DataType = DbDataType.Integer,
                NotNull = true,
                IndexType = IndexType.Primary
            });
            result.Fields.AddRange(fields);
            return result;
        }

        private static FieldSchema Number(string name, string indexName)
        {
            return new FieldSchema
            {
                Name = name,
                DataType = DbDataType.Integer,
                IndexType = IndexType.Simple,
                IndexName = indexName
            };
        }
    }
}
