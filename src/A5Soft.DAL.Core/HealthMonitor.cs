using System;
using System.Collections.Concurrent;
using System.Data;
using System.Data.Common;
using System.Diagnostics;
using System.Threading;

namespace A5Soft.DAL.Core
{
    /// <summary>
    /// Watches connections and queries of an SqlAgent and reports when the health of the server
    /// drops or recovers. Shared by an agent and its copies.
    /// </summary>
    internal sealed class HealthMonitor
    {
        #region Settings

        private const int TickMs = 500;             // how often the timer looks
        private const int TicksPerVote = 10;        // votes are counted every 5 s
        private const int FailureLimit = 3;         // failed queries ...
        private const int FailureSeconds = 30;      // ... within this time
        private const int SlowFactor = 3;           // slow = over 3 times the usual time
        private const int LearningRuns = 20;        // runs before a query gets a vote
        private const int MinVotes = 20;            // fewer votes say nothing, keep collecting
        private const int SlowCounts = 2;           // one bad count may be a burst of new connections
        private const int MaxStatements = 2000;     // limits the memory used
        private const int RecoverySeconds = 30;     // quiet time before reporting Ok

        #endregion

        #region State

        private readonly Action<HealthCheckResult> _report;
        private readonly object _sync = new object();
        private volatile HealthCheckState _state = HealthCheckState.Ok;
        private volatile bool _openedSinceProblem;
        private long _lastProblem;
        private readonly Timer _timer;
        private int _isTicking;
        private int _ticks;

        /// <param name="report">a method to invoke when the health changes, should not throw</param>
        public HealthMonitor(Action<HealthCheckResult> report)
        {
            _report = report ?? throw new ArgumentNullException(nameof(report));
            _onStateChange = OnStateChange;
            _timer = StartTimer(new WeakReference<HealthMonitor>(this));
        }

        private void Report(HealthCheckState observed, string reason, Exception ex = null)
        {
            lock (_sync)
            {
                if (observed != HealthCheckState.Ok)
                {
                    Interlocked.Exchange(ref _lastProblem, Stopwatch.GetTimestamp());
                    _openedSinceProblem = false;
                    if (observed <= _state) return;   // already reported
                }
                else if (!_openedSinceProblem) return;  // trouble again in the meantime
                _state = observed;
            }

            // in this order, because more connections could be opened in the meantime
            var done = Interlocked.Read(ref _opensDone);
            var waiting = Interlocked.Read(ref _opensStarted) - done;
            var details = $"{reason}; {Volatile.Read(ref _inUse)} connections in use, {waiting} callers waiting";

            _report(new HealthCheckResult(observed, details, ex));
        }

        private static double SecondsSince(long timestamp)
            => (Stopwatch.GetTimestamp() - timestamp) / (double)Stopwatch.Frequency;

        #endregion

        #region 1. Waiting For A Connection

        private readonly StateChangeEventHandler _onStateChange;
        private long _opensStarted, _opensDone, _startedAtLastTick;
        private int _inUse;

        /// <summary>Invoke before opening a connection.</summary>
        public void OpenStarted() => Interlocked.Increment(ref _opensStarted);

        /// <summary>Invoke after a connection has been opened.</summary>
        public void OpenSucceeded(DbConnection connection)
        {
            Interlocked.Increment(ref _opensDone);
            Interlocked.Increment(ref _inUse);
            connection.StateChange += _onStateChange;
            if (_state != HealthCheckState.Ok) _openedSinceProblem = true;
        }

        /// <summary>Invoke if a connection could not be opened.</summary>
        /// <param name="ex">the reason</param>
        /// <param name="isCancelled">whether the caller gave up, which says nothing about the server</param>
        public void OpenFailed(Exception ex, bool isCancelled)
        {
            Interlocked.Increment(ref _opensDone);
            if (!isCancelled) Report(HealthCheckState.Failed, ex.Message, ex);
        }

        private void OnStateChange(object sender, StateChangeEventArgs e)
        {
            // a lost connection goes Open -> Broken -> Closed, count it once
            if (e.OriginalState == ConnectionState.Open) Interlocked.Decrement(ref _inUse);
        }

        #endregion

        #region 2. Failed Queries

        private readonly long[] _failures = new long[FailureLimit];
        private int _nextFailure;

        /// <summary>
        /// Invoke if a query failed because of the server, e.g. a timeout or a lost connection
        /// (not for a duplicate key or a syntax error).
        /// </summary>
        public void QueryFailed(Exception ex)
        {
            long oldest;
            lock (_failures)
            {
                _failures[_nextFailure] = Stopwatch.GetTimestamp();
                _nextFailure = (_nextFailure + 1) % FailureLimit;
                oldest = _failures[_nextFailure];   // the oldest of the last 3
            }

            if (oldest != 0 && SecondsSince(oldest) <= FailureSeconds)
                Report(HealthCheckState.PoorPerformance,
                    $"{FailureLimit} queries failed within {FailureSeconds} s, last: {ex.Message}", ex);
        }

        #endregion

        #region 3. Queries Slower Than Usual

        private sealed class Usual
        {
            public float Ms;
            public int Runs;
        }

        private readonly ConcurrentDictionary<string, Usual> _usual = new ConcurrentDictionary<string, Usual>();
        private int _statements, _votes, _slowVotes, _slowCounts;

        /// <summary>
        /// Invoke before opening the connection for a query, so that the time is what the caller
        /// experiences. Returns a value for <see cref="QueryFinished"/>.
        /// </summary>
        public long QueryStarted() => Stopwatch.GetTimestamp();

        /// <summary>Invoke after a query has succeeded.</summary>
        /// <param name="sql">text of the query with parameter names, not values</param>
        /// <param name="started">value returned by <see cref="QueryStarted"/> (0 to ignore the query)</param>
        public void QueryFinished(string sql, long started)
        {
            if (started == 0) return;

            var ms = (float)(SecondsSince(started) * 1000);

            if (!_usual.TryGetValue(sql, out var usual))
            {
                if (Volatile.Read(ref _statements) < MaxStatements
                    && _usual.TryAdd(sql, new Usual { Ms = ms, Runs = 1 }))
                    Interlocked.Increment(ref _statements);
                return;
            }

            var isLearning = usual.Runs < LearningRuns;
            var isSlow = ms > SlowFactor * usual.Ms;

            if (isLearning)
            {
                usual.Runs++;
            }
            else
            {
                Interlocked.Increment(ref _votes);
                if (isSlow) Interlocked.Increment(ref _slowVotes);
            }

            // moves towards the median: big steps while learning, tiny steps for very slow runs
            var step = isLearning ? 1.2f : isSlow ? 1.002f : 1.02f;
            usual.Ms = ms > usual.Ms ? usual.Ms * step : usual.Ms / step;
        }

        private void CountVotes()
        {
            // full: make room by dropping the statements that hardly ever repeat
            if (Volatile.Read(ref _statements) >= MaxStatements)
            {
                foreach (var item in _usual)
                {
                    if (item.Value.Runs < LearningRuns && _usual.TryRemove(item.Key, out _))
                        Interlocked.Decrement(ref _statements);
                }
            }

            if (Volatile.Read(ref _votes) < MinVotes) return;

            var votes = Interlocked.Exchange(ref _votes, 0);
            var slowVotes = Interlocked.Exchange(ref _slowVotes, 0);

            _slowCounts = slowVotes * 2 > votes ? _slowCounts + 1 : 0;

            if (_slowCounts >= SlowCounts)
                Report(HealthCheckState.PoorPerformance, $"{100 * slowVotes / votes} % of the last "
                    + $"{votes} queries took over {SlowFactor} times longer than usual");
        }

        #endregion

        #region Timer

        /// <param name="target">weak, so that the timer does not keep a forgotten agent alive</param>
        private static Timer StartTimer(WeakReference<HealthMonitor> target)
        {
            // a timer inherits the context it is started in, e.g. the logging scope of the web request
            // that happened to create the agent, and would pass it on to the log forever
            var suppress = !ExecutionContext.IsFlowSuppressed();
            if (suppress) ExecutionContext.SuppressFlow();
            try
            {
                return new Timer(_ =>
                {
                    if (target.TryGetTarget(out var monitor)) monitor.Tick();
                }, null, TickMs, TickMs);
            }
            finally
            {
                if (suppress) ExecutionContext.RestoreFlow();
            }
        }

        private void Tick()
        {
            if (Interlocked.Exchange(ref _isTicking, 1) == 1) return;   // the previous one still runs
            try
            {
                // has everyone who was waiting at the last look been served?
                if (Interlocked.Read(ref _opensDone) < _startedAtLastTick)
                    Report(HealthCheckState.PoorPerformance, "Callers wait too long for a connection");
                _startedAtLastTick = Interlocked.Read(ref _opensStarted);

                if (++_ticks % TicksPerVote == 0) CountVotes();

                if (_state != HealthCheckState.Ok && _openedSinceProblem
                    && SecondsSince(Interlocked.Read(ref _lastProblem)) >= RecoverySeconds)
                    Report(HealthCheckState.Ok, $"No trouble for {RecoverySeconds} s");
            }
            finally
            {
                Volatile.Write(ref _isTicking, 0);
            }
        }

        #endregion
    }
}
