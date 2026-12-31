using A5Soft.DAL.Core;
using A5Soft.DAL.MySql.Test.Infrastructure;
using FluentAssertions;
using System;
using System.Threading.Tasks;
using Xunit;

namespace A5Soft.DAL.MySql.Test
{
    public class HealthTests
    {
        [DatabaseFact]
        public async Task Lost_connections_are_reported_outside_of_their_transaction()
        {
            await using var db = await TestDatabase.CreateAsync();
            var reported = new TaskCompletionSource<(HealthCheckState State, bool IsInTransaction)>();
            MySqlAgent agent = null;
            agent = new MySqlAgent(TestEngine.ConnectionString, db.Agent.CurrentDatabase, null,
                h => reported.TrySetResult((h.HealthStatus, agent.IsTransactionInProgress)));

            for (int i = 0; i < 3; i++)
            {
                await agent.Invoking(a => a.ExecuteInTransactionAsync(async () =>
                {
                    var id = (await a.FetchTableRawAsync("SELECT CONNECTION_ID()", null)).Rows[0].GetInt64(0);
                    await db.ExecuteAsync("KILL " + id);
                    await Task.Delay(300);
                    await a.FetchTableRawAsync("SELECT 1", null);
                })).Should().ThrowAsync<SqlException>();
            }

            (await Task.WhenAny(reported.Task, Task.Delay(TimeSpan.FromSeconds(10)))).Should().Be(reported.Task);
            var actual = await reported.Task;
            actual.State.Should().Be(HealthCheckState.PoorPerformance);
            // otherwise a log entry that the handler saves by the same agent would be rolled back
            actual.IsInTransaction.Should().BeFalse();
        }
    }
}
