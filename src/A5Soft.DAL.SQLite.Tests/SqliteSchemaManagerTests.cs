using A5Soft.DAL.Core.DbSchema;
using A5Soft.DAL.SQLite.Test.Infrastructure;
using FluentAssertions;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Xunit;

namespace A5Soft.DAL.SQLite.Test
{
    public class SqliteSchemaManagerTests
    {
        [Fact]
        public async Task Same_index_name_twice_is_an_error_before_the_database_is_created()
        {
            await using var db = TestDatabase.Describe();
            // MySql allows the same name in different tables
            var schema = new Schema { Tables = new List<TableSchema> { CreateTable("a", "same"), CreateTable("b", "SAME") } };

            await db.SchemaManager.Invoking(m => m.CreateDatabaseAsync(schema)).Should().ThrowAsync<Exception>();
            (await db.Agent.DatabaseExistsAsync()).Should().BeFalse();
        }


        private static TableSchema CreateTable(string name, string indexName)
        {
            var result = new TableSchema { Name = name };
            result.Fields.Add(new FieldSchema { Name = "id", DataType = DbDataType.Integer, IndexType = IndexType.Primary });
            result.Fields.Add(new FieldSchema
            {
                Name = "x",
                DataType = DbDataType.Integer,
                IndexType = IndexType.Simple,
                IndexName = indexName
            });
            return result;
        }
    }
}
