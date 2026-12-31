using A5Soft.DAL.Core.MicroOrm;
using A5Soft.DAL.Core.MicroOrm.Core;
using A5Soft.DAL.Core.MicroOrm.Fluent;
using FluentAssertions;
using System;
using System.Collections.Generic;
using Xunit;

namespace A5Soft.DAL.Core.Test
{
    /// <summary>
    /// Mistakes in maps have to be exceptions and not wrong data.
    /// </summary>
    public class MapMistakeTests
    {
        [Fact]
        public void Property_without_a_map()
            => ShouldFail<Unmapped>(typeof(UnmappedMap), "*Unmapped*Forgotten*");

        [Fact]
        public void Property_that_is_mapped_twice()
            => ShouldFail<MappedTwice>(typeof(MappedTwiceMap), "*Name*");

        [Fact]
        public void Property_of_a_type_without_a_converter()
            => ShouldFail<NoConverter>(typeof(NoConverterMap), "NoConverter.Values needs a converter*");

        [Fact]
        public void Table_without_a_key()
            => ShouldFail<NoKey>(typeof(NoKeyMap), "*NoKey is mapped without a key*");

        [Fact]
        public void Type_without_any_map()
            => ShouldFail<NoMap>(typeof(NoMap), "*NoMap*");

        [Fact]
        public void Children_without_their_rules()
            => ShouldFail<NoRules>(typeof(NoRulesMap), "NoRules.Lines needs either SavedWithParent or WithParentKey*");


        private static void ShouldFail<T>(Type map, string message) where T : class
        {
            // the ORM service creates it when the type is used for the first time
            FluentActions.Invoking(() => new OrmEntityMap<T>(map)).Should().Throw<Exception>()
                .Which.GetBaseException().Message.Should().Match(message);
        }


        private class Unmapped
        {
            public Guid? Id { get; set; }

            public string Forgotten { get; set; }
        }

        private static class UnmappedMap
        {
            private static readonly EntityMapBuilder<Unmapped> _map = MapFactory.ForTable<Unmapped>("clients")
                .Key(x => x.Id);
        }

        private class MappedTwice
        {
            public Guid? Id { get; set; }

            public string Name { get; set; }

            public string Email { get; set; }
        }

        // a copied line, only the property name was not changed
        private static class MappedTwiceMap
        {
            private static readonly IdentityMapParentGuid<MappedTwice> _identityMap =
                new IdentityMapParentGuid<MappedTwice>("clients", "id", nameof(MappedTwice.Id), () => new MappedTwice(),
                    c => c.Id, (c, v) => c.Id = v);

            private static readonly FieldMapString<MappedTwice> _nameMap =
                new FieldMapString<MappedTwice>("name", nameof(MappedTwice.Name), (c, v) => c.Name = v,
                    c => c.Name, FieldPersistenceType.CRUD);

            private static readonly FieldMapString<MappedTwice> _emailMap =
                new FieldMapString<MappedTwice>("email", nameof(MappedTwice.Name), (c, v) => c.Email = v,
                    c => c.Email, FieldPersistenceType.CRUD);
        }

        private class NoConverter
        {
            public Guid? Id { get; set; }

            public Dictionary<string, int> Values { get; set; }
        }

        private static class NoConverterMap
        {
            private static readonly EntityMapBuilder<NoConverter> _map = MapFactory.ForTable<NoConverter>("clients")
                .Key(x => x.Id).Field(x => x.Values).ForDatabaseColumn("name");
        }

        private class NoKey
        {
            public string Name { get; set; }
        }

        private static class NoKeyMap
        {
            private static readonly EntityMapBuilder<NoKey> _map = MapFactory.ForTable<NoKey>("clients")
                .Field(x => x.Name).ForDatabaseColumn("name");
        }

        private class NoMap { }

        private class NoRules
        {
            public Guid? Id { get; set; }

            public List<NoMap> Lines { get; set; }
        }

        private static class NoRulesMap
        {
            private static readonly EntityMapBuilder<NoRules> _map = MapFactory.ForTable<NoRules>("invoices")
                .Key(x => x.Id).Children(x => x.Lines);
        }
    }
}
