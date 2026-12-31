using A5Soft.DAL.Core.DbSchema;
using A5Soft.DAL.MySql.Test.Infrastructure;
using FluentAssertions;
using System.Linq;
using System.Threading.Tasks;
using Xunit;

namespace A5Soft.DAL.MySql.Test
{
    public class SchemaManagerTests
    {
        [DatabaseFact]
        public async Task Created_database_has_no_differences()
        {
            await using var db = await TestDatabase.CreateAsync();

            (await db.SchemaManager.GetDbSchemaErrorsAsync(TestDatabase.GetSchema())).Should().BeEmpty();
        }

        [DatabaseFact]
        public async Task Init_creates_the_database_and_changes_nothing_the_second_time()
        {
            await using var db = TestDatabase.Describe();
            (await db.Agent.DatabaseExistsAsync()).Should().BeFalse();

            await db.SchemaManager.InitDatabaseAsync(TestDatabase.GetSchema());
            await db.ExecuteAsync("INSERT INTO invoices(id, number) VALUES('1', '1')");
            await db.SchemaManager.InitDatabaseAsync(TestDatabase.GetSchema());

            (await db.Agent.DatabaseExistsAsync()).Should().BeTrue();
            (await db.FetchNumberAsync("SELECT COUNT(*) FROM invoices")).Should().Be(1);
        }

        [DatabaseFact]
        public async Task Init_repairs_differences_and_keeps_the_data()
        {
            await using var db = TestDatabase.Describe();
            await db.SchemaManager.CreateDatabaseAsync(Combine(Table("a", Text("name", 5))));
            await db.ExecuteAsync("INSERT INTO a(id, name) VALUES(1, 'x')");
            var newSchema = Combine(
                Table("a", Text("name", 50, "a_name_idx"), Number("added")),
                Table("b"));

            var errors = await db.SchemaManager.GetDbSchemaErrorsAsync(newSchema);
            // SQLite reports all the differences of a table together, because it replaces the table
            errors.Select(e => e.Table).Distinct().Should().BeEquivalentTo("a", "b");
            errors.Should().OnlyContain(e => e.IsRepairable);

            await db.SchemaManager.InitDatabaseAsync(newSchema);

            (await db.SchemaManager.GetDbSchemaErrorsAsync(newSchema)).Should().BeEmpty();
            (await db.FetchRowsAsync("SELECT id, name, added FROM a")).Should().Equal("1,x,null");
        }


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

        private static FieldSchema Number(string name, string indexName = null)
            => Field(name, DbDataType.Integer, 0, indexName);

        private static FieldSchema Text(string name, int length, string indexName = null)
            => Field(name, DbDataType.VarChar, length, indexName);

        private static FieldSchema Field(string name, DbDataType dataType, int length, string indexName)
        {
            return new FieldSchema
            {
                Name = name,
                DataType = dataType,
                Length = length,
                NotNull = false,
                IndexType = null == indexName ? IndexType.None : IndexType.Simple,
                IndexName = indexName
            };
        }
    }
}
