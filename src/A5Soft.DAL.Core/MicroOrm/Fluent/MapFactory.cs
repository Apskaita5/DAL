using A5Soft.DAL.Core.MicroOrm.Fluent;
using A5Soft.DAL.Core.MicroOrm.Fluent.Internal;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;

namespace A5Soft.DAL.Core.MicroOrm
{
    /// <summary>
    /// Factory methods for maps.
    /// </summary>
    public static class MapFactory
    {
        /// <summary>
        /// Starts a map of a business object that has a table.
        /// </summary>
        /// <typeparam name="T">a type of the business object</typeparam>
        /// <param name="tableName">a name of the database table</param>
        public static EntityMapBuilder<T> ForTable<T>(string tableName) where T : class
        {
            if (tableName.IsNullOrWhiteSpace()) throw new ArgumentNullException(nameof(tableName));

            return new EntityMapBuilder<T>(new EntityMapSettings<T> { TableName = tableName });
        }

        /// <summary>
        /// Starts a map of a business object that has a table with a parent id.
        /// </summary>
        /// <typeparam name="T">a type of the business object</typeparam>
        /// <param name="tableName">a name of the database table</param>
        /// <param name="parentIdFieldName">a name of the parent id field</param>
        public static EntityMapBuilder<T> ForChildTable<T>(string tableName, string parentIdFieldName) where T : class
        {
            if (tableName.IsNullOrWhiteSpace()) throw new ArgumentNullException(nameof(tableName));
            if (parentIdFieldName.IsNullOrWhiteSpace()) throw new ArgumentNullException(nameof(parentIdFieldName));

            return new EntityMapBuilder<T>(new EntityMapSettings<T>
            { TableName = tableName, ParentIdFieldName = parentIdFieldName });
        }

        /// <summary>
        /// Starts a map of a query result.
        /// </summary>
        /// <typeparam name="T">a type of the query result</typeparam>
        /// <param name="fetchQueryToken">a token of the query (if the query result only has one)</param>
        public static EntityMapBuilder<T> ForQuery<T>(string fetchQueryToken = null) where T : class
        {
            var settings = new EntityMapSettings<T>();
            settings.Parts.Add(maps =>
            {
                if (null != (settings.FetchByParentIdQueryToken ?? settings.FetchAllQueryToken ?? settings.InitQueryToken))
                    throw new InvalidOperationException(
                        $"{typeof(T).FullName} is a query result, i.e. it can only have WithFetchQuery.");

                maps.Identity = new IdentityMapQueryResult<T>(EntityMapSettings<T>.CreateFactory(),
                    fetchQueryToken ?? settings.FetchQueryToken);
            });

            return new EntityMapBuilder<T>(settings);
        }

        /// <summary>
        /// Finds all the maps in the classes with <see cref="DbMapContainerAttribute"/> and registers the converters
        /// with <see cref="DbValueConverterAttribute"/>. Call it for the repositories and every plugin before the first
        /// use of the ORM service.
        /// </summary>
        /// <param name="assembly">an assembly to search</param>
        /// <returns>container types by the type of the business object, i.e. custom maps for the ORM service</returns>
        /// <exception cref="ArgumentException">A business object has two maps.</exception>
        /// <exception cref="InvalidOperationException">There are two converters for the same type.</exception>
        public static Dictionary<Type, Type> FindMaps(Assembly assembly)
        {
            if (null == assembly) throw new ArgumentNullException(nameof(assembly));

            DbValueConverters.Add(assembly);

            var result = new Dictionary<Type, Type>();

            foreach (var container in assembly.GetTypes().Where(t => t.IsDefined(typeof(DbMapContainerAttribute), false)))
            {
                foreach (var field in container.GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic))
                {
                    if (field.FieldType.IsGenericType
                        && field.FieldType.GetGenericTypeDefinition() == typeof(EntityMapBuilder<>))
                        result.Add(field.FieldType.GetGenericArguments()[0], container);
                }
            }

            return result;
        }


        internal static PropertyInfo GetPropInfo<TClass, TProperty>(this Expression<Func<TClass, TProperty>> propertyExpression)
        {
            if (null == propertyExpression) throw new ArgumentNullException(nameof(propertyExpression));

            // a property of the object itself, i.e. not x => x.Child.Name
            if (propertyExpression.Body is MemberExpression memberExpression &&
                memberExpression.Expression is ParameterExpression &&
                memberExpression.Member is PropertyInfo propInfo) return propInfo;

            throw new ArgumentException("Expression must be a property access expression",
                nameof(propertyExpression));
        }
    }
}
