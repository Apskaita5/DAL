using A5Soft.DAL.Core;
using A5Soft.DAL.Core.DbSchema.Fluent;
using A5Soft.DAL.MySql.Test.Infrastructure;
using FluentAssertions;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Xunit;

namespace A5Soft.DAL.MySql.Test
{
    public class UpgradeTests
    {
        private static readonly Action<UpgradeBuilder> _version1 = db => db
            .CreateTable("clients", t => t
                .Field("id").Integer().AutoIncrement().PrimaryKey()
                .Field("name").VarChar(20).Index()
                .Field("old").Integer().Nullable())
            .CreateTable("claims", t => t
                .Field("id").Integer().AutoIncrement().PrimaryKey()
                .Field("client_id").Integer().ForeignKey("clients", "id")
                .Field("number").VarChar(20))
            .ExecuteSql("Fill");


        [DatabaseFact]
        public async Task Upgrade_changes_the_structure_and_keeps_the_data()
        {
            await using var db = CreateDatabase();
            await db.UpgradeAsync(_version1);
            (await db.SchemaManager.GetDatabaseVersionAsync("app")).Should().Be(1);
            await db.ExecuteAsync("INSERT INTO claims(client_id, number) VALUES(1, 'x')");

            await db.UpgradeAsync(_version1, d => d
                .AddField("claims", "stage", f => f.VarChar(10).Nullable())
                .AlterField("clients", "name", f => f.VarChar(100))
                .DropField("clients", "old")
                .AddUniqueIndex("claims", "number")
                .RenameTable("clients", "parties")
                .RenameField("claims", "client_id", "party_id"));

            (await db.SchemaManager.GetDatabaseVersionAsync("app")).Should().Be(2);
            (await db.FetchRowsAsync("SELECT id, party_id, number, stage FROM claims")).Should().Equal("1,1,x,null");
            (await db.FetchRowsAsync("SELECT * FROM parties")).Should().Equal("1,first");
            // the foreign key and the new index work
            await db.Invoking(d => d.ExecuteAsync("DELETE FROM parties")).Should().ThrowAsync<SqlException>();
            await db.Invoking(d => d.ExecuteAsync("INSERT INTO claims(party_id, number) VALUES(1, 'x')"))
                .Should().ThrowAsync<SqlException>();
        }

        [DatabaseFact]
        public async Task All_the_versions_can_be_executed_at_once()
        {
            await using var db = CreateDatabase();

            await db.UpgradeAsync(_version1, d => d.DropField("clients", "old"), d => d.DropTable("claims"));

            (await db.SchemaManager.GetDatabaseVersionAsync("app")).Should().Be(3);
            (await db.FetchRowsAsync("SELECT * FROM clients")).Should().Equal("1,first");
        }

        [DatabaseFact]
        public async Task Downgrade_returns_to_an_older_version()
        {
            await using var db = CreateDatabase();
            var upgrades = new[]
            {
                new TestUpgrade(1, _version1),
                new TestUpgrade(2, d => d.AddField("claims", "stage", f => f.Integer().Nullable()),
                    d => d.DropField("claims", "stage"))
            };
            await db.SchemaManager.UpgradeDatabaseAsync("app", upgrades);

            await db.SchemaManager.DowngradeDatabaseAsync("app", upgrades, 1);

            (await db.SchemaManager.GetDatabaseVersionAsync("app")).Should().Be(1);
            (await db.SchemaManager.GetDbSchemaAsync()).Tables.Single(t => t.Name == "claims").Fields
                .Should().NotContain(f => f.Name == "stage");
            await db.SchemaManager.Invoking(m => m.DowngradeDatabaseAsync("app", upgrades, 0)).Should()
                .ThrowAsync<NotSupportedException>("version 1 does not have a downgrade");
        }

        [DatabaseFact]
        public async Task New_database_is_created_from_the_schema_with_the_last_version()
        {
            await using var db = TestDatabase.Describe();

            await db.SchemaManager.UpgradeDatabaseAsync("app", new[] { new TestUpgrade(1, _version1) },
                TestDatabase.GetSchema());

            (await db.SchemaManager.GetDatabaseVersionAsync("app")).Should().Be(1);
            (await db.FetchNumberAsync("SELECT COUNT(*) FROM invoices")).Should().Be(0);
        }

        [DatabaseFact]
        public async Task Failed_upgrade_does_not_change_the_version()
        {
            await using var db = CreateDatabase();
            await db.UpgradeAsync(_version1);
            db.Queries["Fails"] = "INSERT INTO nothing VALUES(1)";

            await db.Invoking(d => d.UpgradeAsync(_version1, b => b.ExecuteSql("Fails"))).Should()
                .ThrowAsync<SqlException>();

            (await db.SchemaManager.GetDatabaseVersionAsync("app")).Should().Be(1);
        }

        [DatabaseFact]
        public async Task Database_of_a_newer_app_is_refused()
        {
            await using var db = CreateDatabase();
            await db.UpgradeAsync(_version1, d => d.DropTable("claims"));

            await db.Invoking(d => d.UpgradeAsync(_version1)).Should().ThrowAsync<InvalidOperationException>()
                .WithMessage("*has version 2*");
        }

        [DatabaseFact]
        public async Task Every_app_has_its_own_version()
        {
            await using var db = CreateDatabase();
            await db.UpgradeAsync(_version1);

            await db.SchemaManager.UpgradeDatabaseAsync("plugin", new[]
            {
                new TestUpgrade(1, d => d.CreateTable("plugin_table", t => t
                    .Field("id").Integer().PrimaryKey().Field("client_id").Integer().ForeignKey("clients", "id")))
            });

            (await db.SchemaManager.GetDatabaseVersionAsync("app")).Should().Be(1);
            (await db.SchemaManager.GetDatabaseVersionAsync("plugin")).Should().Be(1);
            await db.Invoking(d => d.UpgradeAsync(_version1, b => b.DropTable("clients"))).Should()
                .ThrowAsync<InvalidOperationException>("the plugin still references it");
        }

        public static IEnumerable<object[]> Mistakes => new (string Message, Action<UpgradeBuilder> Upgrade)[]
        {
            ("*nothing*", d => d.DropField("nothing", "id")),
            ("*claims.nothing*", d => d.DropField("claims", "nothing")),
            ("*already exists*", d => d.AddField("claims", "number", f => f.Integer())),
            ("*already exists*", d => d.CreateTable("Claims", t => t.Field("id").Integer().PrimaryKey())),
            ("*clients is referenced*", d => d.DropTable("clients")),
            ("*does not have an index*", d => d.DropIndex("claims", "number")),
            ("*clients_name_idx*", d => d.AddIndex("claims", "number", "CLIENTS_NAME_IDX"))
        }.Select(m => new object[] { m.Message, m.Upgrade });

        [DatabaseTheory]
        [MemberData(nameof(Mistakes))]
        public async Task Mistake_is_found_before_anything_is_changed(string message, Action<UpgradeBuilder> upgrade)
        {
            await using var db = CreateDatabase();
            await db.UpgradeAsync(_version1);

            await db.Invoking(d => d.UpgradeAsync(_version1, b => upgrade(b.AddField("clients", "new",
                f => f.Integer().Nullable())))).Should().ThrowAsync<InvalidOperationException>().WithMessage(message);

            (await db.SchemaManager.GetDbSchemaAsync()).Tables.Single(t => t.Name == "clients").Fields
                .Should().NotContain(f => f.Name == "new");
        }

        [DatabaseTheory]
        [InlineData(1, 3)]
        [InlineData(1, 1)]
        [InlineData(0, 1)]
        [InlineData(2, 3)]
        public async Task Versions_have_to_be_1_2_3(int first, int second)
        {
            await using var db = CreateDatabase();

            await db.SchemaManager.Invoking(m => m.UpgradeDatabaseAsync("app",
                    new[] { new TestUpgrade(first, d => { }), new TestUpgrade(second, d => { }) }))
                .Should().ThrowAsync<ArgumentException>();
        }


        private static TestDatabase CreateDatabase()
        {
            var result = TestDatabase.Describe();
            result.Queries["Fill"] = "INSERT INTO clients(name) VALUES('first')";
            return result;
        }
    }
}
