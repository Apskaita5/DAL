using Xunit;

namespace A5Soft.DAL.MySql.Test.Infrastructure
{
    /// <summary>
    /// A test that needs a server. It is skipped if there is no connection string.
    /// </summary>
    public sealed class DatabaseTheoryAttribute : TheoryAttribute
    {
        public DatabaseTheoryAttribute()
        {
            Skip = TestEngine.SkipReason;
        }
    }
}
