using A5Soft.DAL.Core;
using A5Soft.DAL.MySql.Test.Infrastructure;
using FluentAssertions;
using System.Linq;
using System.Threading.Tasks;
using Xunit;

namespace A5Soft.DAL.MySql.Test
{
    public class SqlAgentTests
    {
        [DatabaseFact]
        public async Task Table_is_fetched_with_its_columns()
        {
            await using var db = await TestDatabase.CreateAsync();

            var table = await db.Agent.FetchTableRawAsync("SELECT 1 AS a, 'x' AS b, NULL AS c UNION ALL SELECT 2, 'y', NULL", null);

            table.Columns.Select(c => c.ColumnName).Should().Equal("a", "b", "c");
            table.Rows.Should().HaveCount(2);
            table.Rows[1].GetInt32("a").Should().Be(2);
            table.Rows[1].GetString("b").Should().Be("y");
            table.Rows[1].IsDBNull("c").Should().BeTrue();
        }

        [DatabaseFact]
        public async Task Reader_returns_the_same_as_a_table()
        {
            await using var db = await TestDatabase.CreateAsync();
            var actual = string.Empty;

            await using (var reader = await db.Agent.GetReaderRawAsync("SELECT 1 AS a UNION ALL SELECT 2", null))
            {
                while (await reader.ReadAsync()) actual += reader.GetInt32("a");
            }

            actual.Should().Be("12");
        }

        [DatabaseFact]
        public async Task Server_that_works_has_not_failed()
        {
            await using var db = await TestDatabase.CreateAsync();

            (await db.Agent.GetServerHealthAsync()).HealthStatus.Should().NotBe(HealthCheckState.Failed);
        }
    }
}
