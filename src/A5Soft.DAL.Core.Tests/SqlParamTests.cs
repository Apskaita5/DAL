using FluentAssertions;
using System;
using Xunit;

namespace A5Soft.DAL.Core.Test
{
    public class SqlParamTests
    {
        [Fact]
        public void Value_is_converted_for_the_engine()
        {
            var id = Guid.NewGuid();

            SqlParam.Create("a", id).GetValue(FakeSqlAgent.Create("any")).Should().Be(id.ToString("N"));
            SqlParam.Create("a", id).GetValue(FakeSqlAgent.Create("any", true)).Should().BeEquivalentTo(id.ToByteArray());
            SqlParam.Create("a", true).GetValue(FakeSqlAgent.Create("any")).Should().Be(1);
            SqlParam.Create("a", "text").GetValue(FakeSqlAgent.Create("any")).Should().Be("text");
        }

        [Fact]
        public void Parameter_needs_a_name()
        {
            FluentActions.Invoking(() => SqlParam.Create(" ", 1)).Should().Throw<ArgumentNullException>();
        }
    }
}
