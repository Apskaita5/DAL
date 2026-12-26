using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace A5Soft.DAL.Core.Serialization
{
    /// <summary>
    /// Converts LightDataTable values to culture independent text and back.
    /// </summary>
    /// <remarks>Serializers do not preserve types of the values, e.g. a decimal could be read as a double
    /// and a Guid as a string. Therefore the values are serialized as text, their types - as a column property.</remarks>
    internal static class SerializedValue
    {
        // a space instead of T, because Json.NET changes the text that looks like an ISO date
        private const string DateTimeFormat = "yyyy-MM-dd HH:mm:ss.FFFFFFFK";

        // object is a default type of a column
        private static readonly Dictionary<string, Type> _types = new Type[] { typeof(short), typeof(int),
            typeof(long), typeof(ushort), typeof(uint), typeof(ulong), typeof(byte), typeof(sbyte),
            typeof(string), typeof(bool), typeof(char), typeof(DateTime), typeof(decimal), typeof(double),
            typeof(float), typeof(Guid), typeof(TimeSpan), typeof(byte[]), typeof(object) }
            .ToDictionary(t => t.Name);


        /// <summary>
        /// Gets a type name to serialize.
        /// </summary>
        /// <exception cref="NotSupportedException">The type is not supported.</exception>
        public static string GetTypeName(Type type)
        {
            if (_types.TryGetValue(type.Name, out var knownType) && knownType == type) return type.Name;
            throw new NotSupportedException($"Values of type {type.FullName} cannot be serialized.");
        }

        /// <summary>
        /// Gets a type by the serialized name.
        /// </summary>
        /// <exception cref="FormatException">The type is not supported.</exception>
        public static Type GetType(string typeName)
        {
            if (_types.TryGetValue(typeName ?? string.Empty, out var result)) return result;
            throw new FormatException($"Unknown type of a column or a value - {typeName}.");
        }

        /// <summary>
        /// Converts a value to text. Returns null for null and DBNull.
        /// </summary>
        public static string Write(object value)
        {
            if (value.IsNullOrDbNull()) return null;

            switch (value)
            {
                case byte[] bytes: return Convert.ToBase64String(bytes);
                case DateTime date: return date.ToString(DateTimeFormat, CultureInfo.InvariantCulture);
                // the default format loses precision on .NET Framework and .NET Core before 3.0
                case double number: return number.ToString("R", CultureInfo.InvariantCulture);
                case float number: return number.ToString("R", CultureInfo.InvariantCulture);
                default: return Convert.ToString(value, CultureInfo.InvariantCulture);
            }
        }

        /// <summary>
        /// Converts text to a value of the type specified.
        /// </summary>
        /// <exception cref="FormatException">The text is not a value of the type.</exception>
        public static object Read(string value, Type type)
        {
            if (null == value) return null;

            if (type == typeof(string)) return value;
            if (type == typeof(Guid)) return Guid.Parse(value);
            if (type == typeof(byte[])) return Convert.FromBase64String(value);
            if (type == typeof(TimeSpan)) return TimeSpan.Parse(value, CultureInfo.InvariantCulture);
            if (type == typeof(DateTime)) return DateTime.ParseExact(value, DateTimeFormat,
                CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);

            return Convert.ChangeType(value, type, CultureInfo.InvariantCulture);
        }
    }
}
