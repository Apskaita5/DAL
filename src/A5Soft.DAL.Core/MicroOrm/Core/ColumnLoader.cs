using System;
using System.Linq.Expressions;
using System.Reflection;

namespace A5Soft.DAL.Core.MicroOrm.Core
{
    /// <summary>
    /// Compiles methods that load a column value into a property.
    /// </summary>
    internal static class ColumnLoader
    {
        /// <summary>
        /// Compiles (instance, record, index) => instance.Property = convert(record.GetValueType(index)).
        /// </summary>
        /// <typeparam name="TClass">a type of the business object that the property belongs to</typeparam>
        /// <typeparam name="TRecord">a type of the query result row, i.e. <see cref="ILightDataReader"/>
        /// or <see cref="LightDataRow"/></typeparam>
        /// <typeparam name="TValue">a type that the column value is read as</typeparam>
        /// <param name="property">a property to load</param>
        /// <param name="convert">a conversion of the column value to the property value (if required)</param>
        /// <remarks>One compiled expression is faster than separate delegates for the getter and the setter.</remarks>
        public static Action<TClass, TRecord, int> Compile<TClass, TRecord, TValue>(PropertyInfo property,
            Func<Expression, Expression> convert = null)
        {
            var instance = Expression.Parameter(typeof(TClass), "instance");
            var record = Expression.Parameter(typeof(TRecord), "record");
            var index = Expression.Parameter(typeof(int), "index");

            Expression value = Expression.Call(record, ColumnGetter<TRecord, TValue>.Method, index);
            if (null != convert) value = convert(value);

            var setter = property.GetSetMethod(true);
            var body = null != setter ? (Expression)Expression.Call(instance, setter, value)
                : Expression.Assign(Expression.Field(instance, GetField(property)), value);

            return Expression.Lambda<Action<TClass, TRecord, int>>(body, instance, record, index).Compile();
        }

        /// <summary>
        /// Gets a field that holds the value of a property without a setter, e.g. _name for Name.
        /// </summary>
        /// <param name="property">a property without a setter</param>
        /// <exception cref="ArgumentException">There is no such field.</exception>
        public static FieldInfo GetField(PropertyInfo property)
        {
            var name = "_" + char.ToLowerInvariant(property.Name[0]) + property.Name.Substring(1);

            return property.DeclaringType.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                ?? throw new ArgumentException(
                    $"Property {property.DeclaringType.Name}.{property.Name} has neither a setter nor a field {name}.");
        }

        /// <summary>
        /// Compiles (instance, value) => instance.Property = value.
        /// </summary>
        /// <typeparam name="TClass">a type of the business object that the property belongs to</typeparam>
        /// <typeparam name="TValue">a type of the value</typeparam>
        /// <param name="property">a property to set</param>
        public static Action<TClass, TValue> CompileSetter<TClass, TValue>(PropertyInfo property)
        {
            var instance = Expression.Parameter(typeof(TClass), "instance");
            var value = Expression.Parameter(typeof(TValue), "value");

            var setter = property.GetSetMethod(true);
            var body = null != setter ? (Expression)Expression.Call(instance, setter, value)
                : Expression.Assign(Expression.Field(instance, GetField(property)), value);

            return Expression.Lambda<Action<TClass, TValue>>(body, instance, value).Compile();
        }
    }
}
