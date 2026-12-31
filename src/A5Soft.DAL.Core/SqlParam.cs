using System;
using System.Globalization;

namespace A5Soft.DAL.Core
{
    /// <summary>
    /// Represents an abstract SQL query parameter data.
    /// </summary>
    [Serializable]
    public sealed class SqlParam
    {
        private const string DateTimeFormat = "yyyy-MM-dd HH:mm:ss.FFFFFF";

        /// <summary>
        /// Gets the parameter name. 
        /// The name should be set without SQL implementation specific prefix.
        /// </summary>
        public string Name { get; }

        /// <summary>
        /// Gets the parameter value. If the value is set to null, <see cref="ValueType">ValueType</see> property should also be set.
        /// </summary>
        public object Value { get; }

        /// <summary>
        /// Gets the parameter value type.
        /// </summary>
        public Type ValueType { get; }

        /// <summary>
        /// Gets a value indicating whether to modify SQL query by replacing parameter name with value
        /// instead of using built in SQL parameter functionality.
        /// </summary>
        public bool ReplaceInQuery { get; }


        private SqlParam(string name, object value, Type valueType, bool replaceInQuery)
        {
            if (name.IsNullOrWhiteSpace()) throw new ArgumentNullException(nameof(name));

            Name = name;
            ValueType = valueType ?? throw new ArgumentNullException(nameof(valueType)); ;
            Value = value;
            ReplaceInQuery = replaceInQuery;
        }


        /// <summary>
        /// Gets a parameter value for a specific SqlAgent.
        /// </summary>
        /// <param name="sqlAgent">an SqlAgent that requests value and holds formatting preferences</param>
        public object GetValue(ISqlAgent sqlAgent)
        {
            if (null == sqlAgent) throw new ArgumentNullException(nameof(sqlAgent));

            if (Value.IsNullOrDbNull()) return null;

            if (ValueType == typeof(bool) && sqlAgent.BooleanStoredAsTinyInt)
            {
                if ((bool)Value) return 1;
                return 0;
            }
            else if (ValueType == typeof(Guid))
            {
                if (sqlAgent.GuidStoredAsBlob) return ((Guid)Value).ToByteArray();
                else return ((Guid)Value).ToString("N");
            }
            // some providers save char as a number and DateTimeOffset as a text that cannot be read
            else if (ValueType == typeof(char)) return Value.ToString();
            else if (ValueType == typeof(DateTimeOffset)) return ((DateTimeOffset)Value).UtcDateTime;
            // not every database has a type for a duration, and the existing ones have different limits
            else if (ValueType == typeof(TimeSpan)) return ((TimeSpan)Value).Ticks;

            return Value;
        }

        /// <summary>
        /// Gets a parameter value as it is written into the query if <see cref="ReplaceInQuery"/> is set.
        /// The value is the same as the value of a normal parameter; quotes (if needed) are a part of the query.
        /// </summary>
        /// <param name="sqlAgent">an SqlAgent that requests value and holds formatting preferences</param>
        internal string GetQueryText(ISqlAgent sqlAgent)
        {
            switch (GetValue(sqlAgent))
            {
                case null: return "NULL";
                case Enum enumVal: return enumVal.ToString("D");
                case DateTime date: return date.ToString(DateTimeFormat, CultureInfo.InvariantCulture);
                case byte[] bytes: return $"X'{BitConverter.ToString(bytes).Replace("-", string.Empty)}'";
                case object value: return Convert.ToString(value, CultureInfo.InvariantCulture);
            }
        }

        public override string ToString()
        {
            return $"{Name}={Value?.ToString() ?? "null"}";
        }


        /// <summary>
        /// Creates a new SQL query parameter.
        /// </summary>
        /// <typeparam name="T">a type of the parameter value</typeparam>
        /// <param name="name">a name of the parameter (should be set without SQL implementation specific prefix)</param>
        /// <param name="value">a value of the parameter</param>
        /// <param name="replaceInQuery">whether to modify SQL query by replacing parameter name with value
        /// instead of using built in SQL parameter functionality; never use it for a text that is entered by a user,
        /// because the value becomes a part of the statement as it is, i.e. it could be any other statement (SQL injection)</param>
        /// <returns>a new SQL query parameter</returns>
        /// <remarks>If the name is replaced in the query, it is also replaced inside of other words, e.g. id in client_id.
        /// Use a name that cannot be a part of anything else, e.g. {id}.</remarks>
        public static SqlParam Create<T>(string name, T value, bool replaceInQuery = false)
        {
            var isNull = value.IsNullOrDbNull();
            // the actual type of the value, because T could be e.g. object or an interface
            var type = isNull ? typeof(T) : value.GetType();

            return new SqlParam(name, isNull ? null : (object)value,
                Nullable.GetUnderlyingType(type) ?? type, replaceInQuery);
        }
    }
}
