using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Reflection;

namespace A5Soft.DAL.Core.MicroOrm.Fluent.Internal
{
    /// <summary>
    /// The converters with <see cref="DbValueConverterAttribute"/> of all the assemblies (the repositories and the plugins).
    /// </summary>
    internal static class DbValueConverters
    {
        // by the type of the property; a generic type definition if the converter is generic
        private static readonly ConcurrentDictionary<Type, Type> _converters = new ConcurrentDictionary<Type, Type>();


        /// <summary>
        /// Adds the converters of an assembly.
        /// </summary>
        /// <param name="assembly">an assembly to search</param>
        /// <exception cref="InvalidOperationException">There are two converters for the same type.</exception>
        public static void Add(Assembly assembly)
        {
            foreach (var converter in assembly.GetTypes().Where(t => t.IsDefined(typeof(DbValueConverterAttribute), false)))
            {
                foreach (var converterInterface in converter.GetInterfaces().Where(IsConverter))
                {
                    var propertyType = converterInterface.GetGenericArguments()[0];
                    if (converter.IsGenericTypeDefinition) propertyType = propertyType.GetGenericTypeDefinition();

                    // the same assembly can be searched several times
                    var existing = _converters.GetOrAdd(propertyType, converter);
                    if (existing != converter) throw new InvalidOperationException(
                        $"{propertyType.FullName} has two converters: {existing.FullName} and {converter.FullName}.");
                }
            }
        }

        /// <summary>
        /// Creates a converter for a type of a property; null if there is none.
        /// </summary>
        /// <param name="propertyType">a type of the property</param>
        public static object Create(Type propertyType)
        {
            if (_converters.TryGetValue(propertyType, out var converter)) return Activator.CreateInstance(converter);

            if (propertyType.IsGenericType && _converters.TryGetValue(propertyType.GetGenericTypeDefinition(), out converter))
                return Activator.CreateInstance(converter.MakeGenericType(propertyType.GetGenericArguments()));

            return null;
        }

        /// <summary>
        /// Gets the type that a converter saves the property as.
        /// </summary>
        /// <param name="converter">a converter</param>
        /// <param name="propertyType">a type of the property</param>
        public static Type GetDatabaseType(object converter, Type propertyType)
        {
            return converter.GetType().GetInterfaces()
                .Single(i => IsConverter(i) && i.GetGenericArguments()[0] == propertyType)
                .GetGenericArguments()[1];
        }

        private static bool IsConverter(Type type) => type.IsGenericType
            && type.GetGenericTypeDefinition() == typeof(IDbValueConverter<,>);
    }
}
