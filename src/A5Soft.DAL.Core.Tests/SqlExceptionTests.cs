using FluentAssertions;
using System;
using Xunit;

namespace A5Soft.DAL.Core.Test
{
    public class SqlExceptionTests
    {
        [Fact]
        public void Failed_rollback_keeps_the_kind()
        {
            var error = new SqlException("a", 1, "b", null, SqlErrorKind.Deadlock);

            var actual = error.GetRollbackException(new Exception("rollback"));

            actual.Kind.Should().Be(SqlErrorKind.Deadlock);
            actual.RollbackException.Message.Should().Be("rollback");
        }
    }
}
