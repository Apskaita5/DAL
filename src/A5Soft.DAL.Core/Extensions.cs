using A5Soft.DAL.Core.MicroOrm.Core;
using System;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using System.Threading;

namespace A5Soft.DAL.Core
{
    public static class Extensions
    {
        /// <summary>
        /// Returns true if the string value is null or empty or consists from whitespaces only.
        /// </summary>
        /// <param name="value">a string value to evaluate</param>
        [DebuggerHidden]
        [DebuggerStepThrough]
        internal static bool IsNullOrWhiteSpace(this string value)
        {
            return null == value || string.IsNullOrEmpty(value.Trim());
        }

        /// <summary>
        /// Returns true if a database value is null. Data readers return <see cref="DBNull"/> for NULL,
        /// which is not found by <c>null == value</c>.
        /// </summary>
        /// <param name="value">a value to check</param>
        [DebuggerHidden]
        [DebuggerStepThrough]
        internal static bool IsNullOrDbNull(this object value)
        {
            return null == value || DBNull.Value == value;
        }

        /// <summary>
        /// Gets a description of SQL statement/query parameters.
        /// </summary>
        /// <param name="parameters">the SQL statement/query parameters to get a description for</param>
        [DebuggerHidden]
        [DebuggerStepThrough]
        public static string GetDescription(this SqlParam[] parameters)
        {
            if (null == parameters || parameters.Length < 1) return "null";

            // shortened, because it is a part of the exception messages, and a value could be e.g. a whole document
            return string.Join("; ", parameters.Select(p => Shorten(p?.ToString() ?? "null")));
        }

        private static string Shorten(string text) => text.Length > 1000 ? text.Substring(0, 1000) + "..." : text;

        /// <summary>
        /// Executes an SQL query and gets a value of the first column of the first row,
        /// e.g. <c>await agent.FetchScalarAsync&lt;decimal?&gt;("GetTurnover", parameters)</c>.
        /// </summary>
        /// <typeparam name="T">a type of the value, i.e. one of the types that are supported by the ORM field maps;
        /// should be nullable, if the query could return a null value</typeparam>
        /// <param name="agent">an SqlAgent to use</param>
        /// <param name="token">a token of the SQL query in the SQL dictionary</param>
        /// <param name="parameters">a collection of the SQL query parameters (null if none)</param>
        /// <param name="cancellationToken">a cancellation token (if any)</param>
        /// <returns>a value of the first column of the first row; default value if the query returns no rows</returns>
        /// <exception cref="FormatException">The value is null or cannot be converted to the type T.</exception>
        public static async Task<T> FetchScalarAsync<T>(this ISqlAgent agent, string token,
            SqlParam[] parameters = null, CancellationToken cancellationToken = default)
        {
            if (null == agent) throw new ArgumentNullException(nameof(agent));

            // an unsupported type is reported before the query is executed
            var getValue = ColumnGetter<ILightDataReader, T>.Delegate;

            var reader = await agent.GetReaderAsync(token, parameters, cancellationToken)
                .ConfigureAwait(false);
            try
            {
                return await reader.ReadAsync(cancellationToken)
                    .ConfigureAwait(false)
                    ? getValue(reader, 0) : default;
            }
            finally
            {
                await reader.CloseAsync().ConfigureAwait(false);
            }
        }
    }
}
