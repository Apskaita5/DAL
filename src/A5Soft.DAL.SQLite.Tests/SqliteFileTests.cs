using A5Soft.DAL.Core;
using A5Soft.DAL.Core.DbSchema;
using A5Soft.DAL.SQLite.Test.Entities;
using A5Soft.DAL.SQLite.Test.Infrastructure;
using FluentAssertions;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Xunit;

namespace A5Soft.DAL.SQLite.Test
{
    public class SqliteFileTests
    {
        [Fact]
        public async Task New_database_is_not_created_in_the_file_of_another_one()
        {
            await using var db = TestDatabase.Describe();
            await db.UpgradeAsync(d => d.CreateTable("other", t => t.Field("id").Integer().PrimaryKey()));

            await db.SchemaManager.Invoking(m => m.CreateDatabaseAsync(TestDatabase.GetSchema())).Should()
                .ThrowAsync<InvalidOperationException>().WithMessage("*already exists*");

            (await db.SchemaManager.GetDbSchemaAsync()).Tables.Should().NotContain(t => t.Name == "invoices");
        }

        [Fact]
        public async Task Wrong_foreign_key_is_found_before_the_file_is_created()
        {
            await using var db = TestDatabase.Describe();
            var schema = new Schema();
            schema.Tables.Add(new TableSchema { Name = "children" });
            schema.Tables[0].Fields.Add(new FieldSchema
            {
                Name = "parent_id",
                DataType = DbDataType.Integer,
                IndexType = IndexType.ForeignKey,
                IndexName = "children_parent_id_fk",
                RefTable = "parents",
                RefField = "id"
            });

            await db.SchemaManager.Invoking(m => m.InitDatabaseAsync(schema)).Should().ThrowAsync<ArgumentException>()
                .WithMessage("*parents.id, which does not exist*");
            (await db.Agent.DatabaseExistsAsync()).Should().BeFalse();
        }

        [Fact]
        public async Task File_is_closed_by_every_Dispose()
        {
            await using var db = await TestDatabase.CreateAsync();

            foreach (var i in Enumerable.Range(1, 2))
            {
                (await db.FetchNumberAsync("SELECT COUNT(*) FROM invoices")).Should().Be(0);
                db.Agent.Dispose();

                // Windows does not allow it if the file is still open
                db.Agent.CurrentDatabase.Invoking(f => { using (File.Open(f, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { } })
                    .Should().NotThrow($"the agent is disposed for the {i}. time");
            }
        }

        [Theory]
        [InlineData(null)]
        [InlineData("secret")]
        public async Task Backup_can_be_made_while_the_database_is_in_use(string password)
        {
            await using var db = await TestDatabase.CreateAsync();
            await db.Orm.ExecuteInsertAsync(Invoice.Create("1"));
            if (null != password) await db.Agent.AddPasswordAsync(password);
            var file = db.Agent.CurrentDatabase + ".backup";

            await using (var reader = await db.Agent.GetReaderRawAsync("SELECT * FROM invoices", null))
            {
                await reader.ReadAsync();
                await db.ExecuteAsync("VACUUM INTO ?File", SqlParam.Create("File", file));
            }

            var backup = new SqliteAgent(db.Agent.BaseConnectionString, file, null);
            (await backup.FetchTableRawAsync("SELECT * FROM invoices", null)).Rows.Count.Should().Be(1);
            (await backup.DatabaseEncryptedAsync()).Should().Be(null != password);
            await backup.GetDefaultSchemaManager().DropDatabaseAsync();
        }
    }
}
