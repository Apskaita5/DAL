using A5Soft.DAL.MySql.Test.Entities;
using A5Soft.DAL.MySql.Test.Infrastructure;
using FluentAssertions;
using System;
using System.Threading.Tasks;
using Xunit;

namespace A5Soft.DAL.MySql.Test
{
    public class UpdateScopeTests
    {
        [DatabaseFact]
        public async Task Scopes_can_only_be_combined_if_they_are_flags()
        {
            await using var db = await TestDatabase.CreateAsync();
            var client = new Client { Name = "a", Email = "old", Balance = 1 };
            await db.Orm.ExecuteInsertAsync(client, "jonas");
            client.Email = "new";
            client.Balance = 2;

            // it used to return 1 and to save only UpdatedAt and UpdatedBy
            await db.Orm.Invoking(o => o.ExecuteUpdateAsync(client, "jonas",
                    (int)(ClientUpdateScope.Contacts | ClientUpdateScope.Money)))
                .Should().ThrowAsync<ArgumentException>().WithMessage("3 is a combination of the update scopes 1, 2*");

            (await db.Orm.ExecuteUpdateAsync(client, "jonas", (int)ClientUpdateScope.Money)).Should().Be(1);
            (await db.FetchRowsAsync("SELECT email FROM clients WHERE balance = 2")).Should().Equal("old");
        }
    }
}
