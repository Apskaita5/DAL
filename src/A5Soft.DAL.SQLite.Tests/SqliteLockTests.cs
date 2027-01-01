using A5Soft.DAL.Core;
using A5Soft.DAL.SQLite.Test.Entities;
using A5Soft.DAL.SQLite.Test.Infrastructure;
using FluentAssertions;
using System;
using System.Threading.Tasks;
using Xunit;

namespace A5Soft.DAL.SQLite.Test
{
    public class SqliteLockTests
    {
        [Fact]
        public async Task Batch_does_not_wait_for_its_own_app_forever()
        {
            await using var db = await TestDatabase.CreateAsync();
            var other = db.Agent.GetCopy();
            other.QueryTimeOut = 1000;

            await db.Agent.ExecuteInTransactionAsync(async () =>
            {
                await db.Orm.ExecuteInsertAsync(Invoice.Create("1"));

                var batch = Task.Run(() => other.ExecuteCommandBatchAsync(new[] { "DELETE FROM invoices" }));
                (await Task.WhenAny(batch, Task.Delay(TimeSpan.FromSeconds(10)))).Should().BeSameAs(batch);

                // nothing was saved, i.e. it can be tried again
                (await batch.Invoking(b => b).Should().ThrowAsync<SqlTransientException>()).Which.Kind.Should()
                    .Be(SqlErrorKind.Locked);
            });
        }
    }
}
