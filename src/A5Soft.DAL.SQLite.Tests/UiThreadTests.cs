using A5Soft.DAL.SQLite.Test.Entities;
using A5Soft.DAL.SQLite.Test.Infrastructure;
using FluentAssertions;
using System;
using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace A5Soft.DAL.SQLite.Tests
{
    public class UiThreadTests
    {
        // takes about half a second
        private const string SlowQuery = "WITH RECURSIVE n(x) AS (SELECT 1 UNION ALL SELECT x + 1 FROM n WHERE x < 3000000)"
            + " SELECT COUNT(*) FROM n";


        [Fact]
        public Task Query_does_not_block_the_thread()
            => RunOnUiThreadAsync(db => IsFreeAsync(() => db.FetchNumberAsync(SlowQuery)));

        [Fact]
        public Task Reader_does_not_block_the_thread()
            => RunOnUiThreadAsync(db => IsFreeAsync(async () =>
            {
                var reader = await db.Agent.GetReaderRawAsync(SlowQuery, null);
                await reader.CloseAsync();
            }));

        [Fact]
        public Task Query_within_a_transaction_does_not_block_the_thread()
            => RunOnUiThreadAsync(async db =>
            {
                var thread = Thread.CurrentThread.ManagedThreadId;
                var result = false;

                await db.Agent.ExecuteInTransactionAsync(async () =>
                {
                    await db.Orm.ExecuteInsertAsync(Invoice.Create("1"));
                    result = await IsFreeAsync(() => db.FetchNumberAsync(SlowQuery));

                    // the method itself stays on the UI thread and within the transaction
                    Thread.CurrentThread.ManagedThreadId.Should().Be(thread);
                    db.Agent.IsTransactionInProgress.Should().BeTrue();
                });

                (await db.FetchNumberAsync("SELECT COUNT(*) FROM invoices")).Should().Be(1);
                return result;
            });

        [Fact]
        public Task Waiting_for_a_lock_does_not_block_the_thread()
            => RunOnUiThreadAsync(async db =>
            {
                var other = db.Agent.GetCopy();
                var isLocked = new TaskCompletionSource<bool>();
                var end = new TaskCompletionSource<bool>();
                var transaction = Task.Run(() => other.ExecuteInTransactionAsync(async () =>
                {
                    isLocked.SetResult(true);
                    await end.Task;
                }));
                await isLocked.Task;

                // it would wait forever if the thread that releases the lock was blocked
                var insert = db.Orm.ExecuteInsertAsync(Invoice.Create("1"));
                var result = !insert.IsCompleted;
                end.SetResult(true);
                await Task.WhenAll(insert, transaction);
                return result;
            });


        /// <summary>
        /// Checks that the method gives the thread back before it is completed.
        /// </summary>
        private static async Task<bool> IsFreeAsync(Func<Task> method)
        {
            var task = method();
            var result = !task.IsCompleted;
            await task;
            return result;
        }

        /// <summary>
        /// Executes the method the same way as a desktop app does, i.e. everything after an await returns to the same thread.
        /// </summary>
        private static async Task RunOnUiThreadAsync(Func<TestDatabase, Task<bool>> method)
        {
            var result = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var context = new UiContext();

            context.Post(async _ =>
            {
                try
                {
                    await using var db = await TestDatabase.CreateAsync();
                    result.SetResult(await method(db));
                }
                catch (Exception ex)
                {
                    result.SetException(ex);
                }
                finally
                {
                    context.Stop();
                }
            }, null);
            new Thread(context.Run) { IsBackground = true }.Start();

            (await result.Task).Should().BeTrue();
        }


        private class UiContext : SynchronizationContext
        {
            private readonly BlockingCollection<(SendOrPostCallback Method, object State)> _messages =
                new BlockingCollection<(SendOrPostCallback Method, object State)>();


            public override void Post(SendOrPostCallback d, object state) => _messages.Add((d, state));

            public void Stop() => _messages.CompleteAdding();

            public void Run()
            {
                SetSynchronizationContext(this);
                foreach (var message in _messages.GetConsumingEnumerable()) message.Method(message.State);
            }
        }
    }
}
