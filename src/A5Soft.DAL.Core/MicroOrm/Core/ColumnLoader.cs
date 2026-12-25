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

            return Expression.Lambda<Action<TClass, TRecord, int>>(
                Expression.Call(instance, property.GetSetMethod(true), value),
                instance, record, index).Compile();
        }
    }
}
