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
                case DateTimeOffset date: return date.UtcDateTime.ToString(DateTimeFormat, CultureInfo.InvariantCulture);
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
        /// instead of using built in SQL parameter functionality</param>
        /// <returns>a new SQL query parameter</returns>
        public static SqlParam Create<T>(string name, T value, bool replaceInQuery = false)
        {
            var type = typeof(T);
            if (type == typeof(object) && !ReferenceEquals(value, null)) type = value.GetType();

            return new SqlParam(name, value.IsNullOrDbNull() ? null : (object)value,
                Nullable.GetUnderlyingType(type) ?? type, replaceInQuery);
        }

        /// <summary>
        /// Creates a new SQL query parameter from a name and a value,
        /// e.g. <c>new SqlParam[] { ("P1", invoice.Id), ("P2", null) }</c>.
        /// </summary>
        /// <param name="parameter">a name (without SQL implementation specific prefix) and a value of the parameter</param>
        public static implicit operator SqlParam((string Name, object Value) parameter)
        {
            return Create(parameter.Name, parameter.Value);
        }
    }
}
