using A5Soft.DAL.Core;
using A5Soft.DAL.MySql.Test.Entities;
using A5Soft.DAL.MySql.Test.Infrastructure;
using FluentAssertions;
using System;
using System.Threading.Tasks;
using Xunit;

namespace A5Soft.DAL.MySql.Test
{
    public class OrmEntityTests
    {
        private const string User = "jonas";


        [DatabaseFact]
        public async Task Entity_is_inserted_loaded_updated_and_deleted()
        {
            await using var db = await TestDatabase.CreateAsync();
            var client = new Client { Name = "Ąžuolas", Balance = 12.34m };

            await db.Orm.ExecuteInsertAsync(client, User);
            client.Id.Should().NotBeNull().And.NotBe(Guid.Empty);
            (await db.Orm.FetchEntityAsync<Client>(client.Id)).Should()
                .BeEquivalentTo(new { client.Id, Name = "Ąžuolas", Email = string.Empty, Balance = 12.34m });

            client.Name = "Beržas";
            client.Email = "b@example.com";
            (await db.Orm.ExecuteUpdateAsync(client, User)).Should().Be(1);
            (await db.Orm.FetchEntityAsync<Client>(client.Id)).Should()
                .BeEquivalentTo(new { client.Id, Name = "Beržas", Email = "b@example.com", Balance = 12.34m });

            (await db.Orm.ExecuteDeleteAsync(client)).Should().Be(1);
            (await db.Orm.FetchEntityAsync<Client>(client.Id ?? Guid.NewGuid())).Should().BeNull();
        }

        [DatabaseFact]
        public async Task Every_type_keeps_its_value()
        {
            await using var db = await TestDatabase.CreateAsync();
            var expected = new AllValues
            {
                Text = "it's \"ąčę\" \\ 😀 ?ID $ID @ID",
                YesNo = true,
                Small = short.MinValue,
                Number = int.MaxValue,
                Big = long.MinValue,
                RealNumber = -1.23456789012345,
                Amount = 1234567.8901m,
                Day = new DateTime(2026, 12, 30),
                Moment = new DateTime(2026, 12, 30, 23, 59, 58),
                Guid = Guid.NewGuid(),
                Bytes = new byte[] { 0, 1, 255 },
                State = State.Paid,
                NumberOrNull = 0,
                AmountOrNull = -0.01m,
                MomentOrNull = new DateTime(2000, 1, 1),
                GuidOrNull = Guid.NewGuid(),
                StateOrNull = State.Draft,
                Duration = TimeSpan.FromHours(-30.5)
            };

            await db.Orm.ExecuteInsertAsync(expected);

            expected.Id.Should().BePositive();
            (await db.Orm.FetchEntityAsync<AllValues>(expected.Id)).Should().BeEquivalentTo(expected);
        }

        [DatabaseFact]
        public async Task Nulls_stay_nulls_except_for_texts()
        {
            await using var db = await TestDatabase.CreateAsync();
            var expected = new AllValues { Day = new DateTime(2026, 1, 1), Moment = new DateTime(2026, 1, 1) };

            await db.Orm.ExecuteInsertAsync(expected);

            expected.Text = string.Empty;
            (await db.Orm.FetchEntityAsync<AllValues>(expected.Id)).Should().BeEquivalentTo(expected);
        }

        [DatabaseFact]
        public async Task Setters_and_fields_can_be_private()
        {
            await using var db = await TestDatabase.CreateAsync();
            var client = new Client { Name = "a", Email = "a@example.com", Balance = 5 };
            await db.Orm.ExecuteInsertAsync(client, User);

            var actual = await db.Orm.FetchEntityAsync<EncapsulatedClient>(client.Id);

            actual.Id.Should().Be(client.Id);
            actual.Name.Should().Be("a");
            actual.Email.Should().Be("a@example.com");
            actual.Balance.Should().Be(5);
            actual.Title.Should().Be("a (a@example.com)", "AfterLoad sets it");
        }

        [DatabaseFact]
        public async Task Map_class_works_like_a_fluent_map()
        {
            await using var db = await TestDatabase.CreateAsync();
            var client = new ClassicClient { Name = "a", Balance = 1.5m };
            client.Addresses.Add(new ClassicAddress { City = "Vilnius" });
            client.Addresses.Add(new ClassicAddress { City = "Kaunas" });
            await db.Orm.ExecuteInsertAsync(client, User);

            client = await db.Orm.FetchEntityAsync<ClassicClient>(client.Id);
            client.Should().BeEquivalentTo(new { Name = "a", Balance = 1.5m, InsertedBy = User, UpdatedBy = User });
            client.Addresses.Should().HaveCount(2);

            var deleted = client.Addresses.Find(a => a.City == "Vilnius");
            client.Addresses.Remove(deleted);
            client.DeletedAddresses.Add(deleted);
            client.Addresses[0].City = "Klaipėda";
            await db.Orm.ExecuteUpdateAsync(client, User);

            (await db.FetchRowsAsync("SELECT city FROM addresses")).Should().Equal("Klaipėda");
        }

        [DatabaseFact]
        public async Task Audit_fields_are_set()
        {
            await using var db = await TestDatabase.CreateAsync();
            var client = new Client { Name = "a" };

            await db.Orm.ExecuteInsertAsync(client, "jonas");
            await db.ExecuteAsync("UPDATE clients SET inserted_at = '2020-01-01 00:00:00', updated_at = '2020-01-01 00:00:00'");
            client = await db.Orm.FetchEntityAsync<Client>(client.Id);
            await db.Orm.ExecuteUpdateAsync(client, "petras");

            client = await db.Orm.FetchEntityAsync<Client>(client.Id);
            client.InsertedBy.Should().Be("jonas");
            client.InsertedAt.Should().Be(new DateTime(2020, 1, 1));
            client.UpdatedBy.Should().Be("petras");
            client.UpdatedAt.Should().BeAfter(new DateTime(2025, 1, 1));
        }

        [DatabaseFact]
        public async Task Audit_fields_need_a_user()
        {
            await using var db = await TestDatabase.CreateAsync();

            await db.Orm.Invoking(o => o.ExecuteInsertAsync(new Client { Name = "a" })).Should()
                .ThrowAsync<ArgumentNullException>();
        }

        [DatabaseFact]
        public async Task Required_property_needs_a_value()
        {
            await using var db = await TestDatabase.CreateAsync();

            await db.Orm.Invoking(o => o.ExecuteInsertAsync(new Client { Name = " " }, User)).Should()
                .ThrowAsync<InvalidOperationException>().WithMessage("Client.Name is required*");
            (await db.FetchNumberAsync("SELECT COUNT(*) FROM clients")).Should().Be(0);
        }

        [DatabaseFact]
        public async Task Update_scope_saves_only_its_fields()
        {
            await using var db = await TestDatabase.CreateAsync();
            var client = new Client { Name = "a", Email = "old", Balance = 1 };
            await db.Orm.ExecuteInsertAsync(client, User);

            client.Email = "new";
            client.Balance = 2;
            await db.Orm.ExecuteUpdateAsync(client, User, (int)ClientUpdateScope.Contacts);

            (await db.Orm.FetchEntityAsync<Client>(client.Id)).Should().BeEquivalentTo(new { Email = "new", Balance = 1m });
        }

        [DatabaseFact]
        public async Task Single_fields_are_updated()
        {
            await using var db = await TestDatabase.CreateAsync();
            var client = new Client { Name = "a", Email = "old", Balance = 1 };
            await db.Orm.ExecuteInsertAsync(client, User);

            await db.Orm.UpdateFieldsAsync<Client>(client.Id, c => c.Set(x => x.Email, null).Set(x => x.Balance, 7.5m));

            (await db.Orm.FetchEntityAsync<Client>(client.Id)).Should()
                .BeEquivalentTo(new { Name = "a", Email = string.Empty, Balance = 7.5m });
        }

        [DatabaseFact]
        public async Task Key_of_a_new_entity_can_be_set_before()
        {
            await using var db = await TestDatabase.CreateAsync();
            var id = Guid.NewGuid();

            await db.Orm.ExecuteInsertAsync(new Client { Id = id, Name = "a" }, User);

            (await db.Orm.FetchEntityAsync<Client>(id)).Name.Should().Be("a");
        }

        [DatabaseFact]
        public async Task Text_is_not_a_Guid_key()
        {
            await using var db = await TestDatabase.CreateAsync();

            // would not find anything, because the text has another format than the column
            await db.Orm.Invoking(o => o.FetchEntityAsync<Client>(Guid.NewGuid().ToString())).Should()
                .ThrowAsync<ArgumentException>();
        }

        [DatabaseFact]
        public async Task Entity_that_does_not_exist_is_null()
        {
            await using var db = await TestDatabase.CreateAsync();

            (await db.Orm.FetchEntityAsync<Client>(Guid.NewGuid())).Should().BeNull();
            (await db.Orm.FetchAllEntitiesAsync<Client>()).Should().BeEmpty();
            (await db.Orm.ExecuteDeleteAsync<Client>(Guid.NewGuid())).Should().Be(0);
        }
    }
}
