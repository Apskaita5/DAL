using System;
using System.Linq;
using System.Reflection;

namespace A5Soft.DAL.Core.MicroOrm.Core
{
    /// <summary>
    /// Finds a method that reads a column value by the column index, e.g. <see cref="ILightDataReader.GetInt32(int)"/>.
    /// </summary>
    /// <typeparam name="TRecord">a type of the query result row, i.e. <see cref="ILightDataReader"/>
    /// or <see cref="LightDataRow"/></typeparam>
    /// <typeparam name="TValue">a type that the column value is read as</typeparam>
    internal static class ColumnGetter<TRecord, TValue>
    {
        // the search is only done once per type
        private static readonly MethodInfo _method = FindMethod();


        /// <summary>
        /// Gets the method that reads a column value.
        /// </summary>
        /// <exception cref="InvalidOperationException">The type is not supported.</exception>
        public static MethodInfo Method => _method ?? throw new InvalidOperationException(
            $"No {typeof(TRecord).Name} converter method found for type {typeof(TValue).FullName}");


        private static MethodInfo FindMethod()
        {
            var underlyingType = Nullable.GetUnderlyingType(typeof(TValue));
            var type = underlyingType ?? typeof(TValue);
            var suffix = null == underlyingType ? string.Empty : "Nullable";

            if (type.IsEnum) return typeof(TRecord).GetMethods()
                .Single(m => m.Name == "GetEnum" + suffix && m.IsGenericMethodDefinition && HasIndexParameter(m))
                .MakeGenericMethod(type);

            return typeof(TRecord).GetMethods().SingleOrDefault(m => m.Name == GetMethodName(type, suffix)
                && m.ReturnType == typeof(TValue) && HasIndexParameter(m));
        }

        private static string GetMethodName(Type type, string suffix)
        {
            // the names that differ from the type name
            if (typeof(TValue) == typeof(bool?)) return "GetNullableBoolean";
            if (type == typeof(float)) return "GetFloat" + suffix;
            if (type == typeof(byte[])) return "GetByteArray";
            return "Get" + type.Name + suffix;
        }

        private static bool HasIndexParameter(MethodInfo method)
        {
            var parameters = method.GetParameters();
            return parameters.Length == 1 && parameters[0].ParameterType == typeof(int);
        }
    }
}
