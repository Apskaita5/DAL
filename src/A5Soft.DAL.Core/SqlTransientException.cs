using System;

namespace A5Soft.DAL.Core
{
    /// <summary>
    /// A temporary problem: nothing was saved, and the same operation could succeed after <see cref="RetryAfter"/>.
    /// Also thrown if the problem is not an SQL error, e.g. the server is unreachable or a socket is closed;
    /// the original exception is always the <see cref="Exception.InnerException"/>.
    /// </summary>
    /// <remarks>
    /// <para>Within a transaction retry the whole transaction, not the statement. Pass a copy of the business objects to every
    /// attempt, see <see cref="IOrmService"/>. Limit the number of the attempts.</para>
    /// <para>If the connection is lost during a COMMIT or during a statement that saves without a transaction, it is not known
    /// whether the changes were saved. That is a <see cref="SqlException"/> of the kind
    /// <see cref="SqlErrorKind.ConnectionLost"/>, not a <see cref="SqlTransientException"/>.</para>
    /// </remarks>
    [Serializable]
    public class SqlTransientException : SqlException
    {
        /// <summary>
        /// Creates a new exception.
        /// </summary>
        /// <param name="message">a description of the problem</param>
        /// <param name="code">a code of the exception as defined by the engine</param>
        /// <param name="statement">an SQL statement that caused the exception (if any)</param>
        /// <param name="innerException">the original exception</param>
        /// <param name="kind">a kind of the error</param>
        /// <param name="retryAfter">a time to wait before the next attempt</param>
        public SqlTransientException(string message, int code, string statement, Exception innerException,
            SqlErrorKind kind, TimeSpan retryAfter) : base(message, code, statement, innerException, kind)
        {
            RetryAfter = retryAfter;
        }


        /// <summary>
        /// Gets a proposed time to wait before the next attempt.
        /// </summary>
        public TimeSpan RetryAfter { get; }
    }
}
