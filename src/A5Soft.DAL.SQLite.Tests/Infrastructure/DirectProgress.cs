using A5Soft.DAL.Core.DbSchema;
using System;

namespace A5Soft.DAL.SQLite.Test.Infrastructure
{
    /// <summary>
    /// Reports at once, unlike <see cref="Progress{T}"/>, which reports later on another thread.
    /// </summary>
    public sealed class DirectProgress : IProgress<CloneProgressArgs>
    {
        private readonly Action<CloneProgressArgs> _report;

        public DirectProgress(Action<CloneProgressArgs> report)
        {
            _report = report;
        }

        public void Report(CloneProgressArgs value) => _report(value);
    }
}
