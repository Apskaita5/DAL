using A5Soft.DAL.Core;
using A5Soft.DAL.Core.DbSchema;
using A5Soft.DAL.Core.DbSchema.Fluent;
using A5Soft.DAL.MySql.Test.Infrastructure;
using FluentAssertions;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace A5Soft.DAL.MySql.Test
{
    /// <summary>
    /// Mistakes that used to work for the developer and to fail for the customers, or to leave a half changed database.
    /// </summary>
    public class UpgradeMistakeTests
    {
        private static readonly Action<UpgradeBuilder> _version1 = db => db
            .CreateTable("clients", t => t
                .Field("id").Integer().PrimaryKey()
                .Field("name").VarChar(20)
                .Field("amount").Integer())
            .CreateTable("claims", t => t
                .Field("id").Integer().PrimaryKey())
            .ExecuteSql("AddClient")
            .ExecuteSql("AddClaim");


        public static IEnumerable<object[]> Mistakes => new (string Message, Action<UpgradeBuilder> Upgrade)[]
        {
            ("*parties.id, which does not exist*", d => d
                .AddField("claims", "client_id", f => f.Integer().Nullable().ForeignKey("parties", "id"))),
            ("*clients.nothing, which does not exist*", d => d.AddForeignKey("clients", "amount", "clients", "nothing")),
            ("*clients.name, which is neither a primary key*", d => d.AddForeignKey("clients", "amount", "clients", "name")),
            ("*second.id, which does not exist*", d => d
                .CreateTable("first", t => t
                    .Field("id").Integer().PrimaryKey()
                    .Field("second_id").Integer().ForeignKey("second", "id"))
                .CreateTable("second", t => t.Field("id").Integer().PrimaryKey())),
            ("claims.client_id*has to be Nullable*", d => d
                .AddField("claims", "client_id", f => f.Integer().ForeignKey("clients", "id"))),
            ("clients.code*has to be Nullable*", d => d.AddField("clients", "code", f => f.VarChar(20).UniqueIndex())),
            ("*would set amount to null*", d => d
                .AddForeignKey("clients", "amount", "clients", "id", ForeignKeyActionType.SetNull)),
            ("*would set client_id to null*", d => d
                .AddField("claims", "client_id", f => f.Integer().Nullable()
                    .ForeignKey("clients", "id", ForeignKeyActionType.SetNull))
                .AlterField("claims", "client_id", f => f.Integer()))
        }.Select(m => new object[] { m.Message, m.Upgrade });

        [DatabaseTheory]
        [MemberData(nameof(Mistakes))]
        public async Task Mistake_is_found_before_anything_is_changed(string message, Action<UpgradeBuilder> upgrade)
        {
            await using var db = CreateDatabase();
            await db.UpgradeAsync(_version1);

            await db.Invoking(d => d.UpgradeAsync(_version1, b => upgrade(b
                    .CreateTable("new", t => t.Field("id").Integer().PrimaryKey()))))
                .Should().ThrowAsync<InvalidOperationException>().WithMessage(message);

            (await db.SchemaManager.GetDbSchemaAsync()).Tables.Should().NotContain(t => t.Name == "new");
        }

        [DatabaseFact]
        public async Task Foreign_key_that_is_not_null_is_added_in_three_steps()
        {
            await using var db = CreateDatabase();
            await db.UpgradeAsync(_version1);
            db.Queries["SetClients"] = "UPDATE claims SET client_id = 1";

            await db.UpgradeAsync(_version1, d => d
                .AddField("claims", "client_id", f => f.Integer().Nullable().ForeignKey("clients", "id"))
                .ExecuteSql("SetClients")
                .AlterField("claims", "client_id", f => f.Integer()));

            (await db.FetchRowsAsync("SELECT * FROM claims")).Should().Equal("1,1");
            await db.Invoking(d => d.ExecuteAsync("INSERT INTO claims(id, client_id) VALUES(2, 5)")).Should()
                .ThrowAsync<SqlException>();
        }

        [DatabaseFact]
        public async Task Unique_field_that_is_not_null_is_added_in_three_steps()
        {
            await using var db = CreateDatabase();
            await db.UpgradeAsync(_version1);
            await db.ExecuteAsync("INSERT INTO clients(id, name, amount) VALUES(2, 'second', 6)");
            db.Queries["SetCodes"] = "UPDATE clients SET code = name";

            await db.UpgradeAsync(_version1, d => d
                .AddField("clients", "code", f => f.VarChar(20).Nullable().UniqueIndex())
                .ExecuteSql("SetCodes")
                .AlterField("clients", "code", f => f.VarChar(20)));

            (await db.FetchRowsAsync("SELECT code FROM clients ORDER BY id")).Should().Equal("first", "second");
            foreach (var code in new[] { "'first'", "NULL" })
                await db.Invoking(d => d.ExecuteAsync($"INSERT INTO clients(id, name, amount, code) VALUES(3, 'x', 1, {code})"))
                    .Should().ThrowAsync<SqlException>();
        }

        [DatabaseFact]
        public async Task Instances_that_start_at_the_same_time_upgrade_the_database_once()
        {
            await using var db = CreateDatabase();
            await db.UpgradeAsync(_version1);
            db.Queries["ToCents"] = "UPDATE clients SET amount = amount * 100";

            // all of them know that there is something to upgrade before the first one starts, unless they have to wait for it
            using var described = new CountdownEvent(4);
            void Version2(UpgradeBuilder d)
            {
                described.Signal();
                described.Wait(1000);
                d.ExecuteSql("ToCents");
            }

            await Task.WhenAll(Enumerable.Range(0, 4).Select(i => Task.Run(async () =>
            {
                var manager = db.Agent.GetCopy().GetDefaultSchemaManager();
                try
                {
                    await manager.UpgradeDatabaseAsync("app",
                        new[] { new TestUpgrade(1, _version1), new TestUpgrade(2, Version2) });
                }
                // SQLite: the others get an exception, but do not change anything
                catch (SqlException) when (db.Agent.IsFileBased) { }
            })));

            (await db.SchemaManager.GetDatabaseVersionAsync("app")).Should().Be(2);
            (await db.FetchNumberAsync("SELECT amount FROM clients")).Should().Be(500);
        }

        [DatabaseFact]
        public async Task Field_that_a_schema_cannot_describe_does_not_block_the_next_upgrade()
        {
            await using var db = CreateDatabase();
            db.Queries["AddJson"] = "ALTER TABLE clients ADD COLUMN data JSON";
            db.Queries["SetJson"] = "UPDATE clients SET data = '{\"a\": 1}'";
            await db.UpgradeAsync(_version1, d => d.ExecuteSql("AddJson").ExecuteSql("SetJson"));

            // SQLite replaces the table to drop a field
            await db.UpgradeAsync(_version1, d => d.ExecuteSql("AddJson").ExecuteSql("SetJson"),
                d => d.DropField("clients", "name"));

            (await db.FetchRowsAsync("SELECT * FROM clients")).Should().Equal("1,5,{\"a\": 1}");
        }

        [DatabaseFact]
        public async Task Guid_key_can_be_stored_as_a_blob()
        {
            await using var db = TestDatabase.Describe();
            db.Agent.GuidStoredAsBlob = true;
            await db.UpgradeAsync(d => d
                .CreateTable("parents", t => t.Field("id").BlobGuid().PrimaryKey())
                .CreateTable("children", t => t
                    .Field("id").BlobGuid().PrimaryKey()
                    .Field("parent_id").BlobGuid().ForeignKey("parents", "id")));
            var id = Guid.NewGuid();

            await db.ExecuteAsync("INSERT INTO parents(id) VALUES(?ID)", SqlParam.Create("ID", id));
            await db.ExecuteAsync("INSERT INTO children(id, parent_id) VALUES(?ID, ?PD)", SqlParam.Create("ID", Guid.NewGuid()),
                SqlParam.Create("PD", id));

            (await db.Agent.FetchTableRawAsync("SELECT parent_id FROM children", null)).Rows[0].GetGuid(0).Should().Be(id);
            (await db.FetchRowsAsync("SELECT DISTINCT COLUMN_TYPE FROM information_schema.COLUMNS WHERE TABLE_SCHEMA = DATABASE()"
                + " AND TABLE_NAME IN ('parents', 'children')")).Should().Equal("binary(16)");
            await db.Invoking(d => d.ExecuteAsync("INSERT INTO children(id, parent_id) VALUES(?ID, ?ID)",
                SqlParam.Create("ID", Guid.NewGuid()))).Should().ThrowAsync<SqlException>();
        }


        private static TestDatabase CreateDatabase()
        {
            var result = TestDatabase.Describe();
            result.Queries["AddClient"] = "INSERT INTO clients(id, name, amount) VALUES(1, 'first', 5)";
            result.Queries["AddClaim"] = "INSERT INTO claims(id) VALUES(1)";
            return result;
        }
    }
}
