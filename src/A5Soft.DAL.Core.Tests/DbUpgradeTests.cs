using A5Soft.DAL.Core.DbSchema.Fluent;
using FluentAssertions;
using System.Linq;
using Xunit;

namespace A5Soft.DAL.Core.Test
{
    public class DbUpgradeTests
    {
        [Fact]
        public void Upgrades_of_an_assembly_are_found_in_the_order_of_their_versions()
        {
            DbUpgrade.FindAll(typeof(TestUpgrade1).Assembly).Select(u => u.Version).Should().Equal(1, 2);
        }
    }
}
