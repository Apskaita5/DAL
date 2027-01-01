using A5Soft.DAL.Core;
using A5Soft.DAL.Core.MicroOrm;
using A5Soft.DAL.Core.MicroOrm.Fluent;
using A5Soft.DAL.MySql.Test.Infrastructure;
using FluentAssertions;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Xunit;

namespace A5Soft.DAL.MySql.Test
{
    public class CheckMapsTests
    {
        [DatabaseFact]
        public async Task Correct_maps_pass()
        {
            await using var db = await TestDatabase.CreateAsync();

            await db.Agent.GetDefaultOrmService(new Dictionary<Type, Type> { [typeof(Correct)] = typeof(CorrectMap) }, null)
                .CheckMapsAsync();
        }

        [DatabaseFact]
        public async Task All_the_mistakes_are_found_at_once()
        {
            await using var db = await TestDatabase.CreateAsync();
            var orm = db.Agent.GetDefaultOrmService(new Dictionary<Type, Type>
            {
                [typeof(WrongColumn)] = typeof(WrongColumnMap),
                [typeof(WrongToken)] = typeof(WrongTokenMap)
            }, null);

            var error = (await orm.Invoking(o => o.CheckMapsAsync()).Should().ThrowAsync<AggregateException>()).Which;

            error.InnerExceptions.Should().HaveCount(2);
            error.InnerExceptions.Select(e => e.Message).Should().Contain(m => m.Contains("WrongColumn") && m.Contains("nmae"));
        }


        private class Correct
        {
            public Guid? Id { get; set; }

            public string Name { get; set; }
        }

        private static class CorrectMap
        {
            private static readonly EntityMapBuilder<Correct> _map = MapFactory.ForTable<Correct>("clients")
                .Key(x => x.Id).Field(x => x.Name).ForDatabaseColumn("name");
        }

        private class WrongColumn
        {
            public Guid? Id { get; set; }

            public string Name { get; set; }
        }

        private static class WrongColumnMap
        {
            private static readonly EntityMapBuilder<WrongColumn> _map = MapFactory.ForTable<WrongColumn>("clients")
                .Key(x => x.Id).Field(x => x.Name).ForDatabaseColumn("nmae");
        }

        private class WrongToken
        {
            public string Name { get; set; }
        }

        private static class WrongTokenMap
        {
            private static readonly EntityMapBuilder<WrongToken> _map = MapFactory.ForQuery<WrongToken>("FetchNothing")
                .Field(x => x.Name);
        }
    }
}
