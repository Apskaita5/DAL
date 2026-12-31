using System;
using System.Linq;
using System.Reflection;

namespace A5Soft.DAL.Core.DbSchema.Fluent
{
    /// <summary>
    /// Factory methods for database structures that are described by code.
    /// </summary>
    public static class SchemaFactory
    {
        /// <summary>
        /// Starts a description of a database table.
        /// </summary>
        /// <param name="name">a name of the table</param>
        /// <param name="description">a description of the table (if any)</param>
        public static TableBuilder Table(string name, string description = null)
        {
            if (name.IsNullOrWhiteSpace()) throw new ArgumentNullException(nameof(name));

            return new TableBuilder(new TableSchema { Name = name, Description = description });
        }

        /// <summary>
        /// Finds all the tables in the classes with <see cref="DbSchemaContainerAttribute"/>.
        /// </summary>
        /// <param name="assembly">an assembly to search</param>
        /// <param name="extensionGuid">an id of the extension (plugin) that the assembly belongs to;
        /// null for the base schema</param>
        /// <returns>the same schema that would be read from a file</returns>
        /// <exception cref="InvalidOperationException">The structure is not valid.</exception>
        public static Schema FindSchema(Assembly assembly, Guid? extensionGuid = null)
        {
            if (null == assembly) throw new ArgumentNullException(nameof(assembly));

            var result = new Schema
            {
                Description = assembly.GetName().Name,
                ExtensionGuid = extensionGuid?.ToString()
            };

            foreach (var container in assembly.GetTypes().Where(t => t.IsDefined(typeof(DbSchemaContainerAttribute), false)))
            {
                try
                {
                    result.Tables.AddRange(container
                        .GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)
                        .Where(f => typeof(TableBuilder).IsAssignableFrom(f.FieldType))
                        .Select(f => ((TableBuilder)f.GetValue(null) ?? throw new InvalidOperationException(
                            $"{container.FullName}.{f.Name} is null. A table is described by a static initializer.")).Table));
                }
                catch (TypeInitializationException ex)
                {
                    // the message of the original exception says what is wrong
                    throw new InvalidOperationException($"{container.FullName}: {ex.InnerException?.Message}", ex);
                }
            }

            var duplicate = result.Tables.GroupBy(t => t.Name, StringComparer.OrdinalIgnoreCase)
                .FirstOrDefault(g => g.Count() > 1);
            if (null != duplicate) throw new InvalidOperationException($"Table {duplicate.Key} is described twice.");

            var errors = result.GetDataErrorsString();
            if (!errors.IsNullOrWhiteSpace()) throw new InvalidOperationException(errors);

            return result;
        }
    }
}
